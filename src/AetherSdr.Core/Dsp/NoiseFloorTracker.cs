using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Dsp;

public static class NoiseFloorDisplayPolicy
{
    public const double DefaultMarginDb = 15.0;
    public const double MinReferenceDb = -100.0;
    public const double MaxReferenceDb = -10.0;
    public const double DefaultSmoothing = 0.2;

    public static double ReferenceFloorDb(double noiseFloorDb, double marginDb = DefaultMarginDb)
    {
        var noise = double.IsFinite(noiseFloorDb) ? noiseFloorDb : -100.0;
        var margin = double.IsFinite(marginDb) ? Math.Max(0.0, marginDb) : DefaultMarginDb;
        var reference = Math.Clamp(noise - margin, MinReferenceDb, MaxReferenceDb);
        return Math.Round(reference, MidpointRounding.AwayFromZero);
    }
}

/// <summary>
/// Tracks the spectrum noise floor with exponential smoothing and derives a display reference floor.
/// </summary>
public sealed class NoiseFloorTracker
{
    private readonly double _smoothing;
    private double _noiseFloorDb = -100.0;
    private double _referenceFloorDb = NoiseFloorDisplayPolicy.MinReferenceDb;

    public NoiseFloorTracker(double smoothing = NoiseFloorDisplayPolicy.DefaultSmoothing)
    {
        _smoothing = double.IsFinite(smoothing) ? Math.Clamp(smoothing, 0.01, 1.0) : NoiseFloorDisplayPolicy.DefaultSmoothing;
    }

    public bool HasEstimate { get; private set; }

    public double NoiseFloorDb => _noiseFloorDb;

    public double ReferenceFloorDb => _referenceFloorDb;

    public void Reset()
    {
        HasEstimate = false;
        _noiseFloorDb = -100.0;
        _referenceFloorDb = NoiseFloorDisplayPolicy.MinReferenceDb;
    }

    public bool Update(ReadOnlySpan<float> spectrum, double marginDb = NoiseFloorDisplayPolicy.DefaultMarginDb)
    {
        if (spectrum.Length == 0) return false;
        var estimate = ScanThresholdPolicy.EstimateNoiseFloorDb(spectrum);
        if (!HasEstimate)
        {
            _noiseFloorDb = estimate;
            _referenceFloorDb = NoiseFloorDisplayPolicy.ReferenceFloorDb(_noiseFloorDb, marginDb);
            HasEstimate = true;
            return true;
        }

        _noiseFloorDb += (estimate - _noiseFloorDb) * _smoothing;
        var reference = NoiseFloorDisplayPolicy.ReferenceFloorDb(_noiseFloorDb, marginDb);
        if (Math.Abs(reference - _referenceFloorDb) < 0.5) return false;
        _referenceFloorDb = reference;
        return true;
    }
}
