using System.Text.Encodings.Web;
using System.Text.Json;
using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Settings;

public static class SoapyStreamArgsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(IReadOnlyDictionary<string, string>? args)
    {
        var normalized = SoapyStreamArgsPolicy.Normalize(args);
        if (normalized.Count == 0) return string.Empty;
        var ordered = normalized
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        return JsonSerializer.Serialize(ordered, SerializerOptions);
    }

    public static Dictionary<string, string> Parse(string? text)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text)) return result;
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(text, SerializerOptions);
            if (parsed == null) return result;
            foreach (var pair in parsed)
            {
                var key = (pair.Key ?? string.Empty).Trim();
                var value = (pair.Value ?? string.Empty).Trim();
                if (!SoapyStreamArgsPolicy.IsValidKey(key) || !SoapyStreamArgsPolicy.IsValidValue(value)) continue;
                result[key] = value;
            }
        }
        catch
        {
            result.Clear();
        }

        return result;
    }
}
