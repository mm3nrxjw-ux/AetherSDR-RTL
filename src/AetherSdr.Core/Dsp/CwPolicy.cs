namespace AetherSdr.Core.Dsp;

public static class CwPolicy
{
    public const double DefaultPitchHz = 700.0;
    public const double MinPitchHz = 300.0;
    public const double MaxPitchHz = 1200.0;
    public const double DefaultBandwidthHz = 300.0;
    public const double MinBandwidthHz = 50.0;
    public const double MaxBandwidthHz = 2000.0;
    public const double DefaultWpm = 20.0;
    public const double MinWpm = 5.0;
    public const double MaxWpm = 60.0;
    public const double DefaultThresholdPercent = 35.0;
    public const double MinThresholdPercent = 5.0;
    public const double MaxThresholdPercent = 95.0;

    public static double NormalizePitchHz(double pitchHz) =>
        double.IsFinite(pitchHz) ? Math.Clamp(pitchHz, MinPitchHz, MaxPitchHz) : DefaultPitchHz;

    public static double NormalizeBandwidthHz(double bandwidthHz) =>
        double.IsFinite(bandwidthHz) ? Math.Clamp(bandwidthHz, MinBandwidthHz, MaxBandwidthHz) : DefaultBandwidthHz;

    public static double NormalizeWpm(double wpm) =>
        double.IsFinite(wpm) ? Math.Clamp(wpm, MinWpm, MaxWpm) : DefaultWpm;

    public static double NormalizeThresholdPercent(double percent) =>
        double.IsFinite(percent) ? Math.Clamp(percent, MinThresholdPercent, MaxThresholdPercent) : DefaultThresholdPercent;
}
