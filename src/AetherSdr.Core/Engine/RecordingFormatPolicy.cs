using System.Globalization;

namespace AetherSdr.Core.Engine;

public enum RecordingFormat
{
    Wav,
    Flac,
    Ogg,
}

public static class RecordingFormatPolicy
{
    public static RecordingFormat Normalize(RecordingFormat format) =>
        Enum.IsDefined(typeof(RecordingFormat), format) ? format : RecordingFormat.Wav;

    public static string Extension(RecordingFormat format) =>
        Normalize(format) switch
        {
            RecordingFormat.Flac => ".flac",
            RecordingFormat.Ogg => ".ogg",
            _ => ".wav",
        };

    public static string Label(RecordingFormat format) =>
        Normalize(format) switch
        {
            RecordingFormat.Flac => "FLAC",
            RecordingFormat.Ogg => "OGG Vorbis",
            _ => "WAV",
        };

    public static string FormatSummary(RecordingFormat format) =>
        Normalize(format) switch
        {
            RecordingFormat.Flac => "FLAC · lossless compression, 48 kHz 16-bit stereo",
            RecordingFormat.Ogg => "OGG Vorbis · lossy compression, 48 kHz stereo",
            _ => "WAV · uncompressed 48 kHz 16-bit stereo",
        };

    public static string SidecarSummary(RecordingFormat format) =>
        string.Create(CultureInfo.InvariantCulture, $"Metadata: {Extension(format)}.json sidecar · frequency, mode, start and end time");
}
