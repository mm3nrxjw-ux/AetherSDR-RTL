using AetherSdr.Core.Receivers;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class GpioTests
{
    [Fact]
    public void TryParseMask_AcceptsDecimalHexBinaryAndUnderscores()
    {
        Assert.True(GpioPolicy.TryParseMask("13", out var dec));
        Assert.Equal(13u, dec);
        Assert.True(GpioPolicy.TryParseMask("0x0f", out var hex));
        Assert.Equal(15u, hex);
        Assert.True(GpioPolicy.TryParseMask(" 0XFF_00 ", out var hexUnderscore));
        Assert.Equal(0xFF00u, hexUnderscore);
        Assert.True(GpioPolicy.TryParseMask("0b1010_0101", out var binary));
        Assert.Equal(0b10100101u, binary);
        Assert.True(GpioPolicy.TryParseMask("4294967295", out var maxDecimal));
        Assert.Equal(uint.MaxValue, maxDecimal);
        Assert.True(GpioPolicy.TryParseMask("0xFFFFFFFF", out var maxHex));
        Assert.Equal(uint.MaxValue, maxHex);
    }

    [Fact]
    public void TryParseMask_RejectsInvalidOrOutOfRange()
    {
        Assert.False(GpioPolicy.TryParseMask(null, out _));
        Assert.False(GpioPolicy.TryParseMask("   ", out _));
        Assert.False(GpioPolicy.TryParseMask("0x", out _));
        Assert.False(GpioPolicy.TryParseMask("0b", out _));
        Assert.False(GpioPolicy.TryParseMask("0b102", out _));
        Assert.False(GpioPolicy.TryParseMask("0x1FFFFFFFF", out _));
        Assert.False(GpioPolicy.TryParseMask("4294967296", out _));
        Assert.False(GpioPolicy.TryParseMask("-1", out _));
        Assert.False(GpioPolicy.TryParseMask("+1", out _));
        Assert.False(GpioPolicy.TryParseMask("abc", out _));
        Assert.False(GpioPolicy.TryParseMask("0xGG", out _));
    }

    [Fact]
    public void FormatAndFindBank_HandleReadback()
    {
        var banks = new[]
        {
            new SdrGpioBank("gpio", 0x0F, 0x05),
            new SdrGpioBank("gpio2", 0, 0),
        };

        Assert.Equal("0xF", GpioPolicy.FormatMask(0x0F));
        Assert.Equal("gpio: dir 0xF, out 0x5", GpioPolicy.FormatBankLine(banks[0]));
        Assert.Equal("gpio: dir 0xF, out 0x5; gpio2: dir 0x0, out 0x0", GpioPolicy.FormatSummary(banks));
        Assert.Equal("none", GpioPolicy.FormatSummary(Array.Empty<SdrGpioBank>()));
        Assert.Same(banks[1], GpioPolicy.FindBank(banks, " GPIO2 "));
        Assert.Null(GpioPolicy.FindBank(banks, "missing"));
        Assert.Null(GpioPolicy.FindBank(banks, null));
    }

    [Fact]
    public void BandStore_RoundTripsMappingsAndNormalizes()
    {
        var mappings = new Dictionary<string, GpioBandSetting>(StringComparer.OrdinalIgnoreCase)
        {
            [" 2m   Ham "] = new(" gpio ", 0x02),
            ["70cm Ham"] = new("gpio", 0),
            ["  "] = new("gpio", 4),
            ["No bank"] = new(" ", 8),
        };

        var text = GpioBandStore.Serialize(mappings);
        Assert.Contains("\"2m Ham\"", text);
        Assert.Contains("\"70cm Ham\"", text);
        Assert.DoesNotContain("No bank", text);

        var parsed = GpioBandStore.Parse(text);
        Assert.Equal(2, parsed.Count);
        Assert.Equal(new GpioBandSetting("gpio", 2), parsed["2m Ham"]);
        Assert.Equal(new GpioBandSetting("gpio", 0), parsed["70cm Ham"]);
        Assert.Equal(new GpioBandSetting("gpio", 2), GpioBandStore.GetMapping(parsed, "  2m   Ham "));
        Assert.Null(GpioBandStore.GetMapping(parsed, "Unknown"));
        Assert.Null(GpioBandStore.GetMapping(parsed, null));
    }

    [Fact]
    public void BandStore_InvalidOrEmpty_ReturnsEmptyTable()
    {
        Assert.Empty(GpioBandStore.Parse(null));
        Assert.Empty(GpioBandStore.Parse(" "));
        Assert.Empty(GpioBandStore.Parse("not json"));
        Assert.Empty(GpioBandStore.Parse("[]"));
        Assert.Empty(GpioBandStore.Serialize(new Dictionary<string, GpioBandSetting>()));
        Assert.Empty(GpioBandStore.Parse("{\"\":{\"Bank\":\"gpio\",\"Value\":1},\"Bad\":null,\"NoBank\":{\"Bank\":\"\",\"Value\":2}}"));
    }

    [Fact]
    public void InferDirectionMask_OrsValuesForBankOnly()
    {
        var mappings = new Dictionary<string, GpioBandSetting>(StringComparer.OrdinalIgnoreCase)
        {
            ["2m Ham"] = new("gpio", 0b0001),
            ["70cm Ham"] = new("GPIO", 0b0100),
            ["Airband"] = new("gpio2", 0b1000),
            ["Weather"] = new("gpio", 0b0010),
        };

        Assert.Equal(0b0111u, GpioBandStore.InferDirectionMask(mappings, " gpio "));
        Assert.Equal(0b1000u, GpioBandStore.InferDirectionMask(mappings, "gpio2"));
        Assert.Equal(0u, GpioBandStore.InferDirectionMask(mappings, "missing"));
        Assert.Equal(0u, GpioBandStore.InferDirectionMask(mappings, null));
    }

    [Fact]
    public void DirectionStore_RoundTripsAndNormalizes()
    {
        var directions = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase)
        {
            [" gpio "] = 0x0F,
            ["gpio2"] = 0,
            [" "] = 0xFF,
        };

        var text = GpioDirectionStore.Serialize(directions);
        Assert.Contains("\"gpio\":15", text);
        Assert.Contains("\"gpio2\":0", text);

        var parsed = GpioDirectionStore.Parse(text);
        Assert.Equal(2, parsed.Count);
        Assert.Equal(15u, parsed["gpio"]);
        Assert.True(GpioDirectionStore.TryGetDirection(parsed, "GPIO", out var mask));
        Assert.Equal(15u, mask);
        Assert.True(GpioDirectionStore.TryGetDirection(parsed, "gpio2", out var zero));
        Assert.Equal(0u, zero);
        Assert.False(GpioDirectionStore.TryGetDirection(parsed, "missing", out _));
        Assert.False(GpioDirectionStore.TryGetDirection(parsed, null, out _));
        Assert.Empty(GpioDirectionStore.Parse("not json"));
        Assert.Empty(GpioDirectionStore.Parse("[]"));
        Assert.Empty(GpioDirectionStore.Parse(null));
        Assert.Empty(GpioDirectionStore.Serialize(new Dictionary<string, uint>()));
    }
}
