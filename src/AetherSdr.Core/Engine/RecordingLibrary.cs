using System.Globalization;

namespace AetherSdr.Core.Engine;

public enum RecordingKind
{
    Audio,
    Iq,
}

public sealed record RecordingLibraryEntry(
    string Path,
    string FileName,
    RecordingKind Kind,
    string Format,
    double FrequencyMHz,
    string Mode,
    DateTimeOffset? StartTime,
    double DurationSeconds,
    long SizeBytes,
    string SearchText)
{
    public string DisplayText
    {
        get
        {
            var parts = new List<string> { FileName };
            parts.Add(Kind == RecordingKind.Iq ? "IQ" : Format);
            if (FrequencyMHz > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"{FrequencyMHz:0.000000} MHz"));
            if (!string.IsNullOrWhiteSpace(Mode)) parts.Add(Mode);
            if (StartTime.HasValue) parts.Add(StartTime.Value.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            if (DurationSeconds > 0) parts.Add(FormatDuration(DurationSeconds));
            return string.Join(" · ", parts);
        }
    }

    public override string ToString() => DisplayText;

    public static string FormatDuration(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0) return "0:00";
        var span = TimeSpan.FromSeconds(seconds);
        return span.TotalHours >= 1
            ? span.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : span.ToString(@"m\:ss", CultureInfo.InvariantCulture);
    }
}

public static class RecordingLibrary
{
    public static string RecordingsDirectory
    {
        get
        {
            var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrWhiteSpace(documents)) documents = AppContext.BaseDirectory;
            return Path.Combine(documents, "AetherSDR", "Recordings");
        }
    }

    public static List<RecordingLibraryEntry> Scan(string? directory = null)
    {
        var folder = string.IsNullOrWhiteSpace(directory) ? RecordingsDirectory : directory;
        var entries = new List<RecordingLibraryEntry>();
        if (!Directory.Exists(folder)) return entries;
        try
        {
            foreach (var path in Directory.EnumerateFiles(folder))
            {
                var extension = Path.GetExtension(path).ToLowerInvariant();
                if (extension is not (".wav" or ".flac" or ".ogg" or ".iq")) continue;
                var entry = BuildEntry(path, extension == ".iq" ? RecordingKind.Iq : RecordingKind.Audio);
                if (entry != null) entries.Add(entry);
            }
        }
        catch
        {
            return entries.OrderByDescending(entry => entry.StartTime ?? DateTimeOffset.MinValue).ToList();
        }

        return entries
            .OrderByDescending(entry => entry.StartTime ?? DateTimeOffset.MinValue)
            .ThenBy(entry => entry.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static List<RecordingLibraryEntry> Search(IEnumerable<RecordingLibraryEntry> entries, string? query)
    {
        var tokens = (query ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(token => token.ToLowerInvariant())
            .ToArray();
        if (tokens.Length == 0) return entries.ToList();
        return entries
            .Where(entry => tokens.All(token => entry.SearchText.Contains(token, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    private static RecordingLibraryEntry? BuildEntry(string path, RecordingKind kind)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            var fileName = info.Name;
            var format = kind == RecordingKind.Iq
                ? "IQ"
                : Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
            double frequencyMHz = 0;
            var mode = string.Empty;
            DateTimeOffset? startTime = info.CreationTime;
            double duration = 0;
            var device = string.Empty;
            var tuner = string.Empty;
            if (kind == RecordingKind.Iq)
            {
                var metadata = IqRecordingMetadataStore.Read(path);
                if (metadata != null)
                {
                    frequencyMHz = metadata.VfoFrequencyMHz > 0
                        ? metadata.VfoFrequencyMHz
                        : metadata.CenterFrequencyMHz > 0
                            ? metadata.CenterFrequencyMHz
                            : metadata.CenterFrequencyHz / 1_000_000.0;
                    mode = metadata.Mode ?? string.Empty;
                    if (metadata.StartTime != default) startTime = metadata.StartTime;
                    duration = metadata.DurationSeconds > 0
                        ? metadata.DurationSeconds
                        : IqRecordingPolicy.DurationSeconds(info.Length, metadata.SampleRateHz);
                    device = metadata.DeviceName ?? string.Empty;
                    tuner = metadata.TunerName ?? string.Empty;
                }
                else
                {
                    duration = IqRecordingPolicy.DurationSeconds(info.Length, IqRecordingPolicy.DefaultSampleRateHz);
                }
            }
            else
            {
                var metadata = RecordingMetadataStore.Read(path);
                if (metadata != null)
                {
                    frequencyMHz = metadata.FrequencyMHz > 0
                        ? metadata.FrequencyMHz
                        : metadata.FrequencyHz / 1_000_000.0;
                    mode = metadata.Mode ?? string.Empty;
                    if (metadata.StartTime != default) startTime = metadata.StartTime;
                    duration = metadata.DurationSeconds;
                    device = metadata.DeviceName ?? string.Empty;
                    tuner = metadata.TunerName ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(metadata.Format)) format = metadata.Format;
                }
            }

            var searchText = string.Join(' ',
                fileName,
                kind == RecordingKind.Iq ? "iq" : "audio",
                format,
                frequencyMHz > 0 ? frequencyMHz.ToString("0.000000", CultureInfo.InvariantCulture) + " MHz" : string.Empty,
                mode,
                startTime?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? string.Empty,
                device,
                tuner);
            return new RecordingLibraryEntry(path, fileName, kind, format, frequencyMHz, mode, startTime, duration, info.Length, searchText);
        }
        catch
        {
            return null;
        }
    }
}
