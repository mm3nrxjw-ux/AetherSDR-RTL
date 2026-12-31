using System.Globalization;
using AetherSdr.Core.Logging;

namespace AetherSdr.Core.Logging;

public static class AppLog
{
    private static readonly object Gate = new();
    private static FileLogWriter _writer = CreateDefaultWriter();

    public static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AetherSDR",
        "logs");

    public static string LogDirectory
    {
        get { lock (Gate) return _writer.DirectoryPath; }
    }

    public static string CurrentLogPath
    {
        get { lock (Gate) return _writer.LogFilePath; }
    }

    public static LogLevel MinimumLevel
    {
        get { lock (Gate) return _writer.MinimumLevel; }
    }

    public static void Configure(LogLevel level, int rotationSizeMb, int maxFiles, string? directory = null)
    {
        lock (Gate)
        {
            _writer = new FileLogWriter(
                string.IsNullOrWhiteSpace(directory) ? DefaultDirectory : directory,
                level,
                rotationSizeMb,
                maxFiles);
        }
    }

    public static void SetLevel(LogLevel level)
    {
        lock (Gate) _writer.SetMinimumLevel(level);
    }

    public static IReadOnlyList<string> GetLogFiles()
    {
        lock (Gate) return _writer.GetExistingFiles();
    }

    public static void Debug(string message) => Write(LogLevel.Debug, message);

    public static void Info(string message) => Write(LogLevel.Info, message);

    public static void Warning(string message) => Write(LogLevel.Warning, message);

    public static void Warning(string message, Exception exception) => Write(LogLevel.Warning, message, exception);

    public static void Error(string message) => Write(LogLevel.Error, message);

    public static void Error(string message, Exception exception) => Write(LogLevel.Error, message, exception);

    public static void Write(LogLevel level, string message, Exception? exception = null)
    {
        lock (Gate) _writer.Write(level, message, exception);
    }

    public static string FormatSummary(LogLevel level, int rotationSizeMb, int maxFiles) =>
        LogPolicy.FormatSummary(level, rotationSizeMb, maxFiles);

    private static FileLogWriter CreateDefaultWriter() =>
        new(DefaultDirectory, LogPolicy.DefaultLevel, LogPolicy.DefaultRotationSizeMb, LogPolicy.DefaultMaxFiles);
}
