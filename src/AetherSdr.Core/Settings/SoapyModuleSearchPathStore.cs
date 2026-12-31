using System.Text.Encodings.Web;
using System.Text.Json;
using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Settings;

public static class SoapyModuleSearchPathStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(IEnumerable<string?>? paths)
    {
        var normalized = SoapyModuleSearchPathPolicy.Normalize(paths);
        if (normalized.Count == 0) return string.Empty;
        return JsonSerializer.Serialize(normalized, SerializerOptions);
    }

    public static List<string> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new List<string>();
        try
        {
            var parsed = JsonSerializer.Deserialize<List<string?>>(text, SerializerOptions);
            return parsed == null ? new List<string>() : SoapyModuleSearchPathPolicy.Normalize(parsed);
        }
        catch
        {
            return new List<string>();
        }
    }
}
