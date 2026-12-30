using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class PanelLayoutPresetTests
{
    [Fact]
    public void SerializeAndParse_RoundTripsPresets()
    {
        var presets = new[]
        {
            new PanelLayoutPreset
            {
                Name = "Tuning",
                ShowDemodulationPanel = false,
                ShowAudioPanel = false,
                LeftPanelWidth = 280,
                RightPanelWidth = 400,
                DetachedPanels = "Hardware",
                DetachedPanelLayouts = "Hardware|\\\\.\\DISPLAY1|900|120|380|700|0",
            },
            new PanelLayoutPreset
            {
                Name = "Spectrum focus",
                ShowFrequencyPanel = false,
                ShowHardwarePanel = false,
                LeftPanelWidth = 220,
                RightPanelWidth = 220,
                DetachedPanels = "Spectrum",
                DetachedPanelLayouts = "Spectrum|\\\\.\\DISPLAY2|-1920|40|1100|720|1",
            },
        };

        var text = PanelLayoutPresetStore.Serialize(presets);
        var parsed = PanelLayoutPresetStore.Parse(text);

        Assert.Equal(2, parsed.Count);
        Assert.Equal("Tuning", parsed[0].Name);
        Assert.False(parsed[0].ShowDemodulationPanel);
        Assert.False(parsed[0].ShowAudioPanel);
        Assert.True(parsed[0].ShowFrequencyPanel);
        Assert.Equal(280, parsed[0].LeftPanelWidth);
        Assert.Equal(400, parsed[0].RightPanelWidth);
        Assert.Equal("Hardware", parsed[0].DetachedPanels);
        Assert.Equal("Hardware|\\\\.\\DISPLAY1|900|120|380|700|0", parsed[0].DetachedPanelLayouts);
        Assert.Equal("Spectrum focus", parsed[1].Name);
        Assert.False(parsed[1].ShowFrequencyPanel);
        Assert.Equal(220, parsed[1].LeftPanelWidth);
        Assert.Equal("Spectrum", parsed[1].DetachedPanels);
    }

    [Fact]
    public void Parse_InvalidOrEmpty_ReturnsEmptyList()
    {
        Assert.Empty(PanelLayoutPresetStore.Parse(null));
        Assert.Empty(PanelLayoutPresetStore.Parse("   "));
        Assert.Empty(PanelLayoutPresetStore.Parse("not json"));
        Assert.Empty(PanelLayoutPresetStore.Parse("{}"));
    }

    [Fact]
    public void Serialize_NormalizesNamesWidthsAndDuplicates()
    {
        var presets = new[]
        {
            new PanelLayoutPreset { Name = "  My   Layout  ", LeftPanelWidth = 9999, RightPanelWidth = 10 },
            new PanelLayoutPreset { Name = "my layout", ShowAudioPanel = false, LeftPanelWidth = 360, RightPanelWidth = 360 },
            new PanelLayoutPreset { Name = "   " },
        };

        var parsed = PanelLayoutPresetStore.Parse(PanelLayoutPresetStore.Serialize(presets));

        Assert.Single(parsed);
        Assert.Equal("my layout", parsed[0].Name);
        Assert.False(parsed[0].ShowAudioPanel);
        Assert.Equal(360, parsed[0].LeftPanelWidth);
        Assert.Equal(360, parsed[0].RightPanelWidth);
    }

    [Fact]
    public void Parse_ClampsWidthsAndNormalizesMissingNames()
    {
        var parsed = PanelLayoutPresetStore.Parse(
            "[{\"Name\":\"  Wide  \",\"LeftPanelWidth\":9000,\"RightPanelWidth\":-5,\"DetachedPanels\":null},{\"Name\":\"\"}]");

        Assert.Single(parsed);
        Assert.Equal("Wide", parsed[0].Name);
        Assert.Equal(PanelLayoutPresetStore.MaxPanelWidth, parsed[0].LeftPanelWidth);
        Assert.Equal(PanelLayoutPresetStore.MinPanelWidth, parsed[0].RightPanelWidth);
        Assert.Equal(string.Empty, parsed[0].DetachedPanels);
        Assert.Equal(string.Empty, parsed[0].DetachedPanelLayouts);
    }
}
