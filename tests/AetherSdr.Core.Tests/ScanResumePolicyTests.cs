using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Tests;

public class ScanResumePolicyTests
{
    [Fact]
    public void DefaultsAndLimits()
    {
        Assert.Equal(1500, ScanResumePolicy.DefaultResumeDelayMs);
        Assert.Equal(0, ScanResumePolicy.MinResumeDelayMs);
        Assert.Equal(10000, ScanResumePolicy.MaxResumeDelayMs);
    }

    [Fact]
    public void Normalize_ClampsAndPreservesValues()
    {
        Assert.Equal(0, ScanResumePolicy.Normalize(-100));
        Assert.Equal(0, ScanResumePolicy.Normalize(0));
        Assert.Equal(1500, ScanResumePolicy.Normalize(1500));
        Assert.Equal(2500, ScanResumePolicy.Normalize(2500));
        Assert.Equal(10000, ScanResumePolicy.Normalize(10000));
        Assert.Equal(10000, ScanResumePolicy.Normalize(20000));
    }
}
