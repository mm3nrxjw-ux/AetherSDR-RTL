namespace AetherSdr.Core.Engine;

public readonly record struct ScanThresholdEstimate(double NoiseFloorDb, double ThresholdDb);

public static class ScanThresholdPolicy
{
    public const double DefaultThresholdDbfs = -55.0;
    public const double MinThresholdDbfs = -95.0;
    public const double MaxThresholdDbfs = -10.0;
    public const double NoiseMarginDb = 3.0;
    public const double NoisePercentile = 0.25;
    public const double MinSpectrumDb = -120.0;
    public const double MaxSpectrumDb = 0.0;
    private const int HistogramBins = 120;

    public static ScanThresholdEstimate Estimate(
        ReadOnlySpan<float> spectrum,
        double bandwidthHz,
        double sampleRateHz,
        int fftSize,
        double marginDb = NoiseMarginDb)
    {
        var perBinNoise = EstimateNoiseFloorDb(spectrum);
        var binWidth = sampleRateHz > 0 && fftSize > 0 ? sampleRateHz / fftSize : 500.0;
        var channelBins = double.IsFinite(bandwidthHz) && bandwidthHz > 0 && binWidth > 0
            ? Math.Max(1.0, bandwidthHz / binWidth)
            : 1.0;
        var noiseFloor = perBinNoise + 10.0 * Math.Log10(channelBins);
        var margin = double.IsFinite(marginDb) ? Math.Max(0.0, marginDb) : NoiseMarginDb;
        var threshold = Math.Clamp(noiseFloor + margin, MinThresholdDbfs, MaxThresholdDbfs);
        return new ScanThresholdEstimate(noiseFloor, threshold);
    }

    public static double EstimateNoiseFloorDb(ReadOnlySpan<float> spectrum)
    {
        if (spectrum.Length == 0) return -100.0;
        Span<int> histogram = stackalloc int[HistogramBins];
        var total = 0;
        for (var i = 0; i < spectrum.Length; i++)
        {
            var value = spectrum[i];
            if (!float.IsFinite(value)) continue;
            var clamped = Math.Clamp(value, MinSpectrumDb, MaxSpectrumDb);
            var bin = (int)(clamped - MinSpectrumDb);
            if (bin >= HistogramBins) bin = HistogramBins - 1;
            if (bin < 0) bin = 0;
            histogram[bin]++;
            total++;
        }

        if (total == 0) return -100.0;
        var target = (int)Math.Floor(total * NoisePercentile);
        var accumulated = 0;
        for (var bin = 0; bin < HistogramBins; bin++)
        {
            accumulated += histogram[bin];
            if (accumulated > target) return MinSpectrumDb + bin + 0.5;
        }

        return MaxSpectrumDb;
    }
}
