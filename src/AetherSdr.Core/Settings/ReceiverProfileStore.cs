using System.Text.Encodings.Web;
using System.Text.Json;

namespace AetherSdr.Core.Settings;

/// <summary>
/// Stable receiver profile identity for per-profile settings such as I/Q swap.
/// The model id identifies the receiver model; when a dongle serial is known or
/// pinned it is appended so two dongles of the same model can keep separate profiles.
/// </summary>
public static class ReceiverProfilePolicy
{
    public static string BuildKey(string? modelId, string? serial)
    {
        var model = NormalizePart(modelId).ToLowerInvariant();
        var normalizedSerial = NormalizePart(serial).ToLowerInvariant();
        if (model.Length == 0 && normalizedSerial.Length == 0) return string.Empty;
        if (model.Length == 0) return "serial:" + normalizedSerial;
        return normalizedSerial.Length == 0 ? model : $"{model}|serial:{normalizedSerial}";
    }

    public static string NormalizeKey(string? key) => NormalizePart(key).ToLowerInvariant();

    private static string NormalizePart(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
}

public static class SwapIqProfileStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(IReadOnlyDictionary<string, bool> profiles)
    {
        var normalized = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in profiles)
        {
            var key = ReceiverProfilePolicy.NormalizeKey(pair.Key);
            if (key.Length == 0) continue;
            normalized[key] = pair.Value;
        }

        if (normalized.Count == 0) return string.Empty;
        var ordered = normalized
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        return JsonSerializer.Serialize(ordered, SerializerOptions);
    }

    public static Dictionary<string, bool> Parse(string? text)
    {
        var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text)) return result;
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, bool>>(text, SerializerOptions);
            if (parsed == null) return result;
            foreach (var pair in parsed)
            {
                var key = ReceiverProfilePolicy.NormalizeKey(pair.Key);
                if (key.Length == 0) continue;
                result[key] = pair.Value;
            }
        }
        catch
        {
            result.Clear();
        }

        return result;
    }

    public static bool TryGet(IReadOnlyDictionary<string, bool>? profiles, string? key, out bool swapped)
    {
        swapped = false;
        if (profiles == null || profiles.Count == 0) return false;
        var normalized = ReceiverProfilePolicy.NormalizeKey(key);
        if (normalized.Length == 0) return false;
        foreach (var pair in profiles)
        {
            if (ReceiverProfilePolicy.NormalizeKey(pair.Key).Equals(normalized, StringComparison.OrdinalIgnoreCase))
            {
                swapped = pair.Value;
                return true;
            }
        }

        return false;
    }

    public static void Set(Dictionary<string, bool> profiles, string? key, bool swapped)
    {
        var normalized = ReceiverProfilePolicy.NormalizeKey(key);
        if (normalized.Length == 0) return;
        profiles[normalized] = swapped;
    }
}
