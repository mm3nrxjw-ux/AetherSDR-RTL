using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Tests;

public class SignalScaleTests
{
    [Fact]
    public void FormatDbfs_UsesInvariantCulture()
    {
        Assert.Equal("-21.6 dBFS", SignalScale.FormatDbfs(-21.6));
    }

    [Theory]
    [InlineData(-100.0, "S0")]
    [InlineData(-97.0, "S1")]
    [InlineData(-94.0, "S2")]
    [InlineData(-73.0, "S9")]
    [InlineData(-72.0, "S9")]
    [InlineData(-70.0, "S9+3")]
    [InlineData(-67.0, "S9+6")]
    [InlineData(-64.0, "S9+9")]
    [InlineData(-13.0, "S9+60")]
    [InlineData(-5.0, "S9+60")]
    public void FormatSPoints_UsesThreeDbSUnitsAndCapsAtS9Plus60(double dbfs, string expected)
    {
        Assert.Equal(expected, SignalScale.FormatSPoints(dbfs));
    }

    [Fact]
    public void NormalizeSPoints_SpansS1ToS9Plus60()
    {
        Assert.Equal(0.0, SignalScale.NormalizeSPoints(SignalScale.S1Dbfs), 6);
        Assert.Equal(1.0, SignalScale.NormalizeSPoints(SignalScale.S9Plus60Dbfs), 6);
        Assert.Equal(24.0 / 84.0, SignalScale.NormalizeSPoints(SignalScale.S9Dbfs), 6);
    }

    [Fact]
    public void NormalizeDbfs_SpansMinus100ToZero()
    {
        Assert.Equal(0.0, SignalScale.NormalizeDbfs(-100.0), 6);
        Assert.Equal(0.5, SignalScale.NormalizeDbfs(-50.0), 6);
        Assert.Equal(1.0, SignalScale.NormalizeDbfs(0.0), 6);
    }
}
