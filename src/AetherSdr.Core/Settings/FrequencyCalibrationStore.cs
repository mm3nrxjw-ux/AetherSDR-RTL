using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace AetherSdr.Core.Settings;

public static class FrequencyCalibrationStore
{
    public const double MinOffsetHz = -100_000.0;
    public const double MaxOffsetHz = 100_000.0;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(IReadOnlyDictionary<string, double> offsets)
    {
        var normalized = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in offsets)
        {
            var key = NormalizeKey(pair.Key);
            if (key.Length == 0) continue;
            var offset = NormalizeOffsetHz(pair.Value);
            if (offset == 0) normalized.Remove(key);
            else normalized[key] = offset;
        }

        if (normalized.Count == 0) return string.Empty;
        var ordered = normalized
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        return JsonSerializer.Serialize(ordered, SerializerOptions);
    }

    public static Dictionary<string, double> Parse(string? text)
    {
        var offsets = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text)) return offsets;
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, double>>(text, SerializerOptions);
            if (parsed == null) return offsets;
            foreach (var pair in parsed)
            {
                var key = NormalizeKey(pair.Key);
                if (key.Length == 0) continue;
                var offset = NormalizeOffsetHz(pair.Value);
                if (offset != 0) offsets[key] = offset;
            }
        }
        catch
        {
            offsets.Clear();
        }

        return offsets;
    }

    public static double GetOffset(IReadOnlyDictionary<string, double> offsets, string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return 0;
        var normalized = NormalizeKey(key);
        if (normalized.Length == 0) return 0;
        return offsets.TryGetValue(normalized, out var offset) ? NormalizeOffsetHz(offset) : 0;
    }

    public static string NormalizeKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;
        return string.Join(' ', key.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    public static double NormalizeOffsetHz(double value)
    {
        if (!double.IsFinite(value)) return 0;
        var clamped = Math.Clamp(value, MinOffsetHz, MaxOffsetHz);
        var rounded = Math.Round(clamped, 0, MidpointRounding.AwayFromZero);
        return rounded == 0 ? 0 : rounded;
    }

    public static string FormatOffsetHz(double value)
    {
        var offset = NormalizeOffsetHz(value);
        if (offset == 0) return "0 Hz";
        return offset > 0
            ? string.Create(CultureInfo.InvariantCulture, $"+{offset:0} Hz")
            : string.Create(CultureInfo.InvariantCulture, $"{offset:0} Hz");
    }
}
