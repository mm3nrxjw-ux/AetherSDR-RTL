using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Tests;

public class TimeSourcePolicyTests
{
    [Fact]
    public void Resolve_PrefersRequestedSourceCaseInsensitively()
    {
        var available = new[] { "Internal", "PPS", "GPSDO" };
        Assert.Equal("PPS", TimeSourcePolicy.Resolve(available, "pps", "Internal"));
    }

    [Fact]
    public void Resolve_FallsBackToCurrentSourceWhenRequestedUnavailable()
    {
        var available = new[] { "Internal", "PPS" };
        Assert.Equal("Internal", TimeSourcePolicy.Resolve(available, "GPSDO", "internal"));
    }

    [Fact]
    public void Resolve_FallsBackToFirstSourceWhenCurrentUnavailable()
    {
        var available = new[] { "Internal", "PPS" };
        Assert.Equal("Internal", TimeSourcePolicy.Resolve(available, null, "GPSDO"));
    }

    [Fact]
    public void Resolve_ReturnsCurrentWhenNoSourcesAvailable()
    {
        Assert.Equal("Internal", TimeSourcePolicy.Resolve(Array.Empty<string>(), "PPS", "Internal"));
        Assert.Equal(string.Empty, TimeSourcePolicy.Resolve(Array.Empty<string>(), null, null));
    }
}
