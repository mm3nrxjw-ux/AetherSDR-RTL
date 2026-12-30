using System.Text.Encodings.Web;
using System.Text.Json;

namespace AetherSdr.Core.Settings;

public static class GainCalibrationStore
{
    public const double MinCorrectionDb = -100.0;
    public const double MaxCorrectionDb = 30.0;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(IReadOnlyDictionary<string, double> corrections)
    {
        var normalized = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in corrections)
        {
            var name = NormalizeName(pair.Key);
            if (name.Length == 0) continue;
            var correction = NormalizeCorrectionDb(pair.Value);
            if (correction == 0) normalized.Remove(name);
            else normalized[name] = correction;
        }

        if (normalized.Count == 0) return string.Empty;
        var ordered = normalized
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        return JsonSerializer.Serialize(ordered, SerializerOptions);
    }

    public static Dictionary<string, double> Parse(string? text)
    {
        var corrections = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text)) return corrections;
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, double>>(text, SerializerOptions);
            if (parsed == null) return corrections;
            foreach (var pair in parsed)
            {
                var name = NormalizeName(pair.Key);
                if (name.Length == 0) continue;
                var correction = NormalizeCorrectionDb(pair.Value);
                if (correction != 0) corrections[name] = correction;
            }
        }
        catch
        {
            corrections.Clear();
        }

        return corrections;
    }

    public static double GetCorrection(IReadOnlyDictionary<string, double> corrections, string? bandName)
    {
        if (string.IsNullOrWhiteSpace(bandName)) return 0;
        var name = NormalizeName(bandName);
        if (name.Length == 0) return 0;
        return corrections.TryGetValue(name, out var correction) ? NormalizeCorrectionDb(correction) : 0;
    }

    public static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        return string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    public static double NormalizeCorrectionDb(double value)
    {
        if (!double.IsFinite(value)) return 0;
        var clamped = Math.Clamp(value, MinCorrectionDb, MaxCorrectionDb);
        var rounded = Math.Round(clamped, 1, MidpointRounding.AwayFromZero);
        return rounded == 0 ? 0 : rounded;
    }
}
