using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class FrequencyParserTests
{
    [Fact]
    public void TryParseHz_SupportsDefaultMHzAndExplicitUnits()
    {
        Assert.True(FrequencyParser.TryParseHz("145.5", out var mhz));
        Assert.Equal(145_500_000, mhz);
        Assert.True(FrequencyParser.TryParseHz("145.5 MHz", out var mhzExplicit));
        Assert.Equal(145_500_000, mhzExplicit);
        Assert.True(FrequencyParser.TryParseHz("145500k", out var khz));
        Assert.Equal(145_500_000, khz);
        Assert.True(FrequencyParser.TryParseHz("145500000Hz", out var hz));
        Assert.Equal(145_500_000, hz);
        Assert.Equal("145.5", FrequencyParser.FormatMHz(145_500_000));
        Assert.Equal("433.92", FrequencyParser.FormatMHz(433_920_000));
    }

    [Fact]
    public void TryParseHz_RejectsInvalidValues()
    {
        Assert.False(FrequencyParser.TryParseHz(null, out _));
        Assert.False(FrequencyParser.TryParseHz("", out _));
        Assert.False(FrequencyParser.TryParseHz("abc", out _));
        Assert.False(FrequencyParser.TryParseHz("0", out _));
        Assert.False(FrequencyParser.TryParseHz("-5", out _));
        Assert.False(FrequencyParser.TryParseHz("NaN", out _));
    }
}
