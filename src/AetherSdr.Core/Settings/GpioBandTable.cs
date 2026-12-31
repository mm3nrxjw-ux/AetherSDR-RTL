using System.Text.Encodings.Web;
using System.Text.Json;
using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Settings;

public sealed record GpioBandSetting(string Bank, uint Value);

public static class GpioBandStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(IReadOnlyDictionary<string, GpioBandSetting> mappings)
    {
        var normalized = new Dictionary<string, GpioBandSetting>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in mappings)
        {
            var name = NormalizeBandName(pair.Key);
            if (name.Length == 0 || pair.Value == null) continue;
            var bank = NormalizeBankName(pair.Value.Bank);
            if (bank.Length == 0) continue;
            normalized[name] = new GpioBandSetting(bank, pair.Value.Value);
        }

        if (normalized.Count == 0) return string.Empty;
        var ordered = normalized
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        return JsonSerializer.Serialize(ordered, SerializerOptions);
    }

    public static Dictionary<string, GpioBandSetting> Parse(string? text)
    {
        var mappings = new Dictionary<string, GpioBandSetting>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text)) return mappings;
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, GpioBandSetting>>(text, SerializerOptions);
            if (parsed == null) return mappings;
            foreach (var pair in parsed)
            {
                var name = NormalizeBandName(pair.Key);
                if (name.Length == 0 || pair.Value == null) continue;
                var bank = NormalizeBankName(pair.Value.Bank);
                if (bank.Length == 0) continue;
                mappings[name] = new GpioBandSetting(bank, pair.Value.Value);
            }
        }
        catch
        {
            mappings.Clear();
        }

        return mappings;
    }

    public static GpioBandSetting? GetMapping(IReadOnlyDictionary<string, GpioBandSetting> mappings, string? bandName)
    {
        var name = NormalizeBandName(bandName);
        if (name.Length == 0) return null;
        return mappings.TryGetValue(name, out var mapping) ? mapping : null;
    }

    public static uint InferDirectionMask(IReadOnlyDictionary<string, GpioBandSetting> mappings, string? bankName)
    {
        var bank = NormalizeBankName(bankName);
        if (bank.Length == 0) return 0;
        uint mask = 0;
        foreach (var pair in mappings)
        {
            if (pair.Value == null) continue;
            if (string.Equals(NormalizeBankName(pair.Value.Bank), bank, StringComparison.OrdinalIgnoreCase))
            {
                mask |= pair.Value.Value;
            }
        }

        return mask;
    }

    public static string NormalizeBandName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        return string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    public static string NormalizeBankName(string? name) =>
        string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim();
}

public static class GpioDirectionStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(IReadOnlyDictionary<string, uint> directions)
    {
        var normalized = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in directions)
        {
            var bank = GpioBandStore.NormalizeBankName(pair.Key);
            if (bank.Length == 0) continue;
            normalized[bank] = pair.Value;
        }

        if (normalized.Count == 0) return string.Empty;
        var ordered = normalized
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        return JsonSerializer.Serialize(ordered, SerializerOptions);
    }

    public static Dictionary<string, uint> Parse(string? text)
    {
        var directions = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text)) return directions;
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, uint>>(text, SerializerOptions);
            if (parsed == null) return directions;
            foreach (var pair in parsed)
            {
                var bank = GpioBandStore.NormalizeBankName(pair.Key);
                if (bank.Length == 0) continue;
                directions[bank] = pair.Value;
            }
        }
        catch
        {
            directions.Clear();
        }

        return directions;
    }

    public static bool TryGetDirection(IReadOnlyDictionary<string, uint> directions, string? bankName, out uint mask)
    {
        mask = 0;
        var bank = GpioBandStore.NormalizeBankName(bankName);
        if (bank.Length == 0) return false;
        return directions.TryGetValue(bank, out mask);
    }
}
