using System.Text.Encodings.Web;
using System.Text.Json;

namespace AetherSdr.Core.Settings;

public static class S9CalibrationStore
{
    public const double MinOffsetDb = -60.0;
    public const double MaxOffsetDb = 60.0;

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
            var offset = NormalizeOffsetDb(pair.Value);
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
                var offset = NormalizeOffsetDb(pair.Value);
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
        return offsets.TryGetValue(normalized, out var offset) ? NormalizeOffsetDb(offset) : 0;
    }

    public static string NormalizeKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;
        return string.Join(' ', key.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    public static double NormalizeOffsetDb(double value)
    {
        if (!double.IsFinite(value)) return 0;
        var clamped = Math.Clamp(value, MinOffsetDb, MaxOffsetDb);
        var rounded = Math.Round(clamped, 1, MidpointRounding.AwayFromZero);
        return rounded == 0 ? 0 : rounded;
    }
}
