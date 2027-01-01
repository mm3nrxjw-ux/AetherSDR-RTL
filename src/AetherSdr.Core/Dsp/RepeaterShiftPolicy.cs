using System.Globalization;

namespace AetherSdr.Core.Dsp;

public enum RepeaterShiftMode
{
    Simplex,
    Plus,
    Minus,
}

public static class RepeaterShiftPolicy
{
    public const double DefaultOffsetHz = 600_000.0;
    public const double MinOffsetHz = 10_000.0;
    public const double MaxOffsetHz = 10_000_000.0;

    public static RepeaterShiftMode NormalizeMode(RepeaterShiftMode mode) =>
        Enum.IsDefined(typeof(RepeaterShiftMode), mode) ? mode : RepeaterShiftMode.Simplex;

    public static bool TryParseMode(string? text, out RepeaterShiftMode mode)
    {
        mode = RepeaterShiftMode.Simplex;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim();
        if (value == "+") { mode = RepeaterShiftMode.Plus; return true; }
        if (value == "-") { mode = RepeaterShiftMode.Minus; return true; }
        if (Enum.TryParse<RepeaterShiftMode>(value, ignoreCase: true, out var parsed) &&
            Enum.IsDefined(typeof(RepeaterShiftMode), parsed))
        {
            mode = parsed;
            return true;
        }

        return false;
    }

    public static double NormalizeOffsetHz(double offsetHz)
    {
        if (!double.IsFinite(offsetHz)) return DefaultOffsetHz;
        return Math.Clamp(offsetHz, MinOffsetHz, MaxOffsetHz);
    }

    public static double ShiftedFrequency(double frequencyHz, RepeaterShiftMode mode, double offsetHz)
    {
        var offset = NormalizeOffsetHz(offsetHz);
        return NormalizeMode(mode) switch
        {
            RepeaterShiftMode.Plus => frequencyHz + offset,
            RepeaterShiftMode.Minus => frequencyHz - offset,
            _ => frequencyHz,
        };
    }

    public static string FormatOffset(double offsetHz)
    {
        var khz = NormalizeOffsetHz(offsetHz) / 1000.0;
        return string.Create(CultureInfo.InvariantCulture, $"{khz:0.###} kHz");
    }

    public static string FormatSummary(RepeaterShiftMode mode, double offsetHz, double frequencyHz)
    {
        mode = NormalizeMode(mode);
        if (mode == RepeaterShiftMode.Simplex) return "Simplex · TX = RX";
        var tx = ShiftedFrequency(frequencyHz, mode, offsetHz);
        var sign = mode == RepeaterShiftMode.Plus ? "+" : "−";
        return string.Create(CultureInfo.InvariantCulture,
            $"{(mode == RepeaterShiftMode.Plus ? "+" : "−")} {FormatOffset(offsetHz)} · TX {tx / 1e6:F6} MHz ({sign} shift)");
    }
}
