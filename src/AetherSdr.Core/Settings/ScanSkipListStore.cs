using System.Globalization;

namespace AetherSdr.Core.Settings;

public sealed record ScanSkipRange(double StartHz, double EndHz);

public static class ScanSkipListStore
{
    public static List<ScanSkipRange> Parse(string? text)
    {
        var ranges = new List<ScanSkipRange>();
        if (string.IsNullOrWhiteSpace(text)) return ranges;
        foreach (var token in Tokenize(text))
        {
            if (TryParseToken(token, out var range)) ranges.Add(range);
        }

        return Normalize(ranges);
    }

    public static bool TryParse(string? text, out List<ScanSkipRange> ranges, out string? error)
    {
        ranges = new List<ScanSkipRange>();
        error = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        foreach (var token in Tokenize(text))
        {
            if (!TryParseToken(token, out var range))
            {
                error = token;
                ranges.Clear();
                return false;
            }

            ranges.Add(range);
        }

        ranges = Normalize(ranges);
        return true;
    }

    public static string Serialize(IEnumerable<ScanSkipRange> ranges)
    {
        var normalized = Normalize(ranges);
        if (normalized.Count == 0) return string.Empty;
        return string.Join(';', normalized.Select(FormatCompact));
    }

    public static string FormatForEditing(IEnumerable<ScanSkipRange> ranges) =>
        string.Join(Environment.NewLine, Normalize(ranges).Select(FormatEntry));

    public static string FormatEntry(ScanSkipRange range)
    {
        var start = FormatMHz(range.StartHz);
        var end = FormatMHz(range.EndHz);
        return Math.Abs(range.EndHz - range.StartHz) < 0.5
            ? $"{start} MHz"
            : $"{start}-{end} MHz";
    }

    public static bool Contains(IReadOnlyList<ScanSkipRange> ranges, double frequencyHz)
    {
        foreach (var range in ranges)
        {
            if (frequencyHz >= range.StartHz - 0.5 && frequencyHz <= range.EndHz + 0.5) return true;
        }

        return false;
    }

    public static List<ScanSkipRange> Normalize(IEnumerable<ScanSkipRange> ranges)
    {
        var normalized = new List<ScanSkipRange>();
        var sorted = ranges
            .Where(range => double.IsFinite(range.StartHz) && double.IsFinite(range.EndHz) && range.StartHz > 0 && range.EndHz > 0)
            .Select(range => range.StartHz <= range.EndHz ? range : new ScanSkipRange(range.EndHz, range.StartHz))
            .OrderBy(range => range.StartHz)
            .ThenBy(range => range.EndHz);
        foreach (var range in sorted)
        {
            if (normalized.Count == 0)
            {
                normalized.Add(range);
                continue;
            }

            var last = normalized[^1];
            if (range.StartHz <= last.EndHz + 0.5)
            {
                normalized[^1] = new ScanSkipRange(last.StartHz, Math.Max(last.EndHz, range.EndHz));
            }
            else
            {
                normalized.Add(range);
            }
        }

        return normalized;
    }

    private static string FormatCompact(ScanSkipRange range)
    {
        var start = FormatMHz(range.StartHz);
        var end = FormatMHz(range.EndHz);
        return Math.Abs(range.EndHz - range.StartHz) < 0.5 ? start : $"{start}-{end}";
    }

    private static string FormatMHz(double hz) => FrequencyParser.FormatMHz(hz);

    private static IEnumerable<string> Tokenize(string text)
    {
        foreach (var token in text.Split(new[] { '\n', '\r', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = token.Trim();
            if (trimmed.Length > 0) yield return trimmed;
        }
    }

    private static bool TryParseToken(string token, out ScanSkipRange range)
    {
        range = new ScanSkipRange(0, 0);
        var compact = new string(token.Where(c => !char.IsWhiteSpace(c)).ToArray());
        if (compact.Length == 0) return false;

        string left;
        string right;
        var dots = compact.IndexOf("..", StringComparison.Ordinal);
        if (dots >= 0)
        {
            left = compact[..dots];
            right = compact[(dots + 2)..];
        }
        else
        {
            var dash = compact.IndexOf('-', 1);
            if (dash < 0)
            {
                if (!TryParseFrequencyHz(compact, out var single)) return false;
                range = new ScanSkipRange(single, single);
                return true;
            }

            left = compact[..dash];
            right = compact[(dash + 1)..];
        }

        if (left.Length == 0 || right.Length == 0) return false;
        if (left.Contains('-') || right.Contains('-') || left.Contains("..") || right.Contains("..")) return false;
        if (!TryParseFrequencyHz(left, out var start) || !TryParseFrequencyHz(right, out var end)) return false;
        if (start > end) (start, end) = (end, start);
        range = new ScanSkipRange(start, end);
        return true;
    }

    private static bool TryParseFrequencyHz(string text, out double hz) =>
        FrequencyParser.TryParseHz(text, out hz);
}
