using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Tests;

public class PriorityPolicyTests
{
    [Fact]
    public void DefaultsAndLimits()
    {
        Assert.Equal(5000, PriorityPolicy.DefaultIntervalMs);
        Assert.Equal(1000, PriorityPolicy.MinIntervalMs);
        Assert.Equal(60_000, PriorityPolicy.MaxIntervalMs);
        Assert.Equal(121_500_000, PriorityPolicy.DefaultFrequencyHz);
        Assert.Equal(500_000, PriorityPolicy.MinFrequencyHz);
        Assert.Equal(1_766_000_000, PriorityPolicy.MaxFrequencyHz);
    }

    [Fact]
    public void Normalize_ClampsAndFallsBack()
    {
        Assert.Equal(1000, PriorityPolicy.NormalizeIntervalMs(10));
        Assert.Equal(5000, PriorityPolicy.NormalizeIntervalMs(5000));
        Assert.Equal(60_000, PriorityPolicy.NormalizeIntervalMs(999_999));
        Assert.Equal(500_000, PriorityPolicy.NormalizeFrequencyHz(10));
        Assert.Equal(121_500_000, PriorityPolicy.NormalizeFrequencyHz(121_500_000));
        Assert.Equal(1_766_000_000, PriorityPolicy.NormalizeFrequencyHz(9_000_000_000));
        Assert.Equal(PriorityPolicy.DefaultFrequencyHz, PriorityPolicy.NormalizeFrequencyHz(double.NaN));
    }
}
