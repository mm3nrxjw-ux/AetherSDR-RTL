using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Tests;

public class ScanThresholdPolicyTests
{
    [Fact]
    public void Estimate_FlatNoise_AddsChannelBandwidthGainAndMargin()
    {
        var spectrum = Enumerable.Repeat(-80f, 4096).ToArray();

        var estimate = ScanThresholdPolicy.Estimate(spectrum, 10_000, 2_048_000, 4096);

        var expectedNoise = -79.5 + 10.0 * Math.Log10(20.0);
        Assert.InRange(estimate.NoiseFloorDb, expectedNoise - 0.1, expectedNoise + 0.1);
        Assert.InRange(estimate.ThresholdDb, expectedNoise + ScanThresholdPolicy.NoiseMarginDb - 0.1, expectedNoise + ScanThresholdPolicy.NoiseMarginDb + 0.1);
    }

    [Fact]
    public void Estimate_StrongSignals_DoNotRaiseNoiseFloorPercentile()
    {
        var spectrum = new float[4096];
        for (var i = 0; i < spectrum.Length; i++) spectrum[i] = i < 100 ? -30f : -85f;

        var noise = ScanThresholdPolicy.EstimateNoiseFloorDb(spectrum);

        Assert.Equal(-84.5, noise, 3);
    }

    [Fact]
    public void Estimate_WiderBandwidth_RaisesNoiseFloorByBinCount()
    {
        var spectrum = Enumerable.Repeat(-90f, 4096).ToArray();

        var narrow = ScanThresholdPolicy.Estimate(spectrum, 10_000, 2_048_000, 4096);
        var wide = ScanThresholdPolicy.Estimate(spectrum, 200_000, 2_048_000, 4096);

        var expectedDelta = 10.0 * Math.Log10(20.0);
        Assert.InRange(wide.NoiseFloorDb - narrow.NoiseFloorDb, expectedDelta - 0.1, expectedDelta + 0.1);
    }

    [Fact]
    public void Estimate_ClampsExtremeThresholds()
    {
        var loud = ScanThresholdPolicy.Estimate(Enumerable.Repeat(0f, 4096).ToArray(), 200_000, 2_048_000, 4096);
        var quiet = ScanThresholdPolicy.Estimate(Enumerable.Repeat(-120f, 4096).ToArray(), 10_000, 2_048_000, 4096);

        Assert.Equal(ScanThresholdPolicy.MaxThresholdDbfs, loud.ThresholdDb);
        Assert.Equal(ScanThresholdPolicy.MinThresholdDbfs, quiet.ThresholdDb);
    }

    [Fact]
    public void Estimate_CustomMarginAndInvalidInputs_AreHandled()
    {
        var spectrum = Enumerable.Repeat(-80f, 4096).ToArray();
        var estimate = ScanThresholdPolicy.Estimate(spectrum, 10_000, 2_048_000, 4096, marginDb: 12);
        Assert.InRange(estimate.ThresholdDb - estimate.NoiseFloorDb, 11.9, 12.1);

        Assert.Equal(-100.0, ScanThresholdPolicy.EstimateNoiseFloorDb(ReadOnlySpan<float>.Empty));
        Assert.Equal(-100.0, ScanThresholdPolicy.EstimateNoiseFloorDb(new[] { float.NaN, float.PositiveInfinity }));
        var empty = ScanThresholdPolicy.Estimate(ReadOnlySpan<float>.Empty, 10_000, 2_048_000, 4096);
        var emptyExpected = -100.0 + 10.0 * Math.Log10(20.0) + ScanThresholdPolicy.NoiseMarginDb;
        Assert.InRange(empty.ThresholdDb, emptyExpected - 0.2, emptyExpected + 0.2);
    }
}
