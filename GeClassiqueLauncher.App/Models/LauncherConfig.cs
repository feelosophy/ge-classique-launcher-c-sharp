namespace GeClassiqueLauncher.App.Models;

public sealed class LauncherConfig
{
    public Dictionary<string, string> Servers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string SelectedServerKey { get; set; } = string.Empty;
    public string GameLanguage { get; set; } = "en";
    public Dictionary<string, string> GameExeByLanguage { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, List<string>> GameExeArgsByLanguage { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool AutoStartGameAfterUpdate { get; set; }
    public string StateFileName { get; set; } = "launcher.state";
    public Dictionary<string, string>? UiText { get; set; }
}
