using GeClassiqueLauncher.App.Exceptions;

namespace GeClassiqueLauncher.App.Services;

public sealed class StateManager(IConfigManager configManager) : IStateManager
{
    public async Task<string?> ReadLastInstalledZipAsync(string stateFileName, CancellationToken cancellationToken = default)
    {
        var path = ResolvePath(stateFileName);
        if (!File.Exists(path))
        {
            return null;
        }

        var content = await File.ReadAllTextAsync(path, cancellationToken);
        return string.IsNullOrWhiteSpace(content) ? null : content.Trim();
    }

    public async Task WriteLastInstalledZipAsync(string stateFileName, string zipFileName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(zipFileName))
        {
            throw new ConfigError("State zip filename cannot be empty.");
        }

        var path = ResolvePath(stateFileName);
        await File.WriteAllTextAsync(path, zipFileName, cancellationToken);
    }

    private string ResolvePath(string stateFileName)
    {
        return Path.Combine(configManager.GameRootDir, stateFileName);
    }
}
