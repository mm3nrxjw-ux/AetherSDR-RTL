using System.Globalization;
using System.Text.RegularExpressions;

namespace AetherSdr.Core.Receivers;

/// <summary>
/// User-defined RTL-SDR tuner gain steps. Values are stored as tenths of a dB and
/// are always sorted ascending with duplicates removed.
/// </summary>
public static class RtlGainTablePolicy
{
    public const int MinTenthDb = -1000;
    public const int MaxTenthDb = 1000;
    public const int MaxSteps = 64;

    private static readonly char[] Separators = { ',', ';', '\r', '\n', '\t', ' ' };

    public static int[] Normalize(IEnumerable<int>? steps)
    {
        if (steps == null) return Array.Empty<int>();
        return steps
            .Where(step => step >= MinTenthDb && step <= MaxTenthDb)
            .Distinct()
            .OrderBy(step => step)
            .Take(MaxSteps)
            .ToArray();
    }

    public static bool TryParse(string? text, out int[] steps, out string error)
    {
        steps = Array.Empty<int>();
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(text)) return true;

        var cleaned = Regex.Replace(text, @"(?<=\d)\s*db(?=\s|[,;]|$)", string.Empty, RegexOptions.IgnoreCase);
        var tokens = cleaned
            .Split(Separators, StringSplitOptions.RemoveEmptyEntries)
            .Select(token => token.Trim())
            .Where(token => token.Length > 0)
            .ToArray();
        if (tokens.Length == 0) return true;

        var values = new List<int>(tokens.Length);
        foreach (var token in tokens)
        {
            var valueText = token.EndsWith("db", StringComparison.OrdinalIgnoreCase)
                ? token[..^2].Trim()
                : token;
            if (valueText.Length == 0 ||
                !(double.TryParse(valueText, NumberStyles.Float, CultureInfo.InvariantCulture, out var db) ||
                  double.TryParse(valueText, NumberStyles.Float, CultureInfo.CurrentCulture, out db)) ||
                !double.IsFinite(db))
            {
                error = $"'{token}' is not a valid gain in dB. Use values such as 0, 3, 6.5, or 12.";
                return false;
            }

            if (db < MinTenthDb / 10.0 || db > MaxTenthDb / 10.0)
            {
                error = $"{db.ToString("0.0", CultureInfo.InvariantCulture)} dB is outside the allowed range of -100 to +100 dB.";
                return false;
            }

            var tenthDb = (int)Math.Round(db * 10.0, MidpointRounding.AwayFromZero);
            if (tenthDb < MinTenthDb || tenthDb > MaxTenthDb)
            {
                error = $"{db.ToString("0.0", CultureInfo.InvariantCulture)} dB is outside the allowed range of -100 to +100 dB.";
                return false;
            }

            values.Add(tenthDb);
        }

        if (values.Distinct().Count() > MaxSteps)
        {
            error = $"Enter at most {MaxSteps} unique gain steps.";
            return false;
        }

        var normalized = Normalize(values);
        if (normalized.Length == 0)
        {
            error = "Enter at least one gain step in dB, or leave the list empty to use the built-in steps.";
            return false;
        }

        steps = normalized;
        return true;
    }

    public static string FormatForEditing(IEnumerable<int>? steps)
    {
        var normalized = Normalize(steps);
        return string.Join(Environment.NewLine, normalized.Select(step => FormatDbNumber(step)));
    }

    public static string FormatDbNumber(int tenthDb) =>
        (tenthDb / 10.0).ToString("0.0", CultureInfo.InvariantCulture);

    public static string FormatDb(int tenthDb) =>
        string.Create(CultureInfo.InvariantCulture, $"{tenthDb / 10.0:0.0} dB");

    public static string FormatSummary(IReadOnlyCollection<int>? steps)
    {
        if (steps == null || steps.Count == 0) return "built-in tuner steps";
        var normalized = Normalize(steps);
        if (normalized.Length == 0) return "built-in tuner steps";
        if (normalized.Length == 1)
        {
            return $"1 custom step ({FormatDb(normalized[0])})";
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{normalized.Length} custom steps ({normalized[0] / 10.0:0.0} to {normalized[^1] / 10.0:0.0} dB)");
    }

    public static string FormatStepList(IEnumerable<int>? steps, int maxItems = 12)
    {
        var normalized = Normalize(steps);
        if (normalized.Length == 0) return "none";
        var shown = normalized.Take(maxItems).Select(FormatDb);
        var text = string.Join(", ", shown);
        return normalized.Length > maxItems ? $"{text}, ..." : text;
    }
}
