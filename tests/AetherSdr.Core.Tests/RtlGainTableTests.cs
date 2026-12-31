using AetherSdr.Core.Receivers;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class RtlGainTableTests
{
    [Fact]
    public void TryParse_AcceptsLinesCommasSemicolonsDecimalsAndDbSuffix()
    {
        Assert.True(RtlGainTablePolicy.TryParse("12, 0, 3.5, 3.50 dB, -2.5", out var steps, out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal(new[] { -25, 0, 35, 120 }, steps);

        Assert.True(RtlGainTablePolicy.TryParse("0\n6;12 dB, 18.5", out var mixed, out _));
        Assert.Equal(new[] { 0, 60, 120, 185 }, mixed);

        Assert.True(RtlGainTablePolicy.TryParse("7", out var single, out _));
        Assert.Equal(new[] { 70 }, single);

        Assert.True(RtlGainTablePolicy.TryParse("-100, +100", out var limits, out _));
        Assert.Equal(new[] { -1000, 1000 }, limits);

        Assert.True(RtlGainTablePolicy.TryParse("3.55", out var rounded, out _));
        Assert.Equal(new[] { 36 }, rounded);
    }

    [Fact]
    public void TryParse_EmptyTextMeansBuiltInSteps()
    {
        Assert.True(RtlGainTablePolicy.TryParse(null, out var empty1, out _));
        Assert.Empty(empty1);
        Assert.True(RtlGainTablePolicy.TryParse("   \r\n , ; ", out var empty2, out _));
        Assert.Empty(empty2);
    }

    [Fact]
    public void TryParse_RejectsInvalidTokensRangesAndTooManySteps()
    {
        Assert.False(RtlGainTablePolicy.TryParse("abc", out _, out var error1));
        Assert.Contains("not a valid gain", error1);
        Assert.False(RtlGainTablePolicy.TryParse("100.1", out _, out var error2));
        Assert.Contains("outside the allowed range", error2);
        Assert.False(RtlGainTablePolicy.TryParse("-100.1", out _, out var error3));
        Assert.Contains("outside the allowed range", error3);
        Assert.False(RtlGainTablePolicy.TryParse("3 dB extra", out _, out var error4));
        Assert.Contains("not a valid gain", error4);

        var tooMany = string.Join(",", Enumerable.Range(0, RtlGainTablePolicy.MaxSteps + 1).Select(i => (i * 0.5).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Assert.False(RtlGainTablePolicy.TryParse(tooMany, out _, out var error5));
        Assert.Contains("at most 64", error5);
    }

    [Fact]
    public void Normalize_SortsDeduplicatesAndFiltersRange()
    {
        Assert.Equal(new[] { -100, 0, 50, 100 }, RtlGainTablePolicy.Normalize(new[] { 100, 0, 50, -100, 50, 1001, -1001 }));
        Assert.Empty(RtlGainTablePolicy.Normalize(null));
        Assert.Empty(RtlGainTablePolicy.Normalize(Array.Empty<int>()));
        Assert.Empty(RtlGainTablePolicy.Normalize(new[] { 2000, -2000 }));
    }

    [Fact]
    public void FormattingAndSummary_AreStable()
    {
        var steps = new[] { 0, 30, 60, 120 };
        Assert.Equal(string.Join(Environment.NewLine, new[] { "0.0", "3.0", "6.0", "12.0" }), RtlGainTablePolicy.FormatForEditing(steps));
        Assert.Equal("0.0 dB", RtlGainTablePolicy.FormatDb(0));
        Assert.Equal("-2.5 dB", RtlGainTablePolicy.FormatDb(-25));
        Assert.Equal("built-in tuner steps", RtlGainTablePolicy.FormatSummary(null));
        Assert.Equal("built-in tuner steps", RtlGainTablePolicy.FormatSummary(Array.Empty<int>()));
        Assert.Equal("1 custom step (3.0 dB)", RtlGainTablePolicy.FormatSummary(new[] { 30 }));
        Assert.Equal("4 custom steps (0.0 to 12.0 dB)", RtlGainTablePolicy.FormatSummary(steps));
        Assert.Equal("0.0 dB, 3.0 dB, 6.0 dB, 12.0 dB", RtlGainTablePolicy.FormatStepList(steps));
        Assert.Equal("none", RtlGainTablePolicy.FormatStepList(null));
        Assert.Equal("0.0 dB, 3.0 dB, ...", RtlGainTablePolicy.FormatStepList(steps, maxItems: 2));
    }

    [Fact]
    public void Store_RoundTripsAndSkipsInvalidData()
    {
        var text = RtlGainTableStore.Serialize(new[] { 120, 0, 30, 60, 30 });
        Assert.Equal("[0,30,60,120]", text);
        Assert.Equal(new[] { 0, 30, 60, 120 }, RtlGainTableStore.Parse(text));
        Assert.Equal(string.Empty, RtlGainTableStore.Serialize(Array.Empty<int>()));
        Assert.Equal(string.Empty, RtlGainTableStore.Serialize(null));
        Assert.Empty(RtlGainTableStore.Parse(null));
        Assert.Empty(RtlGainTableStore.Parse("   "));
        Assert.Empty(RtlGainTableStore.Parse("not json"));
        Assert.Empty(RtlGainTableStore.Parse("{}"));
        Assert.Equal(new[] { 0, 50 }, RtlGainTableStore.Parse("[50,0,50,5000]"));
    }
}
