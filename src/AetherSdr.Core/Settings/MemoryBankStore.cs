using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace AetherSdr.Core.Settings;

public sealed class MemoryChannel
{
    public string Name { get; set; } = string.Empty;
    public double FrequencyHz { get; set; }
}

public sealed class MemoryBank
{
    public string Name { get; set; } = string.Empty;
    public List<MemoryChannel> Channels { get; set; } = new();
}

public static class MemoryBankStore
{
    public const int MaxNameLength = 40;
    public const double MinFrequencyHz = 500_000;
    public const double MaxFrequencyHz = 1_766_000_000;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(IEnumerable<MemoryBank> banks)
    {
        var normalized = Normalize(banks);
        return normalized.Count == 0 ? string.Empty : JsonSerializer.Serialize(normalized, SerializerOptions);
    }

    public static List<MemoryBank> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new List<MemoryBank>();
        try
        {
            var parsed = JsonSerializer.Deserialize<List<MemoryBank>>(text, SerializerOptions);
            return parsed == null ? new List<MemoryBank>() : Normalize(parsed);
        }
        catch
        {
            return new List<MemoryBank>();
        }
    }

    public static List<MemoryBank> Normalize(IEnumerable<MemoryBank> banks)
    {
        var normalized = new List<MemoryBank>();
        foreach (var bank in banks)
        {
            var name = NormalizeName(bank.Name);
            if (name.Length == 0) continue;
            var copy = new MemoryBank { Name = name, Channels = NormalizeChannels(bank.Channels) };
            var existingIndex = normalized.FindIndex(candidate =>
                string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existingIndex >= 0) normalized[existingIndex] = copy;
            else normalized.Add(copy);
        }

        return normalized;
    }

    public static List<MemoryChannel> NormalizeChannels(IEnumerable<MemoryChannel> channels)
    {
        var normalized = new List<MemoryChannel>();
        foreach (var channel in channels)
        {
            var name = NormalizeName(channel.Name);
            if (name.Length == 0 || !double.IsFinite(channel.FrequencyHz) || channel.FrequencyHz <= 0) continue;
            normalized.Add(new MemoryChannel { Name = name, FrequencyHz = channel.FrequencyHz });
        }

        return normalized;
    }

    public static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var collapsed = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return collapsed.Length <= MaxNameLength ? collapsed : collapsed[..MaxNameLength].Trim();
    }

    public static string ExportCsv(IEnumerable<MemoryBank> banks)
    {
        var normalized = Normalize(banks);
        var sb = new StringBuilder();
        sb.AppendLine("Bank,Name,FrequencyMHz");
        foreach (var bank in normalized)
        {
            foreach (var channel in bank.Channels)
            {
                sb.Append(EscapeCsv(bank.Name)).Append(',')
                    .Append(EscapeCsv(channel.Name)).Append(',')
                    .Append((channel.FrequencyHz / 1_000_000.0).ToString("0.000000", CultureInfo.InvariantCulture))
                    .AppendLine();
            }
        }

        return sb.ToString();
    }

    private static string EscapeCsv(string value)
    {
        if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
