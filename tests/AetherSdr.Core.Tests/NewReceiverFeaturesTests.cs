using AetherSdr.Core.Receivers;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class RtlUsbBufferPolicyTests
{
    [Fact]
    public void Defaults_MatchLibrtlsdrDefaults()
    {
        Assert.Equal(15, RtlUsbBufferPolicy.DefaultBufferCount);
        Assert.Equal(256, RtlUsbBufferPolicy.DefaultBufferSizeKb);
        Assert.Equal(256u * 1024u, RtlUsbBufferPolicy.ToBufferLengthBytes(256));
        Assert.Equal(15 * 256 * 1024L, RtlUsbBufferPolicy.TotalBufferBytes(15, 256));
    }

    [Fact]
    public void Normalize_ClampsCountAndSizeToSupportedRange()
    {
        Assert.Equal(1, RtlUsbBufferPolicy.NormalizeBufferCount(0));
        Assert.Equal(64, RtlUsbBufferPolicy.NormalizeBufferCount(999));
        Assert.Equal(8, RtlUsbBufferPolicy.NormalizeBufferSizeKb(1));
        Assert.Equal(1024, RtlUsbBufferPolicy.NormalizeBufferSizeKb(4096));
    }

    [Fact]
    public void ToBufferLengthBytes_IsAlwaysMultipleOf512()
    {
        for (var kb = 1; kb <= 2048; kb += 7)
        {
            var bytes = RtlUsbBufferPolicy.ToBufferLengthBytes(kb);
            Assert.Equal(0u, bytes % RtlUsbBufferPolicy.BufferAlignmentBytes);
        }
    }

    [Fact]
    public void ToBufferSizeKb_RoundsToNearestKilobyteAndClamps()
    {
        Assert.Equal(512, RtlUsbBufferPolicy.ToBufferSizeKb(512u * 1024u));
        Assert.Equal(8, RtlUsbBufferPolicy.ToBufferSizeKb(0));
        Assert.Equal(1024, RtlUsbBufferPolicy.ToBufferSizeKb(8u * 1024u * 1024u));
    }

    [Fact]
    public void FormatSummary_IncludesCountSizeAndTotal()
    {
        Assert.Equal("32 x 512 KB (16384 KB total)", RtlUsbBufferPolicy.FormatSummary(32, 512));
        Assert.Equal("64 x 1024 KB (65536 KB total)", RtlUsbBufferPolicy.FormatSummary(99, 4096));
    }
}

public class TunerFilterBandwidthPolicyTests
{
    [Fact]
    public void SupportsTunerFilterBandwidth_RecognizesRtlTunersOnly()
    {
        Assert.True(TunerFilterBandwidthPolicy.SupportsTunerFilterBandwidth(TunerFilterBandwidthPolicy.TunerTypeE4000));
        Assert.True(TunerFilterBandwidthPolicy.SupportsTunerFilterBandwidth(TunerFilterBandwidthPolicy.TunerTypeR820T));
        Assert.True(TunerFilterBandwidthPolicy.SupportsTunerFilterBandwidth(TunerFilterBandwidthPolicy.TunerTypeR828D));
        Assert.False(TunerFilterBandwidthPolicy.SupportsTunerFilterBandwidth(0));
        Assert.False(TunerFilterBandwidthPolicy.SupportsTunerFilterBandwidth(2));
    }

    [Fact]
    public void ResolveHz_MapsModesToHardwareBandwidths()
    {
        Assert.Equal(0u, TunerFilterBandwidthPolicy.ResolveHz(TunerFilterBandwidthMode.Auto));
        Assert.Equal(2_000_000u, TunerFilterBandwidthPolicy.ResolveHz(TunerFilterBandwidthMode.Narrow));
        Assert.Equal(4_000_000u, TunerFilterBandwidthPolicy.ResolveHz(TunerFilterBandwidthMode.Medium));
        Assert.Equal(8_000_000u, TunerFilterBandwidthPolicy.ResolveHz(TunerFilterBandwidthMode.Wide));
    }

    [Fact]
    public void Normalize_InvalidEnumValueFallsBackToAuto()
    {
        Assert.Equal(TunerFilterBandwidthMode.Auto, TunerFilterBandwidthPolicy.Normalize((TunerFilterBandwidthMode)99));
        Assert.Equal(TunerFilterBandwidthMode.Wide, TunerFilterBandwidthPolicy.Normalize(TunerFilterBandwidthMode.Wide));
    }

    [Fact]
    public void LabelsAndFormat_DescribeModes()
    {
        Assert.Equal("Auto (sample rate)", TunerFilterBandwidthPolicy.Label(TunerFilterBandwidthMode.Auto));
        Assert.Equal("Narrow (2 MHz)", TunerFilterBandwidthPolicy.Label(TunerFilterBandwidthMode.Narrow));
        Assert.Equal("Medium (4 MHz)", TunerFilterBandwidthPolicy.Label(TunerFilterBandwidthMode.Medium));
        Assert.Equal("Wide (8 MHz)", TunerFilterBandwidthPolicy.Label(TunerFilterBandwidthMode.Wide));
        Assert.Equal("Auto (sample rate)", TunerFilterBandwidthPolicy.FormatHz(0));
        Assert.Equal("4.0 MHz", TunerFilterBandwidthPolicy.FormatHz(4_000_000));
    }
}

public class ReceiverProfileStoreTests
{
    [Fact]
    public void BuildKey_CombinesModelAndSerialWhenAvailable()
    {
        Assert.Equal("rtl-r820t|serial:00000001", ReceiverProfilePolicy.BuildKey(" RTL-R820T ", " 00000001 "));
        Assert.Equal("rtl-r820t", ReceiverProfilePolicy.BuildKey("rtl-r820t", " "));
        Assert.Equal("serial:00000001", ReceiverProfilePolicy.BuildKey("", "00000001"));
        Assert.Equal(string.Empty, ReceiverProfilePolicy.BuildKey(null, " "));
    }

    [Fact]
    public void SwapProfiles_RoundTripNormalizedKeysAndValues()
    {
        var profiles = new Dictionary<string, bool>
        {
            ["RTL-R820T|serial:00000001"] = true,
            ["rtl-r820t2|serial:00000001"] = false,
            ["  "] = true,
        };

        var text = SwapIqProfileStore.Serialize(profiles);
        Assert.Equal("{\"rtl-r820t2|serial:00000001\":false,\"rtl-r820t|serial:00000001\":true}", text);

        var parsed = SwapIqProfileStore.Parse(text);
        Assert.Equal(2, parsed.Count);
        Assert.True(parsed["rtl-r820t|serial:00000001"]);
        Assert.False(parsed["rtl-r820t2|serial:00000001"]);
        Assert.Equal(text, SwapIqProfileStore.Serialize(parsed));
    }

    [Fact]
    public void SwapProfiles_EmptyAndInvalidTextReturnEmptyMap()
    {
        Assert.Empty(SwapIqProfileStore.Parse(null));
        Assert.Empty(SwapIqProfileStore.Parse(""));
        Assert.Empty(SwapIqProfileStore.Parse("not json"));
        Assert.Empty(SwapIqProfileStore.Parse("[true,false]"));
        Assert.Equal(string.Empty, SwapIqProfileStore.Serialize(new Dictionary<string, bool>()));
    }

    [Fact]
    public void TryGetAndSet_MatchKeysCaseInsensitively()
    {
        var profiles = new Dictionary<string, bool>();
        SwapIqProfileStore.Set(profiles, " RTL-R820T|serial:ABC ", true);
        Assert.Single(profiles);

        Assert.True(SwapIqProfileStore.TryGet(profiles, "rtl-r820t|serial:abc", out var swapped));
        Assert.True(swapped);
        Assert.False(SwapIqProfileStore.TryGet(profiles, "rtl-r820t2|serial:abc", out _));
        Assert.False(SwapIqProfileStore.TryGet(null, "rtl-r820t", out _));
    }

    [Fact]
    public void Set_EmptyKeyIsIgnored()
    {
        var profiles = new Dictionary<string, bool>();
        SwapIqProfileStore.Set(profiles, "   ", true);
        Assert.Empty(profiles);
    }
}
