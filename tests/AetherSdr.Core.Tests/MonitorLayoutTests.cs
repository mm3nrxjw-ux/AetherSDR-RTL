using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class MonitorLayoutTests
{
    [Fact]
    public void SerializeAndParse_RoundTripsMultipleMonitors()
    {
        var layouts = new Dictionary<string, MonitorLayout>(StringComparer.OrdinalIgnoreCase)
        {
            ["\\\\.\\DISPLAY2"] = new("\\\\.\\DISPLAY2", 0, 0, 1600, 900, true),
            ["\\\\.\\DISPLAY1"] = new("\\\\.\\DISPLAY1", -1920, 40, 1400, 820, false),
        };

        var text = MonitorLayoutStore.Serialize(layouts);
        var parsed = MonitorLayoutStore.Parse(text);

        Assert.Equal(2, parsed.Count);
        Assert.Equal(layouts["\\\\.\\DISPLAY1"], parsed["\\\\.\\DISPLAY1"]);
        Assert.Equal(layouts["\\\\.\\DISPLAY2"], parsed["\\\\.\\DISPLAY2"]);
        Assert.True(parsed.ContainsKey("\\\\.\\display2"));
    }

    [Fact]
    public void Parse_EmptyOrInvalidEntries_ReturnsOnlyValidLayouts()
    {
        var parsed = MonitorLayoutStore.Parse(
            "bad;\\\\.\\DISPLAY1|1|2|3;\\\\.\\DISPLAY2|-1920|0|0|900|1;\\\\.\\DISPLAY3|a|0|1200|800|0;\\\\.\\DISPLAY4|10|20|1280|720|1");

        Assert.Single(parsed);
        Assert.Equal(new MonitorLayout("\\\\.\\DISPLAY4", 10, 20, 1280, 720, true), parsed["\\\\.\\DISPLAY4"]);
        Assert.Empty(MonitorLayoutStore.Parse(null));
        Assert.Empty(MonitorLayoutStore.Parse("   "));
    }

    [Fact]
    public void Serialize_SkipsInvalidMonitorIds()
    {
        var layouts = new Dictionary<string, MonitorLayout>
        {
            ["\\\\.\\DISPLAY1"] = new("\\\\.\\DISPLAY1", 0, 0, 1280, 720, false),
            ["bad|id"] = new("bad|id", 0, 0, 1280, 720, false),
        };

        var text = MonitorLayoutStore.Serialize(layouts);

        Assert.Equal("\\\\.\\DISPLAY1|0|0|1280|720|0", text);
    }
}
