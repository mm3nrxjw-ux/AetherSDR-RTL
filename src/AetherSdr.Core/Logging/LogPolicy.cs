using System.Globalization;

namespace AetherSdr.Core.Logging;

public enum LogLevel
{
    Debug = 0,
    Info = 1,
    Warning = 2,
    Error = 3,
}

public static class LogPolicy
{
    public const LogLevel DefaultLevel = LogLevel.Info;
    public const int DefaultRotationSizeMb = 2;
    public const int DefaultMaxFiles = 5;
    public const int MinRotationSizeMb = 1;
    public const int MaxRotationSizeMb = 50;
    public const int MinMaxFiles = 2;
    public const int MaxMaxFiles = 20;

    public static LogLevel NormalizeLevel(LogLevel level) =>
        Enum.IsDefined(typeof(LogLevel), level) ? level : DefaultLevel;

    public static int NormalizeRotationSizeMb(int sizeMb) =>
        Math.Clamp(sizeMb, MinRotationSizeMb, MaxRotationSizeMb);

    public static int NormalizeMaxFiles(int maxFiles) =>
        Math.Clamp(maxFiles, MinMaxFiles, MaxMaxFiles);

    public static bool ShouldLog(LogLevel minimumLevel, LogLevel messageLevel) =>
        NormalizeLevel(messageLevel) >= NormalizeLevel(minimumLevel);

    public static string LevelTag(LogLevel level) => NormalizeLevel(level) switch
    {
        LogLevel.Debug => "DEBUG",
        LogLevel.Warning => "WARN",
        LogLevel.Error => "ERROR",
        _ => "INFO",
    };

    public static string DisplayLabel(LogLevel level) => NormalizeLevel(level) switch
    {
        LogLevel.Debug => "Debug",
        LogLevel.Warning => "Warning",
        LogLevel.Error => "Error",
        _ => "Info",
    };

    public static string FormatLine(DateTimeOffset timestamp, LogLevel level, string message, Exception? exception = null)
    {
        var line = string.Create(CultureInfo.InvariantCulture,
            $"[{timestamp:yyyy-MM-dd HH:mm:ss.fff zzz}] [{LevelTag(level)}] {message}");
        if (exception == null) return line;
        return line + Environment.NewLine + exception;
    }

    public static string FormatSummary(LogLevel level, int rotationSizeMb, int maxFiles) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{DisplayLabel(level)} · rotate {NormalizeRotationSizeMb(rotationSizeMb)} MB · keep {NormalizeMaxFiles(maxFiles)} files");

    public static string FormatRotationSize(int sizeMb) =>
        string.Create(CultureInfo.InvariantCulture, $"{NormalizeRotationSizeMb(sizeMb)} MB");

    public static string FormatMaxFiles(int maxFiles) =>
        string.Create(CultureInfo.InvariantCulture, $"{NormalizeMaxFiles(maxFiles)} files");
}
