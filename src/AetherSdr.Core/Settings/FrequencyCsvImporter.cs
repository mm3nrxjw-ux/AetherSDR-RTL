using System.Globalization;
using System.Text;

namespace AetherSdr.Core.Settings;

public sealed record FrequencyCsvRow(string Bank, string Name, double FrequencyHz);

public sealed record FrequencyCsvParseResult(List<FrequencyCsvRow> Rows, int SkippedRows, string? Error);

public sealed class FrequencyCsvImportResult
{
    public List<MemoryBank> Banks { get; init; } = new();
    public int ImportedChannels { get; init; }
    public int AddedChannels { get; init; }
    public int UpdatedChannels { get; init; }
    public int SkippedRows { get; init; }
    public List<string> BankNames { get; init; } = new();
    public string? Error { get; init; }
    public bool Success => Error == null && ImportedChannels > 0;
}

public static class FrequencyCsvImporter
{
    public static FrequencyCsvImportResult Import(
        string? csv,
        IReadOnlyList<MemoryBank> existingBanks,
        string? selectedBankName = null,
        string? fallbackBankName = null)
    {
        var banks = MemoryBankStore.Normalize(existingBanks);
        var parsed = Parse(csv);
        if (parsed.Error != null)
        {
            return new FrequencyCsvImportResult { Banks = banks, Error = parsed.Error };
        }

        var defaultBank = MemoryBankStore.NormalizeName(
            !string.IsNullOrWhiteSpace(selectedBankName) ? selectedBankName : fallbackBankName);
        if (defaultBank.Length == 0) defaultBank = "Imported";

        var added = 0;
        var updated = 0;
        var imported = 0;
        var affected = new List<string>();
        foreach (var row in parsed.Rows)
        {
            var bankName = row.Bank.Length > 0 ? row.Bank : defaultBank;
            var bank = banks.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, bankName, StringComparison.OrdinalIgnoreCase));
            if (bank == null)
            {
                bank = new MemoryBank { Name = bankName };
                banks.Add(bank);
            }

            var channel = bank.Channels.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, row.Name, StringComparison.OrdinalIgnoreCase));
            if (channel != null)
            {
                channel.FrequencyHz = row.FrequencyHz;
                updated++;
            }
            else
            {
                bank.Channels.Add(new MemoryChannel { Name = row.Name, FrequencyHz = row.FrequencyHz });
                added++;
            }

            imported++;
            if (!affected.Any(name => string.Equals(name, bank.Name, StringComparison.OrdinalIgnoreCase)))
            {
                affected.Add(bank.Name);
            }
        }

        return new FrequencyCsvImportResult
        {
            Banks = MemoryBankStore.Normalize(banks),
            ImportedChannels = imported,
            AddedChannels = added,
            UpdatedChannels = updated,
            SkippedRows = parsed.SkippedRows,
            BankNames = affected,
        };
    }

    public static FrequencyCsvParseResult Parse(string? csv)
    {
        var rows = new List<FrequencyCsvRow>();
        if (string.IsNullOrWhiteSpace(csv)) return new FrequencyCsvParseResult(rows, 0, "CSV file is empty.");
        if (csv[0] == '\uFEFF') csv = csv[1..];

        var rawRows = ParseRows(csv)
            .Where(row => row.Any(field => !string.IsNullOrWhiteSpace(field)))
            .Where(row => !(row.Count > 0 && row[0].TrimStart().StartsWith("#", StringComparison.Ordinal)))
            .ToList();
        if (rawRows.Count == 0) return new FrequencyCsvParseResult(rows, 0, "CSV file is empty.");

        var frequencyColumn = -1;
        var nameColumn = -1;
        var bankColumn = -1;
        var unitMultiplier = 1e6;
        var firstRow = rawRows[0];
        for (var i = 0; i < firstRow.Count; i++)
        {
            var header = NormalizeHeader(firstRow[i]);
            if (header.Length == 0) continue;
            if (frequencyColumn < 0 && IsFrequencyHeader(header))
            {
                frequencyColumn = i;
                unitMultiplier = DetectUnit(header);
            }
            else if (bankColumn < 0 && IsBankHeader(header))
            {
                bankColumn = i;
            }
            else if (nameColumn < 0 && IsNameHeader(header))
            {
                nameColumn = i;
            }
        }

        var startRow = 0;
        if (frequencyColumn >= 0)
        {
            startRow = 1;
        }
        else
        {
            for (var i = 0; i < firstRow.Count; i++)
            {
                if (TryParseCsvFrequency(firstRow[i], 1e6, out _))
                {
                    frequencyColumn = i;
                    break;
                }
            }

            if (frequencyColumn < 0)
            {
                return new FrequencyCsvParseResult(rows, 0, "CSV must include a frequency column, for example Name, Frequency.");
            }

            for (var i = 0; i < firstRow.Count; i++)
            {
                if (i == frequencyColumn || string.IsNullOrWhiteSpace(firstRow[i])) continue;
                if (!TryParseCsvFrequency(firstRow[i], 1e6, out _))
                {
                    nameColumn = i;
                    break;
                }
            }

            if (nameColumn < 0)
            {
                for (var i = 0; i < firstRow.Count; i++)
                {
                    if (i == frequencyColumn || string.IsNullOrWhiteSpace(firstRow[i])) continue;
                    nameColumn = i;
                    break;
                }
            }
        }

        var skipped = 0;
        for (var rowIndex = startRow; rowIndex < rawRows.Count; rowIndex++)
        {
            var row = rawRows[rowIndex];
            if (frequencyColumn >= row.Count ||
                !TryParseCsvFrequency(row[frequencyColumn], unitMultiplier, out var frequencyHz) ||
                frequencyHz < MemoryBankStore.MinFrequencyHz ||
                frequencyHz > MemoryBankStore.MaxFrequencyHz)
            {
                skipped++;
                continue;
            }

            var name = nameColumn >= 0 && nameColumn < row.Count
                ? MemoryBankStore.NormalizeName(row[nameColumn])
                : string.Empty;
            if (name.Length == 0) name = $"{FrequencyParser.FormatMHz(frequencyHz)} MHz";
            var bank = bankColumn >= 0 && bankColumn < row.Count
                ? MemoryBankStore.NormalizeName(row[bankColumn])
                : string.Empty;
            rows.Add(new FrequencyCsvRow(bank, name, frequencyHz));
        }

        if (rows.Count == 0)
        {
            return new FrequencyCsvParseResult(rows, skipped, "No valid channels found in the CSV.");
        }

        return new FrequencyCsvParseResult(rows, skipped, null);
    }

    private static string NormalizeHeader(string text) =>
        new(text.Trim().ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static bool IsFrequencyHeader(string header) =>
        header.Contains("freq", StringComparison.Ordinal) ||
        header.Contains("frequency", StringComparison.Ordinal) ||
        header is "mhz" or "khz" or "hz";

    private static bool IsBankHeader(string header) =>
        header.Contains("bank", StringComparison.Ordinal) ||
        header.Contains("group", StringComparison.Ordinal) ||
        header.Contains("category", StringComparison.Ordinal) ||
        header == "list";

    private static bool IsNameHeader(string header) =>
        header is "name" or "channel" or "channelname" or "label" or "title" or "description" or "station" or "callsign" ||
        header.Contains("name", StringComparison.Ordinal) ||
        header.Contains("channel", StringComparison.Ordinal) ||
        header.Contains("label", StringComparison.Ordinal) ||
        header.Contains("title", StringComparison.Ordinal) ||
        header.Contains("station", StringComparison.Ordinal) ||
        header.Contains("callsign", StringComparison.Ordinal) ||
        header.Contains("description", StringComparison.Ordinal);

    private static double DetectUnit(string header)
    {
        if (header.Contains("khz", StringComparison.Ordinal)) return 1e3;
        if (header.Contains("mhz", StringComparison.Ordinal)) return 1e6;
        if (header.EndsWith("hz", StringComparison.Ordinal)) return 1.0;
        return 1e6;
    }

    private static bool TryParseCsvFrequency(string text, double unitMultiplier, out double frequencyHz)
    {
        frequencyHz = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var trimmed = text.Trim();
        if (trimmed.Any(char.IsLetter))
        {
            return FrequencyParser.TryParseHz(trimmed, out frequencyHz);
        }

        if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
            !double.TryParse(trimmed, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
        {
            return false;
        }

        if (!double.IsFinite(value) || value <= 0) return false;
        frequencyHz = value * unitMultiplier;
        return double.IsFinite(frequencyHz) && frequencyHz > 0;
    }

    private static List<List<string>> ParseRows(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"' && field.ToString().Trim().Length == 0)
            {
                field.Clear();
                inQuotes = true;
            }
            else if (c == ',')
            {
                row.Add(field.ToString().Trim());
                field.Clear();
            }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(field.ToString().Trim());
                field.Clear();
                rows.Add(row);
                row = new List<string>();
            }
            else
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString().Trim());
            rows.Add(row);
        }

        return rows;
    }
}
