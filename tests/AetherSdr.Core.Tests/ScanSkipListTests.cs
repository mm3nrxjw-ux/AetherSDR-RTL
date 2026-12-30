using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class ScanSkipListTests
{
    [Fact]
    public void Parse_SupportsFrequenciesRangesUnitsAndSeparators()
    {
        var ranges = ScanSkipListStore.Parse("433.92, 145.5-146.0 MHz; 462.5625..462.725; 145500k-146000k\n27.555MHz");

        Assert.Equal(4, ranges.Count);
        Assert.Equal(new ScanSkipRange(27_555_000, 27_555_000), ranges[0]);
        Assert.Equal(new ScanSkipRange(145_500_000, 146_000_000), ranges[1]);
        Assert.Equal(new ScanSkipRange(433_920_000, 433_920_000), ranges[2]);
        Assert.Equal(new ScanSkipRange(462_562_500, 462_725_000), ranges[3]);
    }

    [Fact]
    public void Parse_NormalizesSwapsAndMergesOverlappingRanges()
    {
        var ranges = ScanSkipListStore.Parse("146-145.5; 145.8-146.2; 433.92");

        Assert.Equal(2, ranges.Count);
        Assert.Equal(new ScanSkipRange(145_500_000, 146_200_000), ranges[0]);
        Assert.Equal(new ScanSkipRange(433_920_000, 433_920_000), ranges[1]);
        Assert.Equal("145.5-146.2;433.92", ScanSkipListStore.Serialize(ranges));
        Assert.Equal("145.5-146.2 MHz\r\n433.92 MHz".Replace("\r\n", Environment.NewLine), ScanSkipListStore.FormatForEditing(ranges));
    }

    [Fact]
    public void Contains_ChecksInclusiveRangeBoundaries()
    {
        var ranges = ScanSkipListStore.Parse("145.5-146; 433.92");

        Assert.True(ScanSkipListStore.Contains(ranges, 145_500_000));
        Assert.True(ScanSkipListStore.Contains(ranges, 145_800_000));
        Assert.True(ScanSkipListStore.Contains(ranges, 146_000_000));
        Assert.True(ScanSkipListStore.Contains(ranges, 433_920_000));
        Assert.False(ScanSkipListStore.Contains(ranges, 145_499_999));
        Assert.False(ScanSkipListStore.Contains(ranges, 146_000_001));
        Assert.False(ScanSkipListStore.Contains(Array.Empty<ScanSkipRange>(), 433_920_000));
    }

    [Fact]
    public void TryParse_RejectsInvalidEntriesAndReportsToken()
    {
        Assert.True(ScanSkipListStore.TryParse("145.5-146, 433.92", out var valid, out var error));
        Assert.Null(error);
        Assert.Equal(2, valid.Count);

        Assert.True(ScanSkipListStore.TryParse("   ", out var empty, out var emptyError));
        Assert.Null(emptyError);
        Assert.Empty(empty);

        Assert.False(ScanSkipListStore.TryParse("145.5, abc", out _, out var badError));
        Assert.Equal("abc", badError);
        Assert.False(ScanSkipListStore.TryParse("0", out _, out _));
        Assert.False(ScanSkipListStore.TryParse("145.5-", out _, out _));
        Assert.False(ScanSkipListStore.TryParse("-5", out _, out _));
        Assert.False(ScanSkipListStore.TryParse("145-146-147", out _, out _));
    }

    [Fact]
    public void Parse_IsLenientAndSerializeRoundTrips()
    {
        var ranges = ScanSkipListStore.Parse("bad, 145.5-146, , 433.92");
        Assert.Equal(2, ranges.Count);

        var text = ScanSkipListStore.Serialize(ranges);
        Assert.Equal("145.5-146;433.92", text);
        var roundTrip = ScanSkipListStore.Parse(text);
        Assert.Equal(2, roundTrip.Count);
        Assert.Equal(new ScanSkipRange(145_500_000, 146_000_000), roundTrip[0]);
        Assert.Equal(new ScanSkipRange(433_920_000, 433_920_000), roundTrip[1]);
    }
}
