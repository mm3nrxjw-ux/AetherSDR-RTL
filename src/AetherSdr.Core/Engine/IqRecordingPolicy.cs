using System.Globalization;

namespace AetherSdr.Core.Engine;

public static class IqRecordingPolicy
{
    public const string FileExtension = ".iq";
    public const string SampleFormat = "U8";
    public const string FormatLabel = "Raw IQ (U8 interleaved I/Q)";
    public const int DefaultSampleRateHz = 2_048_000;
    public const int MinSampleRateHz = 100_000;
    public const int MaxSampleRateHz = 10_000_000;
    public const double MaxOffsetFraction = 0.42;

    public static int NormalizeSampleRate(int sampleRateHz) =>
        Math.Clamp(sampleRateHz, MinSampleRateHz, MaxSampleRateHz);

    public static bool IsValidSampleRate(int sampleRateHz) =>
        sampleRateHz >= MinSampleRateHz && sampleRateHz <= MaxSampleRateHz;

    public static double MaxVfoOffsetHz(int sampleRateHz) =>
        NormalizeSampleRate(sampleRateHz) * MaxOffsetFraction;

    public static double ClampVfoFrequency(double centerFrequencyHz, int sampleRateHz, double requestedVfoHz)
    {
        var maxOffset = MaxVfoOffsetHz(sampleRateHz);
        var min = centerFrequencyHz - maxOffset;
        var max = centerFrequencyHz + maxOffset;
        if (double.IsNaN(requestedVfoHz)) return centerFrequencyHz;
        if (requestedVfoHz < min) return min;
        if (requestedVfoHz > max) return max;
        return requestedVfoHz;
    }

    public static long BytesPerSecond(int sampleRateHz) =>
        (long)NormalizeSampleRate(sampleRateHz) * 2;

    public static double DurationSeconds(long byteCount, int sampleRateHz) =>
        byteCount <= 0 ? 0 : byteCount / (double)BytesPerSecond(sampleRateHz);

    public static long SampleCount(long byteCount) => byteCount <= 0 ? 0 : byteCount / 2;

    public static string BuildFileName(DateTime localTime) =>
        string.Create(CultureInfo.InvariantCulture, $"aether_iq_{localTime:yyyyMMdd_HHmmss}.iq");

    public static string BuildUniquePath(string directory, DateTime localTime)
    {
        var candidate = Path.Combine(directory, BuildFileName(localTime));
        if (!File.Exists(candidate) && !File.Exists(IqRecordingMetadataStore.SidecarPathFor(candidate))) return candidate;
        var stem = Path.GetFileNameWithoutExtension(candidate);
        for (var i = 2; i < 1000; i++)
        {
            var numbered = Path.Combine(directory, string.Create(CultureInfo.InvariantCulture, $"{stem}_{i}{FileExtension}"));
            if (!File.Exists(numbered) && !File.Exists(IqRecordingMetadataStore.SidecarPathFor(numbered))) return numbered;
        }

        return Path.Combine(directory, string.Create(CultureInfo.InvariantCulture, $"{stem}_{DateTime.Now.Ticks}{FileExtension}"));
    }

    public static string NormalizePlaybackPath(string path)
    {
        var trimmed = path.Trim();
        if (trimmed.EndsWith(".iq.json", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed[..^5];
        }

        return trimmed;
    }

    public static string FormatDuration(double seconds)
    {
        if (double.IsNaN(seconds) || seconds < 0) seconds = 0;
        var total = (int)Math.Floor(seconds);
        var hours = total / 3600;
        var minutes = (total % 3600) / 60;
        var secs = total % 60;
        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours:00}:{minutes:00}:{secs:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes:00}:{secs:00}");
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return string.Create(CultureInfo.InvariantCulture, $"{Math.Max(0, bytes)} B");
        if (bytes < 1024L * 1024L) return string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0:0.0} KB");
        if (bytes < 1024L * 1024L * 1024L) return string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024.0 * 1024.0):0.0} MB");
        return string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB");
    }

    public static string FormatSampleRate(int sampleRateHz) =>
        string.Create(CultureInfo.InvariantCulture, $"{NormalizeSampleRate(sampleRateHz) / 1e6:0.###} MS/s");

    public static string FormatFrequencyMHz(double frequencyHz) =>
        string.Create(CultureInfo.InvariantCulture, $"{frequencyHz / 1e6:0.000000} MHz");

    public static string FormatRecordingSummary(string fileName, int sampleRateHz, double centerFrequencyHz, double vfoFrequencyHz) =>
        string.Create(CultureInfo.InvariantCulture, $"{fileName} · {FormatSampleRate(sampleRateHz)} · center {FormatFrequencyMHz(centerFrequencyHz)} · VFO {FormatFrequencyMHz(vfoFrequencyHz)}");
}
