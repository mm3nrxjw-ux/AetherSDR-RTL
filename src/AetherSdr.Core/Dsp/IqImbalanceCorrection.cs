using System.Globalization;

namespace AetherSdr.Core.Dsp;

/// <summary>
/// Precomputed I/Q imbalance correction. The I branch is the reference; the Q branch
/// is scaled and phase-corrected to remove the mirror image:
/// Q' = Q * QGain - I * Cross, I' = I.
/// </summary>
public readonly record struct IqImbalanceCorrection(bool Active, float QGain, float Cross)
{
    public static IqImbalanceCorrection None => default;

    public (float I, float Q) Apply(float i, float q) =>
        Active ? (i, q * QGain - i * Cross) : (i, q);
}

public static class IqImbalancePolicy
{
    public const double MinAmplitudeDb = -3.0;
    public const double MaxAmplitudeDb = 3.0;
    public const double MinPhaseDeg = -20.0;
    public const double MaxPhaseDeg = 20.0;
    public const double DefaultAmplitudeDb = 0.0;
    public const double DefaultPhaseDeg = 0.0;

    public static double NormalizeAmplitudeDb(double amplitudeDb) =>
        double.IsFinite(amplitudeDb) ? Math.Clamp(amplitudeDb, MinAmplitudeDb, MaxAmplitudeDb) : DefaultAmplitudeDb;

    public static double NormalizePhaseDeg(double phaseDeg) =>
        double.IsFinite(phaseDeg) ? Math.Clamp(phaseDeg, MinPhaseDeg, MaxPhaseDeg) : DefaultPhaseDeg;

    public static IqImbalanceCorrection Resolve(bool enabled, double amplitudeDb, double phaseDeg)
    {
        if (!enabled) return IqImbalanceCorrection.None;
        var db = NormalizeAmplitudeDb(amplitudeDb);
        var phase = NormalizePhaseDeg(phaseDeg);
        if (Math.Abs(db) < 1e-6 && Math.Abs(phase) < 1e-6) return IqImbalanceCorrection.None;

        var qScale = Math.Pow(10.0, db / 20.0);
        var radians = phase * Math.PI / 180.0;
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);
        var qGain = qScale / cos;
        var cross = sin / cos;
        return new IqImbalanceCorrection(true, (float)qGain, (float)cross);
    }

    public static string FormatAmplitudeDb(double amplitudeDb) =>
        NormalizeAmplitudeDb(amplitudeDb).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + " dB";

    public static string FormatPhaseDeg(double phaseDeg) =>
        NormalizePhaseDeg(phaseDeg).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + " deg";
}
