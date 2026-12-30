namespace AetherSdr.Core.Dsp;

public static class SsbPassbandPolicy
{
    public const double MinLowCutHz = 50.0;
    public const double MaxLowCutHz = 1000.0;
    public const double DefaultLowCutHz = 300.0;
    public const double MinHighCutHz = 500.0;
    public const double MaxHighCutHz = 6000.0;
    public const double DefaultHighCutHz = 2700.0;
    public const double MinWidthHz = 200.0;

    public static double NormalizeLowCutHz(double lowCutHz, double highCutHz)
    {
        var high = double.IsFinite(highCutHz)
            ? Math.Clamp(highCutHz, MinHighCutHz, MaxHighCutHz)
            : DefaultHighCutHz;
        var low = double.IsFinite(lowCutHz) ? lowCutHz : DefaultLowCutHz;
        var maxLow = Math.Min(MaxLowCutHz, high - MinWidthHz);
        return Math.Clamp(low, MinLowCutHz, Math.Max(MinLowCutHz, maxLow));
    }

    public static double NormalizeHighCutHz(double lowCutHz, double highCutHz)
    {
        var low = double.IsFinite(lowCutHz)
            ? Math.Clamp(lowCutHz, MinLowCutHz, MaxLowCutHz)
            : DefaultLowCutHz;
        var high = double.IsFinite(highCutHz) ? highCutHz : DefaultHighCutHz;
        var minHigh = Math.Max(MinHighCutHz, low + MinWidthHz);
        return Math.Clamp(high, Math.Min(MaxHighCutHz, minHigh), MaxHighCutHz);
    }

    public static (double LowCutHz, double HighCutHz) Normalize(double lowCutHz, double highCutHz)
    {
        var high = NormalizeHighCutHz(DefaultLowCutHz, highCutHz);
        var low = NormalizeLowCutHz(lowCutHz, high);
        high = NormalizeHighCutHz(low, high);
        return (low, high);
    }

    public static double WidthHz(double lowCutHz, double highCutHz)
    {
        var (low, high) = Normalize(lowCutHz, highCutHz);
        return high - low;
    }

    public static double CenterHz(double lowCutHz, double highCutHz)
    {
        var (low, high) = Normalize(lowCutHz, highCutHz);
        return (low + high) * 0.5;
    }
}
