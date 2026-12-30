namespace AetherSdr.Core.Dsp;

public static class FmStereoPolicy
{
    public const double DefaultPilotLockThresholdPercent = 1.5;
    public const double MinPilotLockThresholdPercent = 0.5;
    public const double MaxPilotLockThresholdPercent = 8.0;
    public const double DefaultStereoBlendPercent = 100.0;
    public const double MinStereoBlendPercent = 0.0;
    public const double MaxStereoBlendPercent = 100.0;

    public static double NormalizePilotLockThresholdPercent(double percent) =>
        double.IsFinite(percent)
            ? Math.Clamp(percent, MinPilotLockThresholdPercent, MaxPilotLockThresholdPercent)
            : DefaultPilotLockThresholdPercent;

    public static double NormalizeStereoBlendPercent(double percent) =>
        double.IsFinite(percent)
            ? Math.Clamp(percent, MinStereoBlendPercent, MaxStereoBlendPercent)
            : DefaultStereoBlendPercent;

    public static double ToPilotLockThreshold(double percent) =>
        NormalizePilotLockThresholdPercent(percent) / 100.0;

    public static double ToMaxStereoBlend(double percent) =>
        NormalizeStereoBlendPercent(percent) / 100.0;
}
