using System.Text.Json;

namespace AetherSdr.Core.Engine;

public sealed class IqRecordingMetadata
{
    public string RecordingFile { get; set; } = string.Empty;
    public string Format { get; set; } = IqRecordingPolicy.FormatLabel;
    public string SampleFormat { get; set; } = IqRecordingPolicy.SampleFormat;
    public int SampleRateHz { get; set; } = IqRecordingPolicy.DefaultSampleRateHz;
    public double CenterFrequencyHz { get; set; }
    public double CenterFrequencyMHz { get; set; }
    public double VfoFrequencyHz { get; set; }
    public double VfoFrequencyMHz { get; set; }
    public string Mode { get; set; } = string.Empty;
    public double BandwidthHz { get; set; }
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset? EndTime { get; set; }
    public double DurationSeconds { get; set; }
    public long SampleCount { get; set; }
    public long ByteCount { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string TunerName { get; set; } = string.Empty;
    public string? EndReason { get; set; }
}

public static class IqRecordingMetadataStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string SidecarPathFor(string iqPath) => iqPath + ".json";

    public static string Serialize(IqRecordingMetadata metadata) => JsonSerializer.Serialize(metadata, JsonOptions);

    public static IqRecordingMetadata? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<IqRecordingMetadata>(json);
        }
        catch
        {
            return null;
        }
    }

    public static bool TryWrite(string iqPath, IqRecordingMetadata metadata, out string? error)
    {
        error = null;
        try
        {
            var directory = Path.GetDirectoryName(iqPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(SidecarPathFor(iqPath), Serialize(metadata));
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static IqRecordingMetadata? Read(string iqPath)
    {
        var sidecarPath = SidecarPathFor(iqPath);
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
