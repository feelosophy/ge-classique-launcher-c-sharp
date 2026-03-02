using System.IO.Compression;
using GeClassiqueLauncher.App.Exceptions;
using GeClassiqueLauncher.App.Models;

namespace GeClassiqueLauncher.App.Services;

public sealed class PatchApplier(IToolRunner toolRunner) : IPatchApplier
{
    public async Task ApplyPatchAsync(string zipPath, string gameRootDir, IProgress<PatchProgressInfo>? progress, CancellationToken cancellationToken)
    {
        if (!File.Exists(zipPath))
        {
            throw new PatchApplyError($"Patch zip file not found: {zipPath}");
        }

        var zipName = Path.GetFileName(zipPath);
        var zipBaseName = Path.GetFileNameWithoutExtension(zipPath);
        var tempRoot = Path.Combine(gameRootDir, "temp", zipBaseName);
        var extractedDir = Path.Combine(tempRoot, "extracted");

        var nonIpfCopySucceeded = false;
        var allIpfPipelinesSucceeded = false;

        try
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }

            Directory.CreateDirectory(extractedDir);

            ZipFile.ExtractToDirectory(zipPath, extractedDir, overwriteFiles: true);
            var allFiles = Directory.GetFiles(extractedDir, "*", SearchOption.AllDirectories);
            var ipfFiles = allFiles.Where(file => Path.GetExtension(file).Equals(".ipf", StringComparison.OrdinalIgnoreCase)).ToList();
            var nonIpfFiles = allFiles.Except(ipfFiles, StringComparer.OrdinalIgnoreCase).ToList();

            var totalSteps = 2 + (ipfFiles.Count * 4);
            var currentStep = 1;
            progress?.Report(new PatchProgressInfo(zipName, "Extract zip", currentStep, totalSteps));

            currentStep++;
            progress?.Report(new PatchProgressInfo(zipName, "Copy non-IPF files", currentStep, totalSteps));
            CopyNonIpfFiles(extractedDir, nonIpfFiles, gameRootDir);
            nonIpfCopySucceeded = true;

            foreach (var patchIpf in ipfFiles)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var ipfName = Path.GetFileName(patchIpf);
                var baseName = Path.GetFileNameWithoutExtension(patchIpf);
                var ipfWorkingDir = Path.Combine(tempRoot, "ipf-work", baseName);
                Directory.CreateDirectory(ipfWorkingDir);

                var localPatchIpf = Path.Combine(ipfWorkingDir, ipfName);
                File.Copy(patchIpf, localPatchIpf, overwrite: true);

                var targetIpfPath = Path.Combine(gameRootDir, "ge", ipfName);
                if (!File.Exists(targetIpfPath))
                {
                    throw new PatchApplyError($"Target IPF file missing: {targetIpfPath}");
                }

                currentStep++;
                progress?.Report(new PatchProgressInfo(zipName, $"IPF {ipfName}: iz", currentStep, totalSteps));
                await toolRunner.RunToolAsync("iz.exe", $"\"{localPatchIpf}\"", ipfWorkingDir, cancellationToken);

                var intermediateZip = Path.Combine(ipfWorkingDir, $"{baseName}.zip");
                if (!File.Exists(intermediateZip))
                {
                    throw new PatchApplyError($"iz.exe did not produce expected zip: {intermediateZip}");
                }

                currentStep++;
                progress?.Report(new PatchProgressInfo(zipName, $"IPF {ipfName}: ez", currentStep, totalSteps));
                await toolRunner.RunToolAsync("ez.exe", $"\"{intermediateZip}\"", ipfWorkingDir, cancellationToken);

                var extractedAfSource = Path.Combine(ipfWorkingDir, baseName);
                if (!Directory.Exists(extractedAfSource))
                {
                    throw new PatchApplyError($"ez.exe did not produce expected folder: {extractedAfSource}");
                }

                currentStep++;
                progress?.Report(new PatchProgressInfo(zipName, $"IPF {ipfName}: rename", currentStep, totalSteps));
                var afFolder = Path.Combine(ipfWorkingDir, $"{baseName}-DEU.af");
                if (Directory.Exists(afFolder))
                {
                    Directory.Delete(afFolder, recursive: true);
                }

                Directory.Move(extractedAfSource, afFolder);

                currentStep++;
                progress?.Report(new PatchProgressInfo(zipName, $"IPF {ipfName}: af", currentStep, totalSteps));
                await toolRunner.RunToolAsync("af.exe", $"\"{targetIpfPath}\" \"{afFolder}\"", ipfWorkingDir, cancellationToken);

                // Remove temporary IPF artifacts after each successful IPF pipeline.
                Directory.Delete(ipfWorkingDir, recursive: true);
            }

            allIpfPipelinesSucceeded = true;

            if (!UpdateStateRules.CanAdvanceState(nonIpfCopySucceeded, allIpfPipelinesSucceeded))
            {
                throw new PatchApplyError("Patch apply did not meet success criteria for state transition.");
            }
        }
        catch (PatchApplyError)
        {
            throw;
        }
        catch (ToolExecutionError ex)
        {
            throw new PatchApplyError("IPF patch tool execution failed.", ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new PatchApplyError($"Patch application failed for {zipName}.", ex);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    private static void CopyNonIpfFiles(string extractedRoot, IEnumerable<string> files, string gameRootDir)
    {
        foreach (var sourceFile in files)
        {
            var relativePath = Path.GetRelativePath(extractedRoot, sourceFile);
            var destinationFile = Path.Combine(gameRootDir, relativePath);
            var destinationDir = Path.GetDirectoryName(destinationFile);
            if (!string.IsNullOrWhiteSpace(destinationDir))
            {
                Directory.CreateDirectory(destinationDir);
            }

            File.Copy(sourceFile, destinationFile, overwrite: true);
        }
    }
}
