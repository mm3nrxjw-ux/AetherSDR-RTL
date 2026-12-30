using System.Globalization;

namespace AetherSdr.Core.Settings;

public static class FrequencyParser
{
    public static bool TryParseHz(string? text, out double hz)
    {
        hz = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim().ToLowerInvariant();
        var multiplier = 1e6;
        if (value.EndsWith("mhz", StringComparison.Ordinal))
        {
            value = value[..^3];
            multiplier = 1e6;
        }
        else if (value.EndsWith("khz", StringComparison.Ordinal))
        {
            value = value[..^3];
            multiplier = 1e3;
        }
        else if (value.EndsWith("hz", StringComparison.Ordinal))
        {
            value = value[..^2];
            multiplier = 1.0;
        }
        else if (value.EndsWith("m", StringComparison.Ordinal))
        {
            value = value[..^1];
            multiplier = 1e6;
        }
        else if (value.EndsWith("k", StringComparison.Ordinal))
        {
            value = value[..^1];
            multiplier = 1e3;
        }
        else if (value.EndsWith("h", StringComparison.Ordinal))
        {
            value = value[..^1];
            multiplier = 1.0;
        }

        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ||
            !double.IsFinite(parsed) || parsed <= 0)
        {
            return false;
        }

        hz = parsed * multiplier;
        return double.IsFinite(hz) && hz > 0;
    }

    public static string FormatMHz(double hz) =>
        (hz / 1e6).ToString("0.######", CultureInfo.InvariantCulture);
}
