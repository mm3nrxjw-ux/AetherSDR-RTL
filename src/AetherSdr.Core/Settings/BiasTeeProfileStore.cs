using System.Text.Encodings.Web;
using System.Text.Json;

namespace AetherSdr.Core.Settings;

public static class BiasTeeProfileStore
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

    public static bool TryGet(IReadOnlyDictionary<string, bool>? profiles, string? key, out bool enabled)
    {
        enabled = false;
        if (profiles == null || profiles.Count == 0) return false;
        var normalized = ReceiverProfilePolicy.NormalizeKey(key);
        if (normalized.Length == 0) return false;
        foreach (var pair in profiles)
        {
            if (ReceiverProfilePolicy.NormalizeKey(pair.Key).Equals(normalized, StringComparison.OrdinalIgnoreCase))
            {
                enabled = pair.Value;
                return true;
            }
        }

        return false;
    }

    public static void Set(Dictionary<string, bool> profiles, string? key, bool enabled)
    {
        var normalized = ReceiverProfilePolicy.NormalizeKey(key);
        if (normalized.Length == 0) return;
        profiles[normalized] = enabled;
    }
}
