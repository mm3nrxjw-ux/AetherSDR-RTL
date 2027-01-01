namespace AetherSdr.Core.Receivers;

public static class AntennaPolicy
{
    public static string Resolve(IReadOnlyList<string> available, string? requested, string? current)
    {
        if (available.Count == 0) return current ?? string.Empty;

        var requestedMatch = Match(available, requested);
        if (requestedMatch.Length > 0) return requestedMatch;

        var currentMatch = Match(available, current);
        if (currentMatch.Length > 0) return currentMatch;

        return available[0];
    }

    public static string Match(IReadOnlyList<string> available, string? name)
    {
        if (available.Count == 0 || string.IsNullOrWhiteSpace(name)) return string.Empty;
        var trimmed = name.Trim();
        return available.FirstOrDefault(antenna => antenna.Equals(trimmed, StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
    }

    public static string FormatSummary(bool supported, string? current, IReadOnlyList<string> available)
    {
        if (!supported) return "unsupported";
        var selected = string.IsNullOrWhiteSpace(current) ? "default" : current;
        return available.Count == 0 ? selected : $"{selected} ({available.Count} available: {string.Join(", ", available)})";
    }
}
