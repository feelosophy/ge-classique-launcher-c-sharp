using GeClassiqueLauncher.App.Exceptions;
using GeClassiqueLauncher.App.Models;

namespace GeClassiqueLauncher.App.Services;

public sealed class UpdateOrchestrator(
    IConfigManager configManager,
    IStateManager stateManager,
    IDownloader downloader,
    IPatchApplier patchApplier,
    IGameLauncher gameLauncher) : IUpdateOrchestrator
{
    private readonly object _sync = new();
    private CancellationTokenSource? _downloadCts;
    private bool _stopRequested;

    public bool IsRunning { get; private set; }

    public void RequestStop()
    {
        lock (_sync)
        {
            _stopRequested = true;
            _downloadCts?.Cancel();
        }
    }

    public async Task StartOrResumeAsync(
        Action<string> log,
        Action<DownloadProgressInfo> onDownloadProgress,
        Action<PatchProgressInfo> onPatchProgress,
        Action<bool> onFinished,
        CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            if (IsRunning)
            {
                return;
            }

            IsRunning = true;
            _stopRequested = false;
            _downloadCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        }

        var fullyUpToDate = false;

        try
        {
            log("Loading launcher configuration.");
            var config = await configManager.LoadAsync(cancellationToken);
            var baseUrl = config.Servers[config.SelectedServerKey];

            log($"Downloading revision list from server '{config.SelectedServerKey}'.");
            var revisionContent = await downloader.DownloadRevisionAsync(baseUrl, cancellationToken);
            var revision = RevisionParser.Parse(revisionContent);

            var lastInstalled = await stateManager.ReadLastInstalledZipAsync(config.StateFileName, cancellationToken);
            var pending = PendingPatchCalculator.CalculatePending(revision, lastInstalled).ToList();

            if (pending.Count == 0)
            {
                fullyUpToDate = true;
                log("No pending patches. Client is up-to-date.");
            }
            else
            {
                log($"Found {pending.Count} pending patch(es).");
                var patchStorageDir = Path.Combine(configManager.GameRootDir, "temp", "downloads");
                Directory.CreateDirectory(patchStorageDir);

                for (var i = 0; i < pending.Count; i++)
                {
                    if (_stopRequested)
                    {
                        log("Stop requested. Update process paused before next patch.");
                        break;
                    }

                    var entry = pending[i];
                    var patchIndex = i + 1;
                    log($"Downloading patch {entry.ZipFileName} ({patchIndex}/{pending.Count}).");

                    string zipPath;
                    try
                    {
                        zipPath = await downloader.DownloadPatchAsync(
                            baseUrl,
                            entry.ZipFileName,
                            patchStorageDir,
                            patchIndex,
                            pending.Count,
                            new Progress<DownloadProgressInfo>(onDownloadProgress),
                            _downloadCts!.Token);
                    }
                    catch (OperationCanceledException) when (_stopRequested)
                    {
                        log("Stop requested. Active download canceled immediately.");
                        break;
                    }

                    log($"Applying patch {entry.ZipFileName}.");
                    await patchApplier.ApplyPatchAsync(
                        zipPath,
                        configManager.GameRootDir,
                        new Progress<PatchProgressInfo>(onPatchProgress),
                        cancellationToken);

                    await stateManager.WriteLastInstalledZipAsync(config.StateFileName, entry.ZipFileName, cancellationToken);
                    log($"Patch {entry.ZipFileName} applied successfully. State updated.");

                    if (File.Exists(zipPath))
                    {
                        File.Delete(zipPath);
                    }

                    if (_stopRequested)
                    {
                        log("Stop requested. Current patch finished, pausing before next patch.");
                        break;
                    }
                }

                if (!_stopRequested)
                {
                    var updatedState = await stateManager.ReadLastInstalledZipAsync(config.StateFileName, cancellationToken);
                    fullyUpToDate = PendingPatchCalculator.CalculatePending(revision, updatedState).Count == 0;
                }
            }

            if (fullyUpToDate && config.AutoStartGameAfterUpdate)
            {
                log("Auto-start is enabled. Launching game.");
                await gameLauncher.LaunchAsync(config, cancellationToken);
            }

            onFinished(fullyUpToDate);
        }
        catch (ConfigError ex)
        {
            log($"ConfigError: {ex.Message}");
            onFinished(false);
        }
        catch (DownloadError ex)
        {
            log($"DownloadError: {ex.Message}");
            onFinished(false);
        }
        catch (PatchApplyError ex)
        {
            log($"PatchApplyError: {ex.Message}");
            onFinished(false);
        }
        catch (ToolExecutionError ex)
        {
            log($"ToolExecutionError: {ex.Message}");
            onFinished(false);
        }
        catch (OperationCanceledException)
        {
            log("Update operation canceled.");
            onFinished(false);
        }
        catch (Exception ex)
        {
            log($"UnexpectedError: {ex.Message}");
            onFinished(false);
        }
        finally
        {
            lock (_sync)
            {
                _downloadCts?.Dispose();
                _downloadCts = null;
                IsRunning = false;
                _stopRequested = false;
            }
        }
    }
}
