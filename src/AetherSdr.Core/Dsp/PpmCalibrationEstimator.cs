using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Dsp;

public static class PpmCalibrationPolicy
{
    public const double MinCarrierHz = 500_000.0;
    public const double MaxCarrierHz = 1_766_000_000.0;
    public const int MinPpm = -100;
    public const int MaxPpm = 100;
    public const double MeasurementOffsetHz = 100_000.0;
    public const double SearchPpmSpan = 210.0;
    public const double MinSnrDb = 10.0;

    public static int ClampPpm(double ppm) =>
        double.IsFinite(ppm)
            ? Math.Clamp((int)Math.Round(ppm, MidpointRounding.AwayFromZero), MinPpm, MaxPpm)
            : 0;

    public static double SearchRadiusHz(double knownCarrierHz, double sampleRateHz)
    {
        var ppmRadius = Math.Max(Math.Abs(knownCarrierHz), 1.0) * SearchPpmSpan / 1_000_000.0;
        var radius = Math.Max(20_000.0, ppmRadius);
        var maxRadius = Math.Max(1_000.0, Math.Abs(sampleRateHz) * 0.45);
        return Math.Min(radius, maxRadius);
    }
}

public sealed record PpmCalibrationMeasurement(
    double KnownCarrierHz,
    double HardwareCenterHz,
    double MeasuredOffsetHz,
    double ExpectedOffsetHz,
    double FrequencyErrorHz,
    double EstimatedPpm,
    int SuggestedPpm,
    double PeakDbfs,
    double NoiseFloorDbfs,
    double SnrDb);

/// <summary>
/// Estimates crystal error from a known carrier in a full-span FFT spectrum. The receiver
/// hardware center is offset from the carrier so the carrier peak is separated from DC.
/// </summary>
public static class PpmCalibrationEstimator
{
    private const int DcExclusionBins = 3;

    public static bool TryEstimate(
        ReadOnlySpan<float> spectrum,
        double sampleRate,
        double knownCarrierHz,
        double hardwareCenterHz,
        double currentPpm,
        out PpmCalibrationMeasurement measurement)
    {
        measurement = null!;
        if (spectrum.Length < 16 || !double.IsFinite(sampleRate) || sampleRate <= 0) return false;
        if (!double.IsFinite(knownCarrierHz) || knownCarrierHz < PpmCalibrationPolicy.MinCarrierHz ||
            knownCarrierHz > PpmCalibrationPolicy.MaxCarrierHz)
        {
            return false;
        }

        if (!double.IsFinite(hardwareCenterHz) || hardwareCenterHz <= 0) return false;
        if (!double.IsFinite(currentPpm)) return false;

        var size = spectrum.Length;
        var half = size / 2;
        var binHz = sampleRate / size;
        var expectedOffsetHz = knownCarrierHz - hardwareCenterHz;
        var radius = PpmCalibrationPolicy.SearchRadiusHz(knownCarrierHz, sampleRate);
        var lowFrequency = Math.Max(-sampleRate * 0.5 + binHz, expectedOffsetHz - radius);
        var highFrequency = Math.Min(sampleRate * 0.5 - binHz, expectedOffsetHz + radius);

        var firstBin = Math.Max(0, (int)Math.Ceiling(half + lowFrequency / binHz));
        var lastBin = Math.Min(size - 1, (int)Math.Floor(half + highFrequency / binHz));
        if (lastBin < firstBin) return false;

        var peakBin = -1;
        var peakDb = float.NegativeInfinity;
        for (var i = firstBin; i <= lastBin; i++)
        {
            if (Math.Abs(i - half) < DcExclusionBins) continue;
            var value = spectrum[i];
            if (!float.IsFinite(value)) continue;
            if (value > peakDb)
            {
                peakDb = value;
                peakBin = i;
            }
        }

        if (peakBin < 0) return false;

        var noiseFloorDb = ScanThresholdPolicy.EstimateNoiseFloorDb(spectrum);
        var snrDb = peakDb - noiseFloorDb;
        if (snrDb < PpmCalibrationPolicy.MinSnrDb) return false;

        var deltaBins = 0.0;
        if (peakBin > 0 && peakBin < size - 1)
        {
            double left = spectrum[peakBin - 1];
            double center = spectrum[peakBin];
            double right = spectrum[peakBin + 1];
            var denominator = left - 2.0 * center + right;
            if (Math.Abs(denominator) > 1e-9)
            {
                deltaBins = Math.Clamp(0.5 * (left - right) / denominator, -0.5, 0.5);
            }
        }

        var measuredOffsetHz = (peakBin - half + deltaBins) * binHz;
        var frequencyErrorHz = measuredOffsetHz - expectedOffsetHz;
        var estimatedPpm = currentPpm - frequencyErrorHz / hardwareCenterHz * 1_000_000.0;
        var suggestedPpm = PpmCalibrationPolicy.ClampPpm(estimatedPpm);
        measurement = new PpmCalibrationMeasurement(
            knownCarrierHz,
            hardwareCenterHz,
            measuredOffsetHz,
            expectedOffsetHz,
            frequencyErrorHz,
            estimatedPpm,
            suggestedPpm,
            peakDb,
            noiseFloorDb,
            snrDb);
        return true;
    }
}
