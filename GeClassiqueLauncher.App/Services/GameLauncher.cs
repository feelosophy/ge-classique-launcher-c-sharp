using System.Diagnostics;
using GeClassiqueLauncher.App.Exceptions;
using GeClassiqueLauncher.App.Models;

namespace GeClassiqueLauncher.App.Services;

public sealed class GameLauncher(IConfigManager configManager) : IGameLauncher
{
    public Task LaunchAsync(LauncherConfig config, CancellationToken cancellationToken = default)
    {
        if (!config.GameExeByLanguage.TryGetValue(config.GameLanguage, out var exeName) || string.IsNullOrWhiteSpace(exeName))
        {
            throw new ConfigError($"No game executable configured for language '{config.GameLanguage}'.");
        }

        var exePath = Path.Combine(configManager.GameRootDir, "release", exeName);
        if (!File.Exists(exePath))
        {
            throw new ConfigError($"Game executable not found: {exePath}");
        }

        var args = config.GameExeArgsByLanguage.TryGetValue(config.GameLanguage, out var argList)
            ? argList
            : new List<string>();

        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(exePath) ?? configManager.GameRootDir
        };

        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        Process.Start(psi);
        return Task.CompletedTask;
    }
}
