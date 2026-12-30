using System.Text.Encodings.Web;
using System.Text.Json;

namespace AetherSdr.Core.Settings;

public sealed class ScanRange
{
    public string Name { get; set; } = string.Empty;
    public double StartHz { get; set; }
    public double EndHz { get; set; }
    public double StepHz { get; set; } = 25_000;
}

public static class ScanRangeStore
{
    public const int MaxNameLength = 40;
    public const double MinStepHz = 100;
    public const double MaxStepHz = 5_000_000;
    public const double DefaultStepHz = 25_000;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(IEnumerable<ScanRange> ranges)
    {
        var normalized = Normalize(ranges);
        return normalized.Count == 0 ? string.Empty : JsonSerializer.Serialize(normalized, SerializerOptions);
    }

    public static List<ScanRange> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new List<ScanRange>();
        try
        {
            var parsed = JsonSerializer.Deserialize<List<ScanRange>>(text, SerializerOptions);
            return parsed == null ? new List<ScanRange>() : Normalize(parsed);
        }
        catch
        {
            return new List<ScanRange>();
        }
    }

    public static List<ScanRange> Normalize(IEnumerable<ScanRange> ranges)
    {
        var normalized = new List<ScanRange>();
        foreach (var range in ranges)
        {
            if (!double.IsFinite(range.StartHz) || !double.IsFinite(range.EndHz)) continue;
            if (range.StartHz <= 0 || range.EndHz <= 0) continue;
            var start = Math.Min(range.StartHz, range.EndHz);
            var end = Math.Max(range.StartHz, range.EndHz);
            var step = double.IsFinite(range.StepHz) && range.StepHz > 0
                ? Math.Clamp(range.StepHz, MinStepHz, MaxStepHz)
                : DefaultStepHz;
            var name = NormalizeName(range.Name, start, end);
            var copy = new ScanRange { Name = name, StartHz = start, EndHz = end, StepHz = step };
            var existingIndex = normalized.FindIndex(candidate =>
                string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existingIndex >= 0) normalized[existingIndex] = copy;
            else normalized.Add(copy);
        }

        return normalized;
    }

    public static string NormalizeName(string? name, double startHz, double endHz)
    {
        var collapsed = string.IsNullOrWhiteSpace(name)
            ? string.Empty
            : string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (collapsed.Length == 0)
        {
            collapsed = $"{FrequencyParser.FormatMHz(startHz)}-{FrequencyParser.FormatMHz(endHz)} MHz";
        }

        return collapsed.Length <= MaxNameLength ? collapsed : collapsed[..MaxNameLength].Trim();
    }

    public static string FormatStepHz(double stepHz)
    {
        if (stepHz >= 1e6) return $"{stepHz / 1e6:0.###} MHz";
        if (stepHz >= 1e3) return $"{stepHz / 1e3:0.###} kHz";
        return $"{stepHz:0.###} Hz";
    }
}
