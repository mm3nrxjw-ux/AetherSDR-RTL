using AetherSdr.Core.Receivers;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class AntennaPolicyTests
{
    [Fact]
    public void Resolve_PrefersRequestedThenCurrentThenFirst()
    {
        var available = new[] { "RX1", "RX2", "TX/RX" };
        Assert.Equal("RX2", AntennaPolicy.Resolve(available, "rx2", "RX1"));
        Assert.Equal("RX2", AntennaPolicy.Resolve(available, "  RX2  ", null));
        Assert.Equal("TX/RX", AntennaPolicy.Resolve(available, "unknown", "tx/rx"));
        Assert.Equal("RX1", AntennaPolicy.Resolve(available, null, null));
        Assert.Equal("RX1", AntennaPolicy.Resolve(available, "unknown", "missing"));
        Assert.Equal("RX2", AntennaPolicy.Resolve(Array.Empty<string>(), "RX1", "RX2"));
        Assert.Equal(string.Empty, AntennaPolicy.Resolve(Array.Empty<string>(), null, null));
    }

    [Fact]
    public void MatchAndFormatSummary_HandleAvailableAndUnsupportedPorts()
    {
        var available = new[] { "RX1", "RX2" };
        Assert.Equal("RX2", AntennaPolicy.Match(available, " rx2 "));
        Assert.Equal(string.Empty, AntennaPolicy.Match(available, "TX"));
        Assert.Equal(string.Empty, AntennaPolicy.Match(available, null));
        Assert.Equal(string.Empty, AntennaPolicy.Match(Array.Empty<string>(), "RX1"));
        Assert.Equal("unsupported", AntennaPolicy.FormatSummary(false, null, available));
        Assert.Equal("default (2 available: RX1, RX2)", AntennaPolicy.FormatSummary(true, null, available));
        Assert.Equal("RX2 (2 available: RX1, RX2)", AntennaPolicy.FormatSummary(true, "RX2", available));
    }

    [Fact]
    public void SettingsAndIni_RoundTripAntennaPort()
    {
        var settings = new AppSettings { Antenna = "RX2" };
        var json = SettingsStore.ToJson(settings);
        Assert.Contains("\"Antenna\": \"RX2\"", json);
        Assert.Equal("RX2", SettingsStore.FromJson(json).Antenna);
        var ini = IniSettings.Write(settings);
        Assert.Contains("Antenna=RX2", ini);
        Assert.Equal("RX2", IniSettings.Parse(ini).Antenna);
        Assert.Equal(string.Empty, new AppSettings().Antenna);
    }
}
