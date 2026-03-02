using System.Text.Json;
using GeClassiqueLauncher.App.Exceptions;
using GeClassiqueLauncher.App.Models;

namespace GeClassiqueLauncher.App.Services;

public sealed class ConfigManager : IConfigManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public string GameRootDir { get; } = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    public string ConfigPath => Path.Combine(GameRootDir, "launcher_config.json");

    public async Task<LauncherConfig> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(ConfigPath))
        {
            throw new ConfigError($"Missing config file: {ConfigPath}");
        }

        await using var stream = File.OpenRead(ConfigPath);
        var config = await JsonSerializer.DeserializeAsync<LauncherConfig>(stream, JsonOptions, cancellationToken);

        if (config is null)
        {
            throw new ConfigError("Failed to deserialize launcher_config.json.");
        }

        Validate(config);
        return config;
    }

    public async Task SaveAsync(LauncherConfig config, CancellationToken cancellationToken = default)
    {
        Validate(config);
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            await using var stream = File.Create(ConfigPath);
            await JsonSerializer.SerializeAsync(stream, config, JsonOptions, cancellationToken);
        }
        catch (Exception ex) when (ex is not ConfigError)
        {
            throw new ConfigError("Failed to save launcher_config.json.", ex);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private static void Validate(LauncherConfig config)
    {
        if (config.Servers.Count == 0)
        {
            throw new ConfigError("Config must define at least one server.");
        }

        if (string.IsNullOrWhiteSpace(config.SelectedServerKey) || !config.Servers.ContainsKey(config.SelectedServerKey))
        {
            throw new ConfigError("selectedServerKey must exist in servers.");
        }

        if (string.IsNullOrWhiteSpace(config.GameLanguage))
        {
            throw new ConfigError("gameLanguage is required.");
        }

        if (!config.GameExeByLanguage.TryGetValue(config.GameLanguage, out var exe) || string.IsNullOrWhiteSpace(exe))
        {
            throw new ConfigError("gameExeByLanguage must contain a non-empty entry for gameLanguage.");
        }

        if (!config.GameExeArgsByLanguage.ContainsKey(config.GameLanguage))
        {
            throw new ConfigError("gameExeArgsByLanguage must contain an entry for gameLanguage.");
        }

        if (string.IsNullOrWhiteSpace(config.StateFileName))
        {
            throw new ConfigError("stateFileName is required.");
        }
    }
}
