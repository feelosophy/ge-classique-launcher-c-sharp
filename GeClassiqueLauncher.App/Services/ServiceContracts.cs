using GeClassiqueLauncher.App.Models;

namespace GeClassiqueLauncher.App.Services;

public interface IConfigManager
{
    string ConfigPath { get; }
    string GameRootDir { get; }
    Task<LauncherConfig> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(LauncherConfig config, CancellationToken cancellationToken = default);
}

public interface IStateManager
{
    Task<string?> ReadLastInstalledZipAsync(string stateFileName, CancellationToken cancellationToken = default);
    Task WriteLastInstalledZipAsync(string stateFileName, string zipFileName, CancellationToken cancellationToken = default);
}

public interface IDownloader
{
    Task<string> DownloadPatchAsync(string baseUrl, string zipName, string destinationDirectory, int patchIndex, int totalPatches, IProgress<DownloadProgressInfo>? progress, CancellationToken cancellationToken);
    Task<string> DownloadRevisionAsync(string baseUrl, CancellationToken cancellationToken);
}

public interface IPatchApplier
{
    Task ApplyPatchAsync(string zipPath, string gameRootDir, IProgress<PatchProgressInfo>? progress, CancellationToken cancellationToken);
}

public interface IToolRunner
{
    string ResolveToolPath(string toolName);
    Task RunToolAsync(string toolName, string arguments, string workingDirectory, CancellationToken cancellationToken);
}

public interface IUpdateOrchestrator
{
    bool IsRunning { get; }
    Task StartOrResumeAsync(Action<string> log, Action<DownloadProgressInfo> onDownloadProgress, Action<PatchProgressInfo> onPatchProgress, Action<bool> onFinished, CancellationToken cancellationToken = default);
    void RequestStop();
}

public interface IGameLauncher
{
    Task LaunchAsync(LauncherConfig config, CancellationToken cancellationToken = default);
}
