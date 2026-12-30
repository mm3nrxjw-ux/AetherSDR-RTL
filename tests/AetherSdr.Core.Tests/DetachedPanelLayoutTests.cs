using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class DetachedPanelLayoutTests
{
    [Fact]
    public void SerializeAndParse_RoundTripsMultiplePanels()
    {
        var layouts = new Dictionary<string, DetachedPanelLayout>(StringComparer.OrdinalIgnoreCase)
        {
            ["Frequency"] = new("Frequency", "\\\\.\\DISPLAY1", 100, 80, 360, 300, false),
            ["Spectrum"] = new("Spectrum", "\\\\.\\DISPLAY2", -1920, 40, 1000, 680, true),
        };

        var text = DetachedPanelLayoutStore.Serialize(layouts);
        var parsed = DetachedPanelLayoutStore.Parse(text);

        Assert.Equal(2, parsed.Count);
        Assert.Equal(layouts["Frequency"], parsed["Frequency"]);
        Assert.Equal(layouts["Spectrum"], parsed["Spectrum"]);
        Assert.True(parsed.ContainsKey("spectrum"));
    }

    [Fact]
    public void Parse_EmptyOrInvalidEntries_ReturnsOnlyValidLayouts()
    {
        var parsed = DetachedPanelLayoutStore.Parse(
            "bad;Frequency|\\\\.\\DISPLAY1|1|2|3;Spectrum|\\\\.\\DISPLAY2|-1920|0|0|680|1;Audio|\\\\.\\DISPLAY3|a|0|360|300|0;Hardware|\\\\.\\DISPLAY4|10|20|380|700|1");

        Assert.Single(parsed);
        Assert.Equal(new DetachedPanelLayout("Hardware", "\\\\.\\DISPLAY4", 10, 20, 380, 700, true), parsed["Hardware"]);
        Assert.Empty(DetachedPanelLayoutStore.Parse(null));
        Assert.Empty(DetachedPanelLayoutStore.Parse("   "));
    }

    [Fact]
    public void Serialize_SkipsInvalidPanelAndMonitorIds()
    {
        var layouts = new Dictionary<string, DetachedPanelLayout>
        {
            ["Frequency"] = new("Frequency", "\\\\.\\DISPLAY1", 0, 0, 360, 300, false),
            ["bad|id"] = new("bad|id", "\\\\.\\DISPLAY1", 0, 0, 360, 300, false),
            ["Audio"] = new("Audio", "bad;monitor", 0, 0, 360, 300, false),
        };

        var text = DetachedPanelLayoutStore.Serialize(layouts);

        Assert.Equal("Frequency|\\\\.\\DISPLAY1|0|0|360|300|0", text);
    }
}
