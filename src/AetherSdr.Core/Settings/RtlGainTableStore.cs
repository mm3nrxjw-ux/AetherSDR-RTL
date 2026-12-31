using System.Text.Json;
using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Settings;

public static class RtlGainTableStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public static string Serialize(IEnumerable<int>? steps)
    {
        var normalized = RtlGainTablePolicy.Normalize(steps);
        return normalized.Length == 0 ? string.Empty : JsonSerializer.Serialize(normalized, SerializerOptions);
    }

    public static int[] Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return Array.Empty<int>();
        try
        {
            var parsed = JsonSerializer.Deserialize<int[]>(text, SerializerOptions);
            return RtlGainTablePolicy.Normalize(parsed);
        }
        catch
        {
            return Array.Empty<int>();
        }
    }
}
