namespace GeClassiqueLauncher.App.Exceptions;

public class LauncherException : Exception
{
    public LauncherException(string message, Exception? inner = null) : base(message, inner) { }
}

public class ConfigError : LauncherException
{
    public ConfigError(string message, Exception? inner = null) : base(message, inner) { }
}

public class DownloadError : LauncherException
{
    public DownloadError(string message, Exception? inner = null) : base(message, inner) { }
}

public class PatchApplyError : LauncherException
{
    public PatchApplyError(string message, Exception? inner = null) : base(message, inner) { }
}

public class ToolExecutionError : LauncherException
{
    public ToolExecutionError(string message, Exception? inner = null) : base(message, inner) { }
}
