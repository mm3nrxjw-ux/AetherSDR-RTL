using System.Globalization;

namespace AetherSdr.Core.Receivers;

public enum UpconverterMode
{
    Sum = 0,
    Difference = 1,
}

/// <summary>
/// Virtual variable-frequency upconverter for RTL-SDR receivers. The user tunes a
/// virtual target frequency; the dongle is tuned to LO + target (sum) or LO - target
/// (difference, spectrum inverted) so HF frequencies below the tuner's 24 MHz minimum
/// can be received through the tuner path.
/// </summary>
public static class UpconverterPolicy
{
    public const double MinLoHz = 10_000_000.0;
    public const double MaxLoHz = 1_500_000_000.0;
    public const double DefaultLoHz = 125_000_000.0;
    public const double MinTargetFrequencyHz = 500_000.0;
    public const double TunerMinFrequencyHz = 24_000_000.0;
    public const double MaxTunerFrequencyHz = 1_766_000_000.0;
    public const double LoStepHz = 1_000.0;

    public static bool IsValidLoHz(double hz) =>
        double.IsFinite(hz) && hz >= MinLoHz && hz <= MaxLoHz;

    public static double NormalizeLoHz(double hz)
    {
        if (!double.IsFinite(hz)) return DefaultLoHz;
        var clamped = Math.Clamp(hz, MinLoHz, MaxLoHz);
        return Math.Round(clamped / LoStepHz, MidpointRounding.AwayFromZero) * LoStepHz;
    }

    public static UpconverterMode NormalizeMode(UpconverterMode mode) =>
        Enum.IsDefined(mode) ? mode : UpconverterMode.Sum;

    public static bool SupportsDifferenceMode(double loHz) =>
        NormalizeLoHz(loHz) >= TunerMinFrequencyHz + MinTargetFrequencyHz;

    public static UpconverterMode NormalizeModeForLo(double loHz, UpconverterMode mode)
    {
        var normalized = NormalizeMode(mode);
        return normalized == UpconverterMode.Difference && !SupportsDifferenceMode(loHz)
            ? UpconverterMode.Sum
            : normalized;
    }

    public static bool InvertsSpectrum(UpconverterMode mode) =>
        NormalizeMode(mode) == UpconverterMode.Difference;

    public static string Label(UpconverterMode mode) =>
        NormalizeMode(mode) == UpconverterMode.Difference
            ? "LO - RF (difference, inverted)"
            : "LO + RF (sum)";

    public static string FormatMode(UpconverterMode mode) =>
        NormalizeMode(mode) == UpconverterMode.Difference ? "LO - RF" : "LO + RF";

    public static bool TryParseLoMhz(string? text, out double loHz)
    {
        loHz = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var normalized = text.Trim();
        if (normalized.EndsWith("mhz", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[..^3].Trim();
        }

        if (!double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var mhz) ||
            !double.IsFinite(mhz))
        {
            return false;
        }

        var hz = mhz * 1_000_000.0;
        if (!IsValidLoHz(hz)) return false;
        loHz = NormalizeLoHz(hz);
        return true;
    }

    public static string FormatLoMhz(double hz) =>
        (NormalizeLoHz(hz) / 1_000_000.0).ToString("0.000", CultureInfo.InvariantCulture);

    public static double MinTargetFrequencyHzFor(double loHz, UpconverterMode mode = UpconverterMode.Sum)
    {
        var lo = NormalizeLoHz(loHz);
        return NormalizeMode(mode) == UpconverterMode.Difference
            ? Math.Max(MinTargetFrequencyHz, lo - MaxTunerFrequencyHz)
            : Math.Max(MinTargetFrequencyHz, TunerMinFrequencyHz - lo);
    }

    public static double MaxTargetFrequencyHzFor(double loHz, UpconverterMode mode = UpconverterMode.Sum)
    {
        var lo = NormalizeLoHz(loHz);
        var min = MinTargetFrequencyHzFor(lo, mode);
        return NormalizeMode(mode) == UpconverterMode.Difference
            ? Math.Max(min, lo - TunerMinFrequencyHz)
            : Math.Max(min, MaxTunerFrequencyHz - lo);
    }

    public static double ClampTargetFrequencyHz(double targetHz, double loHz, UpconverterMode mode = UpconverterMode.Sum) =>
        Math.Clamp(targetHz, MinTargetFrequencyHzFor(loHz, mode), MaxTargetFrequencyHzFor(loHz, mode));

    public static double ToHardwareFrequencyHz(double targetHz, double loHz, UpconverterMode mode = UpconverterMode.Sum)
    {
        var lo = NormalizeLoHz(loHz);
        return NormalizeMode(mode) == UpconverterMode.Difference
            ? lo - targetHz
            : targetHz + lo;
    }

    public static double FromHardwareFrequencyHz(double hardwareHz, double loHz, UpconverterMode mode = UpconverterMode.Sum)
    {
        var lo = NormalizeLoHz(loHz);
        return NormalizeMode(mode) == UpconverterMode.Difference
            ? lo - hardwareHz
            : hardwareHz - lo;
    }

    public static uint ClampHardwareFrequencyHz(double hardwareHz) =>
        (uint)Math.Round(Math.Clamp(hardwareHz, TunerMinFrequencyHz, MaxTunerFrequencyHz));

    public static string FormatRangeMHz(double loHz, UpconverterMode mode = UpconverterMode.Sum) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{MinTargetFrequencyHzFor(loHz, mode) / 1_000_000.0:0.000}-{MaxTargetFrequencyHzFor(loHz, mode) / 1_000_000.0:0.000} MHz");
}
