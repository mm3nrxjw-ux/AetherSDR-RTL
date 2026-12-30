namespace AetherSdr.Core.Dsp;

public static class FmIfBandwidthPolicy
{
    public static readonly double[] WfmPresetsHz =
    {
        80_000, 100_000, 120_000, 150_000, 180_000, 200_000, 230_000, 250_000,
    };

    public static readonly double[] NfmPresetsHz =
    {
        5_000, 6_250, 8_000, 10_000, 12_500, 15_000, 20_000, 25_000,
    };

    public static IReadOnlyList<double> PresetsFor(DemodMode mode) => mode switch
    {
        DemodMode.WFM => WfmPresetsHz,
        DemodMode.NFM => NfmPresetsHz,
        _ => Array.Empty<double>(),
    };

    public static bool Supports(DemodMode mode) => mode is DemodMode.WFM or DemodMode.NFM;

    public static bool TryMatchPreset(DemodMode mode, double bandwidthHz, out double presetHz)
    {
        presetHz = 0;
        if (!double.IsFinite(bandwidthHz)) return false;
        foreach (var preset in PresetsFor(mode))
        {
            if (Math.Abs(preset - bandwidthHz) < 1.0)
            {
                presetHz = preset;
                return true;
            }
        }

        return false;
    }

    public static double NearestPreset(DemodMode mode, double bandwidthHz)
    {
        var presets = PresetsFor(mode);
        if (presets.Count == 0) return bandwidthHz;
        var best = presets[0];
        var bestDistance = double.MaxValue;
        foreach (var preset in presets)
        {
            var distance = Math.Abs(preset - bandwidthHz);
            if (distance < bestDistance)
            {
                best = preset;
                bestDistance = distance;
            }
        }

        return best;
    }

    public static string FormatPreset(double bandwidthHz) =>
        bandwidthHz >= 1000.0
            ? (bandwidthHz / 1000.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " kHz"
            : bandwidthHz.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " Hz";
}
