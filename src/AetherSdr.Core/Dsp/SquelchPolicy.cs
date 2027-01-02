namespace AetherSdr.Core.Dsp;

public enum SquelchMode
{
    Off,
    Level,
    Ctcss,
    Dcs,
}

public static class SquelchPolicy
{
    public static SquelchMode NormalizeMode(SquelchMode mode) =>
        Enum.IsDefined(typeof(SquelchMode), mode) ? mode : SquelchMode.Level;

    public static bool TryParseMode(string? text, out SquelchMode mode)
    {
        mode = SquelchMode.Level;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim();
        if (string.Equals(value, "tone", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "ctcss", StringComparison.OrdinalIgnoreCase))
        {
            mode = SquelchMode.Ctcss;
            return true;
        }

        if (string.Equals(value, "dcs", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "digital", StringComparison.OrdinalIgnoreCase))
        {
            mode = SquelchMode.Dcs;
            return true;
        }

        if (Enum.TryParse<SquelchMode>(value, ignoreCase: true, out var parsed) &&
            Enum.IsDefined(typeof(SquelchMode), parsed))
        {
            mode = parsed;
            return true;
        }

        return false;
    }

    public static double NormalizeThreshold(double db) =>
        double.IsFinite(db) ? Math.Clamp(db, -100.0, 0.0) : -100.0;

    public static string Label(SquelchMode mode) => NormalizeMode(mode) switch
    {
        SquelchMode.Off => "Off",
        SquelchMode.Ctcss => "CTCSS tone",
        SquelchMode.Dcs => "DCS code",
        _ => "Level",
    };

    public static string FormatThreshold(double db)
    {
        var normalized = NormalizeThreshold(db);
        return normalized <= -99.5 ? "OFF" : $"{normalized:0} dBFS";
    }

    public static string FormatSummary(SquelchMode mode, double thresholdDb, double ctcssHz, string? dcsCode, DcsPolarity dcsPolarity = DcsPolarity.Normal)
    {
        mode = NormalizeMode(mode);
        return mode switch
        {
            SquelchMode.Off => "Squelch off",
            SquelchMode.Ctcss => $"CTCSS {ToneSquelchPolicy.FormatCtcss(ctcssHz)}",
            SquelchMode.Dcs => ToneSquelchPolicy.NormalizePolarity(dcsPolarity) == DcsPolarity.Inverted
                ? $"DCS {ToneSquelchPolicy.NormalizeDcs(dcsCode)} (inverted)"
                : $"DCS {ToneSquelchPolicy.NormalizeDcs(dcsCode)}",
            _ => NormalizeThreshold(thresholdDb) <= -99.5 ? "Level · open" : $"Level · {NormalizeThreshold(thresholdDb):0} dBFS",
        };
    }

    public static bool IsOpen(
        SquelchMode mode,
        double thresholdDb,
        double signalDbfs,
        double detectedCtcssHz,
        string? detectedDcsCode,
        double targetCtcssHz,
        string? targetDcsCode,
        bool detectedDcsInverted = false,
        DcsPolarity targetDcsPolarity = DcsPolarity.Normal)
    {
        var levelOpen = NormalizeThreshold(thresholdDb) <= -99.0 || signalDbfs >= NormalizeThreshold(thresholdDb);
        return NormalizeMode(mode) switch
        {
            SquelchMode.Off => true,
            SquelchMode.Level => levelOpen,
            SquelchMode.Ctcss => ToneSquelchPolicy.MatchesCtcss(detectedCtcssHz, targetCtcssHz),
            SquelchMode.Dcs => ToneSquelchPolicy.MatchesDcs(detectedDcsCode, targetDcsCode, detectedDcsInverted, targetDcsPolarity),
            _ => levelOpen,
        };
    }
}
