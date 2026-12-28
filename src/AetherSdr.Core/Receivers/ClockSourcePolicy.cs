namespace AetherSdr.Core.Receivers;

public static class ClockSourcePolicy
{
    public static string Resolve(IReadOnlyList<string> available, string? requested, string? current)
    {
        if (available.Count == 0) return current ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(requested))
        {
            var match = available.FirstOrDefault(source => source.Equals(requested, StringComparison.OrdinalIgnoreCase));
            if (match != null) return match;
        }

        if (!string.IsNullOrWhiteSpace(current))
        {
            var match = available.FirstOrDefault(source => source.Equals(current, StringComparison.OrdinalIgnoreCase));
            if (match != null) return match;
        }

        return available[0];
    }
}
