using System.Text.Encodings.Web;
using System.Text.Json;
using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Settings;

public static class GainStageStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(IReadOnlyDictionary<string, int> tenthsByStage)
    {
        var normalized = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in tenthsByStage)
        {
            var name = GainStagePolicy.NormalizeName(pair.Key);
            if (name.Length == 0) continue;
            normalized[name] = pair.Value;
        }

        if (normalized.Count == 0) return string.Empty;
        var ordered = normalized
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        return JsonSerializer.Serialize(ordered, SerializerOptions);
    }

    public static Dictionary<string, int> Parse(string? text)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text)) return result;
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, int>>(text, SerializerOptions);
            if (parsed == null) return result;
            foreach (var pair in parsed)
            {
                var name = GainStagePolicy.NormalizeName(pair.Key);
                if (name.Length == 0) continue;
                result[name] = pair.Value;
            }
        }
        catch
        {
            result.Clear();
        }

        return result;
    }

    public static bool TryGetTenthDb(IReadOnlyDictionary<string, int>? saved, string? stageName, out int tenthDb)
    {
        tenthDb = 0;
        if (saved == null || saved.Count == 0) return false;
        var name = GainStagePolicy.NormalizeName(stageName);
        if (name.Length == 0) return false;
        foreach (var pair in saved)
        {
            if (GainStagePolicy.NormalizeName(pair.Key).Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                tenthDb = pair.Value;
                return true;
            }
        }

        return false;
    }

    public static int ResolveTenthDb(IReadOnlyDictionary<string, int>? saved, GainStage stage)
    {
        if (!TryGetTenthDb(saved, stage.Name, out var savedTenthDb)) return stage.TenthDb;
        return GainStagePolicy.QuantizeTenthDb(savedTenthDb, stage.MinTenthDb, stage.MaxTenthDb, stage.StepTenthDb);
    }
}
