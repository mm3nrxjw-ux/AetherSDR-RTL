using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class PpmBandCalibrationTests
{
    [Fact]
    public void ResolveBand_UsesHfVhfAndUhfBoundaries()
    {
        Assert.Equal(PpmBand.Hf, PpmBandCalibrationPolicy.ResolveBand(500_000.0));
        Assert.Equal(PpmBand.Hf, PpmBandCalibrationPolicy.ResolveBand(29_999_999.0));
        Assert.Equal(PpmBand.Vhf, PpmBandCalibrationPolicy.ResolveBand(30_000_000.0));
        Assert.Equal(PpmBand.Vhf, PpmBandCalibrationPolicy.ResolveBand(299_999_999.0));
        Assert.Equal(PpmBand.Uhf, PpmBandCalibrationPolicy.ResolveBand(300_000_000.0));
        Assert.Equal(PpmBand.Uhf, PpmBandCalibrationPolicy.ResolveBand(1_766_000_000.0));
        Assert.Equal(PpmBand.Hf, PpmBandCalibrationPolicy.ResolveBand(-1.0));
        Assert.Equal(PpmBand.Hf, PpmBandCalibrationPolicy.ResolveBand(double.NaN));
        Assert.Equal(PpmBand.Hf, PpmBandCalibrationPolicy.ResolveBand(double.PositiveInfinity));
    }

    [Fact]
    public void NormalizeOffset_ClampsToRange()
    {
        Assert.Equal(-100, PpmBandCalibrationPolicy.NormalizeOffset(-1000));
        Assert.Equal(-100, PpmBandCalibrationPolicy.NormalizeOffset(-100));
        Assert.Equal(0, PpmBandCalibrationPolicy.NormalizeOffset(0));
        Assert.Equal(100, PpmBandCalibrationPolicy.NormalizeOffset(100));
        Assert.Equal(100, PpmBandCalibrationPolicy.NormalizeOffset(1000));
    }

    [Fact]
    public void OffsetFor_ReturnsNormalizedOffsetForBand()
    {
        Assert.Equal(5, PpmBandCalibrationPolicy.OffsetFor(PpmBand.Hf, 5, -8, 12));
        Assert.Equal(-8, PpmBandCalibrationPolicy.OffsetFor(PpmBand.Vhf, 5, -8, 12));
        Assert.Equal(12, PpmBandCalibrationPolicy.OffsetFor(PpmBand.Uhf, 5, -8, 12));
        Assert.Equal(100, PpmBandCalibrationPolicy.OffsetFor(PpmBand.Hf, 150, -8, 12));
        Assert.Equal(-100, PpmBandCalibrationPolicy.OffsetFor(PpmBand.Vhf, 5, -150, 12));
    }

    [Fact]
    public void EffectivePpm_CombinesBaseAndActiveBandOffsetAndClamps()
    {
        Assert.Equal(35, PpmBandCalibrationPolicy.EffectivePpm(30, 5, -8, 12, 7_100_000.0));
        Assert.Equal(22, PpmBandCalibrationPolicy.EffectivePpm(30, 5, -8, 12, 145_500_000.0));
        Assert.Equal(42, PpmBandCalibrationPolicy.EffectivePpm(30, 5, -8, 12, 433_920_000.0));
        Assert.Equal(100, PpmBandCalibrationPolicy.EffectivePpm(90, 5, -8, 30, 1_200_000_000.0));
        Assert.Equal(-100, PpmBandCalibrationPolicy.EffectivePpm(-90, -30, 5, 5, 7_100_000.0));
        Assert.Equal(100, PpmBandCalibrationPolicy.EffectivePpm(150, 0, 0, 0, 7_100_000.0));
        Assert.Equal(-100, PpmBandCalibrationPolicy.EffectivePpm(-150, 0, 0, 0, 7_100_000.0));
        Assert.Equal(35, PpmBandCalibrationPolicy.EffectivePpm(30, 5));
        Assert.Equal(100, PpmBandCalibrationPolicy.EffectivePpm(90, 30));
    }

    [Fact]
    public void OffsetForTarget_ReachesSuggestedCorrectionWhenRepresentable()
    {
        Assert.Equal(10, PpmBandCalibrationPolicy.OffsetForTarget(30, 40));
        Assert.Equal(-80, PpmBandCalibrationPolicy.OffsetForTarget(30, -50));
        Assert.Equal(0, PpmBandCalibrationPolicy.OffsetForTarget(30, 30));
        Assert.Equal(100, PpmBandCalibrationPolicy.OffsetForTarget(-80, 90));
        Assert.Equal(-100, PpmBandCalibrationPolicy.OffsetForTarget(80, -50));
        Assert.Equal(100, PpmBandCalibrationPolicy.OffsetForTarget(0, 500));
        Assert.Equal(-100, PpmBandCalibrationPolicy.OffsetForTarget(0, -500));
    }

    [Fact]
    public void LabelsFormattingAndSummary_AreStable()
    {
        Assert.Equal("HF", PpmBandCalibrationPolicy.Label(PpmBand.Hf));
        Assert.Equal("VHF", PpmBandCalibrationPolicy.Label(PpmBand.Vhf));
        Assert.Equal("UHF", PpmBandCalibrationPolicy.Label(PpmBand.Uhf));
        Assert.Equal("below 30 MHz", PpmBandCalibrationPolicy.RangeLabel(PpmBand.Hf));
        Assert.Equal("30-300 MHz", PpmBandCalibrationPolicy.RangeLabel(PpmBand.Vhf));
        Assert.Equal("300 MHz and above", PpmBandCalibrationPolicy.RangeLabel(PpmBand.Uhf));
        Assert.Equal("+12 ppm", PpmBandCalibrationPolicy.FormatPpm(12));
        Assert.Equal("-8 ppm", PpmBandCalibrationPolicy.FormatPpm(-8));
        Assert.Equal("0 ppm", PpmBandCalibrationPolicy.FormatPpm(0));
        Assert.Equal("HF +5 ppm, VHF -8 ppm, UHF +12 ppm", PpmBandCalibrationPolicy.FormatSummary(5, -8, 12));
        Assert.Equal("HF +100 ppm, VHF -100 ppm, UHF 0 ppm", PpmBandCalibrationPolicy.FormatSummary(200, -200, 0));
    }
}
