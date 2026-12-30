namespace AetherSdr.Core.Engine;

public static class PriorityPolicy
{
    public const int MinIntervalMs = 1000;
    public const int MaxIntervalMs = 60_000;
    public const int DefaultIntervalMs = 5000;
    public const double MinFrequencyHz = 500_000;
    public const double MaxFrequencyHz = 1_766_000_000;
    public const double DefaultFrequencyHz = 121_500_000;

    public static int NormalizeIntervalMs(int intervalMs) =>
        Math.Clamp(intervalMs, MinIntervalMs, MaxIntervalMs);

    public static double NormalizeFrequencyHz(double frequencyHz) =>
        double.IsFinite(frequencyHz) ? Math.Clamp(frequencyHz, MinFrequencyHz, MaxFrequencyHz) : DefaultFrequencyHz;
}
