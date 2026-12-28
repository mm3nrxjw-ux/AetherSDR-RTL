using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Tests;

public class SampleRatePolicyTests
{
    [Theory]
    [InlineData(900_000u, true)]
    [InlineData(1_800_000u, true)]
    [InlineData(3_200_000u, true)]
    [InlineData(899_999u, false)]
    [InlineData(3_200_001u, false)]
    [InlineData(0u, false)]
    public void IsValidCustomRate_EnforcesRange(uint rate, bool expected)
    {
        Assert.Equal(expected, SampleRatePolicy.IsValidCustomRate(rate));
    }

    [Theory]
    [InlineData(1_800_000u, 2_048_000u)]
    [InlineData(2_000_000u, 2_048_000u)]
    [InlineData(2_800_000u, 2_560_000u)]
    [InlineData(1_280_000u, 1_024_000u)]
    [InlineData(500_000u, 1_024_000u)]
    [InlineData(4_000_000u, 2_560_000u)]
    public void NearestPreset_ChoosesClosestPreset(uint requested, uint expected)
    {
        Assert.Equal(expected, SampleRatePolicy.NearestPreset(requested));
    }

    [Fact]
    public void Presets_AreSortedAndValid()
    {
        Assert.Equal(SampleRatePolicy.Presets.OrderBy(rate => rate), SampleRatePolicy.Presets);
        Assert.All(SampleRatePolicy.Presets, rate => Assert.True(SampleRatePolicy.IsValidCustomRate(rate)));
    }
}
