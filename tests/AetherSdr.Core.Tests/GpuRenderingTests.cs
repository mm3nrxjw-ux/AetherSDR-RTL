using AetherSdr.Core.Engine;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class GpuRenderingTests
{
    [Fact]
    public void GpuRenderingPolicy_FormatsHardwareAndSoftwareStates()
    {
        Assert.True(GpuRenderingPolicy.DefaultEnabled);
        Assert.True(GpuRenderingPolicy.IsHardwareAccelerated(true, 2));
        Assert.True(GpuRenderingPolicy.IsHardwareAccelerated(true, 1));
        Assert.False(GpuRenderingPolicy.IsHardwareAccelerated(true, 0));
        Assert.False(GpuRenderingPolicy.IsHardwareAccelerated(false, 2));
        Assert.Equal("tier 2 (full hardware acceleration)", GpuRenderingPolicy.RenderTierLabel(2));
        Assert.Equal("tier 1 (partial hardware acceleration)", GpuRenderingPolicy.RenderTierLabel(1));
        Assert.Equal("tier 0 (software fallback)", GpuRenderingPolicy.RenderTierLabel(0));
        Assert.Equal("GPU rendering: on · hardware accelerated (tier 2 (full hardware acceleration))", GpuRenderingPolicy.FormatSummary(true, 2));
        Assert.Equal("GPU rendering: on · tier 0 (software fallback)", GpuRenderingPolicy.FormatSummary(true, 0));
        Assert.Equal("GPU rendering: off · software rendering", GpuRenderingPolicy.FormatSummary(false, 2));
        Assert.Equal("Hardware-accelerated spectrum and waterfall · tier 2 (full hardware acceleration)", GpuRenderingPolicy.FormatHint(true, 2));
        Assert.Equal("GPU requested but unavailable · tier 0 (software fallback)", GpuRenderingPolicy.FormatHint(true, 0));
        Assert.Equal("Software rendering · GPU acceleration disabled", GpuRenderingPolicy.FormatHint(false, 2));
        Assert.False(GpuRenderingPolicy.IsRestartRequired(true, true));
        Assert.False(GpuRenderingPolicy.IsRestartRequired(false, false));
        Assert.True(GpuRenderingPolicy.IsRestartRequired(false, true));
        Assert.True(GpuRenderingPolicy.IsRestartRequired(true, false));
        Assert.Equal("Restart AetherSDR to apply GPU rendering off (currently on)", GpuRenderingPolicy.FormatPendingHint(false, true));
        Assert.Equal("Restart AetherSDR to apply GPU rendering on (currently off)", GpuRenderingPolicy.FormatPendingHint(true, false));
    }

    [Fact]
    public void IniSettings_RoundTripsGpuRenderingSetting()
    {
        var disabled = IniSettings.Parse(IniSettings.Write(new AppSettings { GpuRenderingEnabled = false }));
        Assert.False(disabled.GpuRenderingEnabled);
        var enabled = IniSettings.Parse(IniSettings.Write(new AppSettings { GpuRenderingEnabled = true }));
        Assert.True(enabled.GpuRenderingEnabled);
        Assert.Contains("GpuRenderingEnabled=false", IniSettings.Write(new AppSettings { GpuRenderingEnabled = false }));
        Assert.True(new AppSettings().GpuRenderingEnabled);
    }
}
