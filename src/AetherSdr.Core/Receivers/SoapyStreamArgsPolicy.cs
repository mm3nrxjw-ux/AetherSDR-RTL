namespace AetherSdr.Core.Receivers;

/// <summary>
/// Validation and formatting for SoapySDR setupStream keyword arguments.
/// Common keys include bufferLength, bufflen, WIRE, latency, remote:mtu, and remote:window.
/// </summary>
public static class SoapyStreamArgsPolicy
{
    public const string Example = "bufferLength=4096; WIRE=CS16";
    public const string CommonKeysHint = "Common keys: bufferLength, bufflen, WIRE, latency, remote:mtu, remote:window";

    private static readonly char[] PrimarySeparators = { ';', '\n', '\r' };

    public static Dictionary<string, string> Normalize(IReadOnlyDictionary<string, string>? args)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (args == null) return result;
        foreach (var pair in args)
        {
            var key = NormalizeKey(pair.Key);
            var value = NormalizeValue(pair.Value);
            if (!IsValidKey(key) || !IsValidValue(value)) continue;
            result[key] = value;
        }

        return result;
    }

    public static bool TryParseInput(string? text, out Dictionary<string, string> args, out string? error)
    {
        args = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        error = null;
        if (string.IsNullOrWhiteSpace(text)) return true;

        var entries = text.IndexOfAny(PrimarySeparators) >= 0
            ? text.Split(PrimarySeparators, StringSplitOptions.RemoveEmptyEntries)
            : text.Split(',', StringSplitOptions.RemoveEmptyEntries);
        foreach (var raw in entries)
        {
            var entry = raw.Trim();
            if (entry.Length == 0) continue;
            var separator = entry.IndexOf('=');
            if (separator <= 0)
            {
                error = $"Stream argument '{entry}' must use key=value.";
                return false;
            }

            var key = NormalizeKey(entry[..separator]);
            var value = NormalizeValue(entry[(separator + 1)..]);
            if (!IsValidKey(key))
            {
                error = $"Invalid stream argument key '{key}'. Keys cannot be empty or contain spaces, '=', ',', or ';'.";
                return false;
            }

            if (!IsValidValue(value))
            {
                error = $"Stream argument '{key}' needs a non-empty value without ';' or line breaks.";
                return false;
            }

            if (args.ContainsKey(key))
            {
                error = $"Duplicate stream argument key '{key}'.";
                return false;
            }

            args[key] = value;
        }

        return true;
    }

    public static string Format(IReadOnlyDictionary<string, string>? args)
    {
        var entries = ToArray(args);
        return entries.Length == 0 ? string.Empty : string.Join("; ", entries);
    }

    public static string[] ToArray(IReadOnlyDictionary<string, string>? args)
    {
        var normalized = Normalize(args);
        if (normalized.Count == 0) return Array.Empty<string>();
        return normalized
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => $"{pair.Key}={pair.Value}")
            .ToArray();
    }

    public static string FormatSummary(IReadOnlyList<string>? entries) =>
        entries == null || entries.Count == 0 ? "none" : string.Join("; ", entries);

    public static bool AreEqual(IReadOnlyDictionary<string, string>? left, IReadOnlyDictionary<string, string>? right)
    {
        var leftNormalized = Normalize(left);
        var rightNormalized = Normalize(right);
        if (leftNormalized.Count != rightNormalized.Count) return false;
        foreach (var pair in leftNormalized)
        {
            if (!rightNormalized.TryGetValue(pair.Key, out var value) ||
                !string.Equals(pair.Value, value, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    public static bool AreEqual(string[]? left, string[]? right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left == null || right == null) return false;
        if (left.Length != right.Length) return false;
        for (var i = 0; i < left.Length; i++)
        {
            if (!string.Equals(left[i], right[i], StringComparison.Ordinal)) return false;
        }

        return true;
    }

    public static bool IsValidKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return false;
        foreach (var ch in key)
        {
            if (char.IsWhiteSpace(ch) || ch is '=' or ';' or ',' or '\r' or '\n') return false;
        }

        return true;
    }

    public static bool IsValidValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        foreach (var ch in value)
        {
            if (ch is ';' or '\r' or '\n') return false;
        }

        return true;
    }

    private static string NormalizeKey(string? key) => (key ?? string.Empty).Trim();

    private static string NormalizeValue(string? value) => (value ?? string.Empty).Trim();
}
