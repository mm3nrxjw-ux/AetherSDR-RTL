using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Tests;

public class ScanDwellPolicyTests
{
    [Fact]
    public void DefaultsAndLimits()
    {
        Assert.Equal(140, ScanDwellPolicy.DefaultDwellMs);
        Assert.Equal(50, ScanDwellPolicy.MinDwellMs);
        Assert.Equal(2000, ScanDwellPolicy.MaxDwellMs);
    }

    [Fact]
    public void Normalize_ClampsAndPreservesValues()
    {
        Assert.Equal(50, ScanDwellPolicy.Normalize(-10));
        Assert.Equal(50, ScanDwellPolicy.Normalize(10));
        Assert.Equal(140, ScanDwellPolicy.Normalize(140));
        Assert.Equal(850, ScanDwellPolicy.Normalize(850));
        Assert.Equal(2000, ScanDwellPolicy.Normalize(2000));
        Assert.Equal(2000, ScanDwellPolicy.Normalize(9000));
    }
}
