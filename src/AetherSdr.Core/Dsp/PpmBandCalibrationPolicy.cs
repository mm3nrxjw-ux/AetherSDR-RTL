using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Dsp;

public enum PpmBand
{
    Hf,
    Vhf,
    Uhf,
}

/// <summary>
/// Resolves HF, VHF, and UHF frequency bands and combines the global PPM correction
/// with the active band's additional offset.
/// </summary>
public static class PpmBandCalibrationPolicy
{
    public const int MinOffsetPpm = -100;
    public const int MaxOffsetPpm = 100;
    public const double VhfMinHz = 30_000_000.0;
    public const double UhfMinHz = 300_000_000.0;

    public static PpmBand ResolveBand(double frequencyHz)
    {
        if (!double.IsFinite(frequencyHz) || frequencyHz < VhfMinHz) return PpmBand.Hf;
        return frequencyHz < UhfMinHz ? PpmBand.Vhf : PpmBand.Uhf;
    }

    public static int NormalizeOffset(int offset) =>
        Math.Clamp(offset, MinOffsetPpm, MaxOffsetPpm);

    public static int OffsetFor(PpmBand band, int hfOffset, int vhfOffset, int uhfOffset) => band switch
    {
        PpmBand.Hf => NormalizeOffset(hfOffset),
        PpmBand.Vhf => NormalizeOffset(vhfOffset),
        PpmBand.Uhf => NormalizeOffset(uhfOffset),
        _ => 0,
    };

    public static int EffectivePpm(int basePpm, int bandOffset)
    {
        var normalizedBase = Math.Clamp(basePpm, PpmCalibrationPolicy.MinPpm, PpmCalibrationPolicy.MaxPpm);
        return Math.Clamp(normalizedBase + NormalizeOffset(bandOffset), PpmCalibrationPolicy.MinPpm, PpmCalibrationPolicy.MaxPpm);
    }

    public static int EffectivePpm(int basePpm, int hfOffset, int vhfOffset, int uhfOffset, double frequencyHz) =>
        EffectivePpm(basePpm, OffsetFor(ResolveBand(frequencyHz), hfOffset, vhfOffset, uhfOffset));

    public static int OffsetForTarget(int basePpm, int targetPpm)
    {
        var normalizedBase = Math.Clamp(basePpm, PpmCalibrationPolicy.MinPpm, PpmCalibrationPolicy.MaxPpm);
        var normalizedTarget = Math.Clamp(targetPpm, PpmCalibrationPolicy.MinPpm, PpmCalibrationPolicy.MaxPpm);
        return NormalizeOffset(normalizedTarget - normalizedBase);
    }

    public static string Label(PpmBand band) => band switch
    {
        PpmBand.Hf => "HF",
        PpmBand.Vhf => "VHF",
        PpmBand.Uhf => "UHF",
        _ => "HF",
    };

    public static string RangeLabel(PpmBand band) => band switch
    {
        PpmBand.Hf => "below 30 MHz",
        PpmBand.Vhf => "30-300 MHz",
        PpmBand.Uhf => "300 MHz and above",
        _ => "below 30 MHz",
    };

    public static string FormatPpm(int ppm) => ppm > 0 ? $"+{ppm} ppm" : $"{ppm} ppm";

    public static string FormatSummary(int hfOffset, int vhfOffset, int uhfOffset) =>
        $"HF {FormatPpm(NormalizeOffset(hfOffset))}, VHF {FormatPpm(NormalizeOffset(vhfOffset))}, UHF {FormatPpm(NormalizeOffset(uhfOffset))}";
}
