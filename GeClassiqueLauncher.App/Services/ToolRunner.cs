using System.Diagnostics;
using System.Reflection;
using GeClassiqueLauncher.App.Exceptions;

namespace GeClassiqueLauncher.App.Services;

public sealed class ToolRunner(IConfigManager configManager) : IToolRunner
{
    private static readonly string BundledToolsExtractDir =
        Path.Combine(Path.GetTempPath(), "GeClassiqueLauncher", "bundled-tools");

    public string ResolveToolPath(string toolName)
    {
        var candidates = new[]
        {
            Path.Combine(configManager.GameRootDir, toolName),
            Path.Combine(configManager.GameRootDir, "tools", toolName),
            Path.Combine(AppContext.BaseDirectory, toolName),
            Path.Combine(AppContext.BaseDirectory, "tools", toolName)
        };

        foreach (var path in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (File.Exists(path))
            {
                return path;
            }
        }

        var bundledPath = TryExtractBundledTool(toolName);
        if (!string.IsNullOrWhiteSpace(bundledPath))
        {
            return bundledPath;
        }

        throw new ToolExecutionError($"Tool not found: {toolName}. Checked game root, tools subfolder, and bundled resources.");
    }

    public async Task RunToolAsync(string toolName, string arguments, string workingDirectory, CancellationToken cancellationToken)
    {
        var toolPath = ResolveToolPath(toolName);

        var psi = new ProcessStartInfo
        {
            FileName = toolPath,
            Arguments = arguments,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true
        };

        using var process = new Process { StartInfo = psi };
        try
        {
            if (!process.Start())
            {
                throw new ToolExecutionError($"Failed to start tool process: {toolName}");
            }

            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            var stdout = await stdoutTask;
            var stderr = await stderrTask;

            if (process.ExitCode != 0)
            {
                throw new ToolExecutionError($"Tool {toolName} failed with exit code {process.ExitCode}. StdOut: {stdout}. StdErr: {stderr}");
            }
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            throw;
        }
        catch (ToolExecutionError)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new ToolExecutionError($"Tool execution failed for {toolName}.", ex);
        }
    }

    private static string? TryExtractBundledTool(string toolName)
    {
        var resourceName = $"BundledTools.{toolName}";
        var assembly = Assembly.GetExecutingAssembly();
        using var resourceStream = assembly.GetManifestResourceStream(resourceName);
        if (resourceStream is null)
        {
            return null;
        }

        Directory.CreateDirectory(BundledToolsExtractDir);
        var outputPath = Path.Combine(BundledToolsExtractDir, toolName);

        using var outputStream = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.Read);
        resourceStream.CopyTo(outputStream);
        outputStream.Flush();
        return outputPath;
    }
}
