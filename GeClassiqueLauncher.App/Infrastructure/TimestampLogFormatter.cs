namespace GeClassiqueLauncher.App.Infrastructure;

public static class TimestampLogFormatter
{
    public static string Format(string message)
    {
        return $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}";
    }
}
