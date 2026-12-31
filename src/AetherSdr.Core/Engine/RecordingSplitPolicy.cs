using System.Globalization;

namespace AetherSdr.Core.Engine;

public enum RecordingSplitMode
{
    None,
    Duration,
    Size,
}

public static class RecordingSplitPolicy
{
    public const int DefaultDurationSeconds = 300;
    public const int MinDurationSeconds = 1;
    public const int MaxDurationSeconds = 86_400;
    public const int DefaultSizeMb = 100;
    public const int MinSizeMb = 1;
    public const int MaxSizeMb = 4096;

    public static RecordingSplitMode NormalizeMode(RecordingSplitMode mode) =>
        Enum.IsDefined(typeof(RecordingSplitMode), mode) ? mode : RecordingSplitMode.None;

    public static int NormalizeDurationSeconds(int seconds) =>
        Math.Clamp(seconds, MinDurationSeconds, MaxDurationSeconds);

    public static int NormalizeSizeMb(int sizeMb) =>
        Math.Clamp(sizeMb, MinSizeMb, MaxSizeMb);

    public static bool TryParseLimit(string? text, RecordingSplitMode mode, out int value, out string error)
    {
        value = 0;
        error = string.Empty;
        mode = NormalizeMode(mode);
        if (mode == RecordingSplitMode.None) return true;
        if (!int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            error = mode == RecordingSplitMode.Duration
                ? "Duration must be a whole number of seconds from 1 to 86400."
                : "Size must be a whole number of megabytes from 1 to 4096.";
            return false;
        }

        if (mode == RecordingSplitMode.Duration)
        {
            if (parsed < MinDurationSeconds || parsed > MaxDurationSeconds)
            {
                error = "Duration must be between 1 and 86400 seconds.";
                return false;
            }

            value = parsed;
            return true;
        }

        if (parsed < MinSizeMb || parsed > MaxSizeMb)
        {
            error = "Size must be between 1 and 4096 MB.";
            return false;
        }

        value = parsed;
        return true;
    }

    public static int LimitValue(RecordingSplitMode mode, int durationSeconds, int sizeMb) =>
        NormalizeMode(mode) switch
        {
            RecordingSplitMode.Duration => NormalizeDurationSeconds(durationSeconds),
            RecordingSplitMode.Size => NormalizeSizeMb(sizeMb),
            _ => 0,
        };

    public static string UnitLabel(RecordingSplitMode mode) =>
        NormalizeMode(mode) switch
        {
            RecordingSplitMode.Duration => "seconds",
            RecordingSplitMode.Size => "MB",
            _ => string.Empty,
        };

    public static string FormatSummary(RecordingSplitMode mode, int durationSeconds, int sizeMb) =>
        NormalizeMode(mode) switch
        {
            RecordingSplitMode.Duration => $"Split by duration · new file every {NormalizeDurationSeconds(durationSeconds)} s",
            RecordingSplitMode.Size => $"Split by size · new file every {NormalizeSizeMb(sizeMb)} MB",
            _ => "Split off · one file per recording",
        };

    public static long BytesPerSecond(int sampleRate = 48_000, int channels = 2, int bitsPerSample = 16) =>
        (long)sampleRate * channels * bitsPerSample / 8;

    public static long LimitBytes(RecordingSplitMode mode, int durationSeconds, int sizeMb, int sampleRate = 48_000) =>
        NormalizeMode(mode) switch
        {
            RecordingSplitMode.Duration => (long)NormalizeDurationSeconds(durationSeconds) * BytesPerSecond(sampleRate),
            RecordingSplitMode.Size => (long)NormalizeSizeMb(sizeMb) * 1024L * 1024L,
            _ => 0,
        };

    public static bool ShouldSplit(
        RecordingSplitMode mode,
        int durationSeconds,
        int sizeMb,
        long pcmBytes,
        long encodedBytes,
        int sampleRate = 48_000) =>
        NormalizeMode(mode) switch
        {
            RecordingSplitMode.Duration => pcmBytes >= LimitBytes(RecordingSplitMode.Duration, durationSeconds, sizeMb, sampleRate),
            RecordingSplitMode.Size => encodedBytes >= LimitBytes(RecordingSplitMode.Size, durationSeconds, sizeMb, sampleRate),
            _ => false,
        };

    public static string SegmentPath(string basePath, int segmentIndex)
    {
        if (segmentIndex <= 1) return basePath;
        var directory = Path.GetDirectoryName(basePath) ?? string.Empty;
        var stem = Path.GetFileNameWithoutExtension(basePath);
        var extension = Path.GetExtension(basePath);
        if (string.IsNullOrEmpty(extension)) extension = ".wav";
        return Path.Combine(directory, string.Create(CultureInfo.InvariantCulture, $"{stem}_part{segmentIndex:000}{extension}"));
    }
}
