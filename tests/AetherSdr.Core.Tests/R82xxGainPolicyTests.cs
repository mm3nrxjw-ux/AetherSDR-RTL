using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Tests;

public class R82xxGainPolicyTests
{
    [Fact]
    public void GainTables_MatchMeasuredR820tValues()
    {
        Assert.Equal(0, R82xxGainPolicy.LnaGainTenthDb(0));
        Assert.Equal(9, R82xxGainPolicy.LnaGainTenthDb(1));
        Assert.Equal(166, R82xxGainPolicy.LnaGainTenthDb(7));
        Assert.Equal(335, R82xxGainPolicy.LnaGainTenthDb(15));

        Assert.Equal(0, R82xxGainPolicy.MixerGainTenthDb(0));
        Assert.Equal(5, R82xxGainPolicy.MixerGainTenthDb(1));
        Assert.Equal(44, R82xxGainPolicy.MixerGainTenthDb(4));
        Assert.Equal(153, R82xxGainPolicy.MixerGainTenthDb(15));

        Assert.Equal(-47, R82xxGainPolicy.VgaGainTenthDb(0));
        Assert.Equal(-21, R82xxGainPolicy.VgaGainTenthDb(1));
        Assert.Equal(265, R82xxGainPolicy.VgaGainTenthDb(11));
        Assert.Equal(408, R82xxGainPolicy.VgaGainTenthDb(15));

        Assert.Equal(488, R82xxGainPolicy.TotalRfGainTenthDb(15, 15));
        Assert.Equal(475, R82xxGainPolicy.TotalStageGainTenthDb(new R82xxGainDistribution(7, 4, 11)));
        Assert.Equal(210, R82xxGainPolicy.TotalStageGainTenthDb(new R82xxGainDistribution(7, 4, 16)));
    }

    [Fact]
    public void RfIndicesForGain_MatchesLibrtlsdrDistribution()
    {
        Assert.Equal((0, 0), R82xxGainPolicy.RfIndicesForGain(0));
        Assert.Equal((0, 0), R82xxGainPolicy.RfIndicesForGain(-10));
        Assert.Equal((9, 9), R82xxGainPolicy.RfIndicesForGain(338));
        Assert.Equal((4, 3), R82xxGainPolicy.RfIndicesForGain(120));
        Assert.Equal((7, 7), R82xxGainPolicy.RfIndicesForGain(240));
        Assert.Equal((15, 14), R82xxGainPolicy.RfIndicesForGain(496));
        Assert.Equal(496, R82xxGainPolicy.TotalRfGainTenthDb(
            R82xxGainPolicy.RfIndicesForGain(496).LnaIndex,
            R82xxGainPolicy.RfIndicesForGain(496).MixerIndex));
    }

    [Fact]
    public void FormatStageGain_ShowsDecibelsAndVgaAgc()
    {
        Assert.Equal("0.0 dB", R82xxGainPolicy.FormatStageGain("LNA", 0));
        Assert.Equal("16.6 dB", R82xxGainPolicy.FormatStageGain("lna", 7));
        Assert.Equal("15.3 dB", R82xxGainPolicy.FormatStageGain("Mixer", 15));
        Assert.Equal("-4.7 dB", R82xxGainPolicy.FormatStageGain("VGA", 0));
        Assert.Equal("40.8 dB", R82xxGainPolicy.FormatStageGain("VGA", 15));
        Assert.Equal("AGC", R82xxGainPolicy.FormatStageGain("VGA", 16));
        Assert.Equal("AGC", R82xxGainPolicy.FormatStageGain("VGA", 99));
    }

    [Fact]
    public void NormalizeAndWithStageIndex_ClampIndices()
    {
        var normalized = R82xxGainPolicy.Normalize(new R82xxGainDistribution(-5, 99, 99));
        Assert.Equal(new R82xxGainDistribution(0, 15, 16), normalized);

        var updated = R82xxGainPolicy.WithStageIndex(normalized, "LNA", 7);
        Assert.Equal(new R82xxGainDistribution(7, 15, 16), updated);
        updated = R82xxGainPolicy.WithStageIndex(updated, "Mixer", -2);
        Assert.Equal(new R82xxGainDistribution(7, 0, 16), updated);
        updated = R82xxGainPolicy.WithStageIndex(updated, "VGA", 11);
        Assert.Equal(new R82xxGainDistribution(7, 0, 11), updated);
        updated = R82xxGainPolicy.WithStageIndex(updated, "Unknown", 3);
        Assert.Equal(new R82xxGainDistribution(7, 0, 11), updated);

        Assert.Equal(7, R82xxGainPolicy.IndexForStage(updated, "LNA"));
        Assert.Equal(0, R82xxGainPolicy.IndexForStage(updated, "Mixer"));
        Assert.Equal(11, R82xxGainPolicy.IndexForStage(updated, "VGA"));
        Assert.Equal(15, R82xxGainPolicy.MaxIndexForStage("LNA"));
        Assert.Equal(16, R82xxGainPolicy.MaxIndexForStage("VGA"));
        Assert.True(R82xxGainPolicy.IsKnownStage(" mixer "));
        Assert.False(R82xxGainPolicy.IsKnownStage("IF"));
    }

    [Fact]
    public void RegisterMerging_PreservesUnrelatedBitsAndEncodesModes()
    {
        Assert.Equal(0x77, R82xxGainPolicy.MergeLnaRegister(0x60, 7));
        Assert.Equal(0x10, R82xxGainPolicy.MergeLnaRegister(0x00, 0));
        Assert.Equal(7, R82xxGainPolicy.DecodeLnaIndex(0xF7));

        Assert.Equal(0x63, R82xxGainPolicy.MergeMixerRegister(0x70, 3));
        Assert.Equal(0x60, R82xxGainPolicy.MergeMixerRegister(0x7F, 0));
        Assert.Equal(3, R82xxGainPolicy.DecodeMixerIndex(0x73));

        Assert.Equal(0xF0, R82xxGainPolicy.MergeVgaRegister(0xEB, 16));
        Assert.Equal(0xE5, R82xxGainPolicy.MergeVgaRegister(0xF0, 5));
        Assert.Equal(0xE0, R82xxGainPolicy.MergeVgaRegister(0xEF, 0));
        Assert.Equal(16, R82xxGainPolicy.DecodeVgaIndex(0xF0));
        Assert.Equal(5, R82xxGainPolicy.DecodeVgaIndex(0xE5));
    }

    [Fact]
    public void DistributionFormattingAndParsing_AreStable()
    {
        var distribution = new R82xxGainDistribution(3, 2, 16);
        Assert.Equal("3,2,16", R82xxGainPolicy.FormatDistribution(distribution));
        Assert.Equal(string.Empty, R82xxGainPolicy.FormatDistribution(null));
        Assert.Equal("15,0,16", R82xxGainPolicy.FormatDistribution(new R82xxGainDistribution(99, -1, 16)));

        Assert.True(R82xxGainPolicy.TryParseDistribution(" 3, 2, 16 ", out var parsed));
        Assert.Equal(distribution, parsed);
        Assert.True(R82xxGainPolicy.TryParseDistribution("7;4;11", out var semicolon));
        Assert.Equal(new R82xxGainDistribution(7, 4, 11), semicolon);

        Assert.False(R82xxGainPolicy.TryParseDistribution(null, out _));
        Assert.False(R82xxGainPolicy.TryParseDistribution("", out _));
        Assert.False(R82xxGainPolicy.TryParseDistribution("3,2", out _));
        Assert.False(R82xxGainPolicy.TryParseDistribution("3,2,16,1", out _));
        Assert.False(R82xxGainPolicy.TryParseDistribution("-1,2,3", out _));
        Assert.False(R82xxGainPolicy.TryParseDistribution("3,16,16", out _));
        Assert.False(R82xxGainPolicy.TryParseDistribution("3,2,17", out _));
        Assert.False(R82xxGainPolicy.TryParseDistribution("a,2,3", out _));

        Assert.Equal("auto", R82xxGainPolicy.FormatSummary(null));
        Assert.Equal("LNA 16.6 dB (7), Mixer 4.4 dB (4), VGA 26.5 dB (11)", R82xxGainPolicy.FormatSummary(new R82xxGainDistribution(7, 4, 11)));
        Assert.Equal("LNA 16.6 dB (7), Mixer 4.4 dB (4), VGA AGC", R82xxGainPolicy.FormatSummary(new R82xxGainDistribution(7, 4, 16)));
    }

    [Fact]
    public void TunerSupportAndAddress_MatchR820tAndR828d()
    {
        Assert.True(R82xxGainPolicy.IsSupportedTuner(5));
        Assert.True(R82xxGainPolicy.IsSupportedTuner(6));
        Assert.False(R82xxGainPolicy.IsSupportedTuner(1));
        Assert.Equal((byte)0x34, R82xxGainPolicy.I2cAddressForTuner(5));
        Assert.Equal((byte)0x74, R82xxGainPolicy.I2cAddressForTuner(6));
    }
}
