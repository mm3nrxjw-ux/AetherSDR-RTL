using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Tests;

public class GainStagePolicyTests
{
    [Fact]
    public void NormalizeName_TrimsAndCollapsesWhitespace()
    {
        Assert.Equal("LNA", GainStagePolicy.NormalizeName("  LNA  "));
        Assert.Equal("Frontend LNA", GainStagePolicy.NormalizeName("Frontend   LNA"));
        Assert.Equal(string.Empty, GainStagePolicy.NormalizeName(null));
        Assert.Equal(string.Empty, GainStagePolicy.NormalizeName("   "));
    }

    [Theory]
    [InlineData("LNA", "LNA")]
    [InlineData("lna", "LNA")]
    [InlineData("MIX", "Mixer")]
    [InlineData("mixer", "Mixer")]
    [InlineData("BB", "Baseband")]
    [InlineData("baseband", "Baseband")]
    [InlineData("VGA", "Baseband")]
    [InlineData("IF", "IF")]
    [InlineData("AMP", "Amplifier")]
    [InlineData("TIA", "TIA")]
    [InlineData("PAD", "PAD")]
    [InlineData("CustomStage", "CustomStage")]
    public void LabelFor_MapsCommonFrontendStageNames(string name, string expected)
    {
        Assert.Equal(expected, GainStagePolicy.LabelFor(name));
    }

    [Fact]
    public void TryCreate_ConvertsRangeAndQuantizesCurrentValue()
    {
        var ok = GainStagePolicy.TryCreate("LNA", 12.5, 0.0, 40.0, 8.0, out var stage);

        Assert.True(ok);
        Assert.Equal("LNA", stage.Name);
        Assert.Equal("LNA", stage.Label);
        Assert.Equal(0, stage.MinTenthDb);
        Assert.Equal(400, stage.MaxTenthDb);
        Assert.Equal(80, stage.StepTenthDb);
        Assert.Equal(160, stage.TenthDb);
    }

    [Fact]
    public void TryCreate_ClampsCurrentAndUsesDefaultStepWhenUnspecified()
    {
        Assert.True(GainStagePolicy.TryCreate("Mixer", 99.0, -10.0, 20.0, 0.0, out var high));
        Assert.Equal(200, high.TenthDb);
        Assert.Equal(-100, high.MinTenthDb);
        Assert.Equal(1, high.StepTenthDb);

        Assert.True(GainStagePolicy.TryCreate("VGA", -99.0, 0.0, 60.0, 0.5, out var low));
        Assert.Equal(0, low.TenthDb);
        Assert.Equal(5, low.StepTenthDb);
    }

    [Fact]
    public void TryCreate_RejectsInvalidRangesAndNames()
    {
        Assert.False(GainStagePolicy.TryCreate("", 0.0, 0.0, 10.0, 1.0, out _));
        Assert.False(GainStagePolicy.TryCreate("LNA", double.NaN, 0.0, 10.0, 1.0, out _));
        Assert.False(GainStagePolicy.TryCreate("LNA", 0.0, double.NaN, 10.0, 1.0, out _));
        Assert.False(GainStagePolicy.TryCreate("LNA", 0.0, 0.0, double.PositiveInfinity, 1.0, out _));
        Assert.False(GainStagePolicy.TryCreate("LNA", 0.0, 20.0, 10.0, 1.0, out _));
    }

    [Fact]
    public void QuantizeTenthDb_ClampsAndSnapsToStageStep()
    {
        Assert.Equal(160, GainStagePolicy.QuantizeTenthDb(125, 0, 400, 80));
        Assert.Equal(400, GainStagePolicy.QuantizeTenthDb(1000, 0, 400, 80));
        Assert.Equal(0, GainStagePolicy.QuantizeTenthDb(-50, 0, 400, 80));
        Assert.Equal(300, GainStagePolicy.QuantizeTenthDb(300, 0, 400, 0));
        Assert.Equal(300, GainStagePolicy.QuantizeTenthDb(300, 0, 400, 1));
    }

    [Fact]
    public void FormatDb_UsesInvariantOneDecimalFormat()
    {
        Assert.Equal("0.0 dB", GainStagePolicy.FormatDb(0));
        Assert.Equal("12.5 dB", GainStagePolicy.FormatDb(125));
        Assert.Equal("-0.5 dB", GainStagePolicy.FormatDb(-5));
        Assert.Equal("40.0 dB", GainStagePolicy.FormatDb(400));
    }
}
