namespace AetherSdr.Core.Dsp;

public enum DcsPolarity
{
    Normal,
    Inverted,
}

public static class ToneSquelchPolicy
{
    public static readonly double[] CtcssTones =
    {
        67.0, 69.3, 71.9, 74.4, 77.0, 79.7, 82.5, 85.4, 88.5, 91.5,
        94.8, 97.4, 100.0, 103.5, 107.2, 110.9, 114.8, 118.8, 123.0, 127.3,
        131.8, 136.5, 141.3, 146.2, 151.4, 156.7, 159.8, 162.2, 165.5, 167.9,
        171.3, 173.8, 177.3, 179.9, 183.5, 186.2, 189.9, 192.8, 196.6, 199.5,
        203.5, 206.5, 210.7, 218.1, 225.7, 229.1, 233.6, 241.8, 250.3, 254.1,
    };

    public static readonly string[] DcsCodes =
    {
        "023", "025", "026", "031", "032", "036", "043", "047", "051", "053",
        "054", "065", "071", "072", "073", "074", "114", "115", "116", "122",
        "125", "131", "132", "134", "143", "145", "152", "155", "156", "162",
        "165", "172", "174", "205", "212", "223", "225", "226", "243", "244",
        "245", "246", "251", "252", "255", "261", "263", "265", "266", "271",
        "274", "306", "311", "315", "325", "331", "332", "343", "346", "351",
        "356", "364", "365", "371", "411", "412", "413", "423", "431", "432",
        "445", "446", "452", "454", "455", "462", "464", "465", "466", "503",
        "506", "516", "523", "526", "532", "546", "565", "606", "612", "624",
        "627", "631", "632", "654", "662", "664", "703", "712", "723", "731",
        "732", "734", "743", "754",
    };

    public static double NormalizeCtcss(double hz)
    {
        if (!double.IsFinite(hz) || hz <= 0) return 100.0;
        var best = CtcssTones[0];
        var bestDistance = double.MaxValue;
        foreach (var tone in CtcssTones)
        {
            var distance = Math.Abs(tone - hz);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = tone;
            }
        }

        return best;
    }

    public static string NormalizeDcs(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return "023";
        var trimmed = code.Trim();
        if (trimmed.Length == 2) trimmed = "0" + trimmed;
        if (trimmed.Length == 1) trimmed = "00" + trimmed;
        foreach (var known in DcsCodes)
        {
            if (string.Equals(known, trimmed, StringComparison.Ordinal)) return known;
        }

        return "023";
    }

    public static bool MatchesCtcss(double detectedHz, double targetHz)
    {
        if (!double.IsFinite(detectedHz) || !double.IsFinite(targetHz) || detectedHz <= 0 || targetHz <= 0) return false;
        var tolerance = Math.Max(2.0, targetHz * 0.015);
        return Math.Abs(detectedHz - targetHz) <= tolerance;
    }

    public static DcsPolarity NormalizePolarity(DcsPolarity polarity) =>
        Enum.IsDefined(typeof(DcsPolarity), polarity) ? polarity : DcsPolarity.Normal;

    public static bool TryParsePolarity(string? text, out DcsPolarity polarity)
    {
        polarity = DcsPolarity.Normal;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim();
        if (value.Equals("normal", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("n", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("0", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (value.Equals("inverted", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("invert", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("i", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("1", StringComparison.OrdinalIgnoreCase))
        {
            polarity = DcsPolarity.Inverted;
            return true;
        }

        return false;
    }

    public static string PolarityLabel(DcsPolarity polarity) =>
        NormalizePolarity(polarity) == DcsPolarity.Inverted ? "Inverted" : "Normal";

    public static bool MatchesDcs(string? detectedCode, string? targetCode)
    {
        if (string.IsNullOrWhiteSpace(detectedCode) || string.IsNullOrWhiteSpace(targetCode)) return false;
        return string.Equals(NormalizeDcs(detectedCode), NormalizeDcs(targetCode), StringComparison.Ordinal);
    }

    public static bool MatchesDcs(string? detectedCode, string? targetCode, bool detectedInverted, DcsPolarity targetPolarity)
    {
        if (!MatchesDcs(detectedCode, targetCode)) return false;
        return detectedInverted == (NormalizePolarity(targetPolarity) == DcsPolarity.Inverted);
    }

    public static bool ToneFilterMatches(
        SquelchMode mode,
        double detectedCtcssHz,
        string? detectedDcsCode,
        bool detectedDcsInverted,
        double targetCtcssHz,
        string? targetDcsCode,
        DcsPolarity targetDcsPolarity)
    {
        return SquelchPolicy.NormalizeMode(mode) switch
        {
            SquelchMode.Ctcss => MatchesCtcss(detectedCtcssHz, targetCtcssHz),
            SquelchMode.Dcs => MatchesDcs(detectedDcsCode, targetDcsCode, detectedDcsInverted, targetDcsPolarity),
            _ => true,
        };
    }

    public static string FormatDetectedTone(double detectedCtcssHz, string? detectedDcsCode, bool dcsInverted = false)
    {
        if (!string.IsNullOrWhiteSpace(detectedDcsCode))
        {
            return dcsInverted ? $"DCS {NormalizeDcs(detectedDcsCode)} (inverted)" : $"DCS {NormalizeDcs(detectedDcsCode)}";
        }

        return double.IsFinite(detectedCtcssHz) && detectedCtcssHz > 0
            ? $"CTCSS {FormatCtcss(detectedCtcssHz)}"
            : string.Empty;
    }

    public static string FormatCtcss(double hz) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{NormalizeCtcss(hz):0.0} Hz");

    public static string FormatDcs(string? code) => NormalizeDcs(code);

    public static string FormatSummary(SquelchMode mode, double ctcssHz, string? dcsCode) => SquelchPolicy.NormalizeMode(mode) switch
    {
        SquelchMode.Ctcss => $"CTCSS {FormatCtcss(ctcssHz)}",
        SquelchMode.Dcs => $"DCS {FormatDcs(dcsCode)}",
        _ => "Tone squelch off",
    };
}
