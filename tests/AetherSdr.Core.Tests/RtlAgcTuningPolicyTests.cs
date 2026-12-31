using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class RtlAgcTuningPolicyTests
{
    [Fact]
    public void Normalize_ClampsToRegisterRanges()
    {
        Assert.Equal(0, RtlAgcTuningPolicy.NormalizeThreshold(-5));
        Assert.Equal(63, RtlAgcTuningPolicy.NormalizeThreshold(64));
        Assert.Equal(42, RtlAgcTuningPolicy.NormalizeThreshold(42));

        Assert.Equal(0, RtlAgcTuningPolicy.NormalizeAttack(-1));
        Assert.Equal(26, RtlAgcTuningPolicy.NormalizeAttack(27));
        Assert.Equal(20, RtlAgcTuningPolicy.NormalizeAttack(20));

        Assert.Equal(0, RtlAgcTuningPolicy.NormalizeDecay(-1));
        Assert.Equal(31, RtlAgcTuningPolicy.NormalizeDecay(32));
        Assert.Equal(12, RtlAgcTuningPolicy.NormalizeDecay(12));
    }

    [Fact]
    public void Defaults_MatchRtl2832uRegisterDefaults()
    {
        Assert.Equal(16, RtlAgcTuningPolicy.DefaultThreshold);
        Assert.Equal(20, RtlAgcTuningPolicy.DefaultAttack);
        Assert.Equal(12, RtlAgcTuningPolicy.DefaultDecay);
        Assert.Equal(0xC8, RtlAgcTuningPolicy.EncodeAgcControl(20, enabled: true));
        Assert.Equal(0x80, RtlAgcTuningPolicy.EncodeAgcControlHighBit(20));
        Assert.Equal(0x18, RtlAgcTuningPolicy.EncodeLoopGain1(12));
        Assert.Equal(0x10, RtlAgcTuningPolicy.EncodeVtop1(16));
    }

    [Theory]
    [InlineData(0, 0xC0)]
    [InlineData(10, 0xD4)]
    [InlineData(15, 0xDE)]
    [InlineData(16, 0xC0)]
    [InlineData(20, 0xC8)]
    [InlineData(26, 0xD4)]
    public void EncodeAgcControl_EncodesEnableBitsAndLowAttackNibble(int attack, byte expected)
    {
        Assert.Equal(expected, RtlAgcTuningPolicy.EncodeAgcControl(attack, enabled: true));
    }

    [Fact]
    public void EncodeAgcControl_Disabled_ReturnsZero()
    {
        Assert.Equal(0, RtlAgcTuningPolicy.EncodeAgcControl(20, enabled: false));
        Assert.Equal(0, RtlAgcTuningPolicy.EncodeAgcControl(26, enabled: false));
    }

    [Theory]
    [InlineData(0, 0x00)]
    [InlineData(15, 0x00)]
    [InlineData(16, 0x80)]
    [InlineData(20, 0x80)]
    [InlineData(26, 0x80)]
    public void EncodeAgcControlHighBit_UsesAttackBitFour(int attack, byte expected)
    {
        Assert.Equal(expected, RtlAgcTuningPolicy.EncodeAgcControlHighBit(attack));
    }

    [Fact]
    public void MergeHelpers_PreserveUnrelatedRegisterBits()
    {
        Assert.Equal(0x3A, RtlAgcTuningPolicy.MergeHighBit(0x3A, 15));
        Assert.Equal(0xBA, RtlAgcTuningPolicy.MergeHighBit(0x3A, 20));
        Assert.Equal(0x45, RtlAgcTuningPolicy.MergeHighBit(0xC5, 10));

        Assert.Equal(0x18, RtlAgcTuningPolicy.MergeLoopGain1(0x00, 12));
        Assert.Equal(0xD9, RtlAgcTuningPolicy.MergeLoopGain1(0xFF, 12));
        Assert.Equal(0xC1, RtlAgcTuningPolicy.MergeLoopGain1(0xC1, 0));

        Assert.Equal(0x10, RtlAgcTuningPolicy.MergeVtop1(0x00, 16));
        Assert.Equal(0xD0, RtlAgcTuningPolicy.MergeVtop1(0xFF, 16));
        Assert.Equal(0x80, RtlAgcTuningPolicy.MergeVtop1(0x80, 0));
    }
}
