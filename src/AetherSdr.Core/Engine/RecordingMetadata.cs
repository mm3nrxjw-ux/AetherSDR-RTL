using System.Text.Json;

namespace AetherSdr.Core.Engine;

public sealed class RecordingMetadata
{
    public string RecordingFile { get; set; } = string.Empty;
    public int SegmentIndex { get; set; } = 1;
    public double FrequencyHz { get; set; }
    public double FrequencyMHz { get; set; }
    public string Mode { get; set; } = string.Empty;
    public string Format { get; set; } = "WAV";
    public double BandwidthHz { get; set; }
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset? EndTime { get; set; }
    public double DurationSeconds { get; set; }
    public int SampleRateHz { get; set; }
    public int BitsPerSample { get; set; } = 16;
    public int Channels { get; set; } = 2;
    public string DeviceName { get; set; } = string.Empty;
    public string TunerName { get; set; } = string.Empty;
    public string? EndReason { get; set; }
}

public static class RecordingMetadataStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string SidecarPathFor(string wavPath) => wavPath + ".json";

    public static string Serialize(RecordingMetadata metadata) => JsonSerializer.Serialize(metadata, JsonOptions);

    public static RecordingMetadata? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<RecordingMetadata>(json);
        }
        catch
        {
            return null;
        }
    }

    public static bool TryWrite(string wavPath, RecordingMetadata metadata, out string? error)
    {
        error = null;
        try
        {
            File.WriteAllText(SidecarPathFor(wavPath), Serialize(metadata));
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static RecordingMetadata? Read(string wavPath)
    {
        var sidecarPath = SidecarPathFor(wavPath);
        if (!File.Exists(sidecarPath)) return null;
        try
        {
            return Deserialize(File.ReadAllText(sidecarPath));
        }
        catch
        {
            return null;
        }
    }
}
