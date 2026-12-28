using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Tests;

public class ClockSourcePolicyTests
{
    [Fact]
    public void Resolve_PrefersRequestedSourceCaseInsensitively()
    {
        var available = new[] { "internal", "external", "gpsdo" };
        Assert.Equal("external", ClockSourcePolicy.Resolve(available, "EXTERNAL", "internal"));
    }

    [Fact]
    public void Resolve_FallsBackToCurrentSourceWhenRequestedUnavailable()
    {
        var available = new[] { "internal", "external" };
        Assert.Equal("internal", ClockSourcePolicy.Resolve(available, "gpsdo", "internal"));
    }

    [Fact]
    public void Resolve_FallsBackToFirstSourceWhenCurrentUnavailable()
    {
        var available = new[] { "internal", "external" };
        Assert.Equal("internal", ClockSourcePolicy.Resolve(available, null, "gpsdo"));
    }

    [Fact]
    public void Resolve_ReturnsCurrentWhenNoSourcesAvailable()
    {
        Assert.Equal("Internal", ClockSourcePolicy.Resolve(Array.Empty<string>(), "external", "Internal"));
        Assert.Equal(string.Empty, ClockSourcePolicy.Resolve(Array.Empty<string>(), null, null));
    }
}
