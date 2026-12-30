using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class ScanRangeStoreTests
{
    [Fact]
    public void SerializeAndParse_RoundTripsRanges()
    {
        var ranges = new[]
        {
            new ScanRange { Name = "CB band", StartHz = 27_500_000, EndHz = 27_600_000, StepHz = 10_000 },
            new ScanRange { Name = "2m calling", StartHz = 145_500_000, EndHz = 146_000_000, StepHz = 12_500 },
        };

        var text = ScanRangeStore.Serialize(ranges);
        var parsed = ScanRangeStore.Parse(text);

        Assert.Equal(2, parsed.Count);
        Assert.Equal("CB band", parsed[0].Name);
        Assert.Equal(27_500_000, parsed[0].StartHz);
        Assert.Equal(27_600_000, parsed[0].EndHz);
        Assert.Equal(10_000, parsed[0].StepHz);
        Assert.Equal("2m calling", parsed[1].Name);
    }

    [Fact]
    public void Normalize_SwapsBoundsClampsStepAndNamesBlankRanges()
    {
        var parsed = ScanRangeStore.Parse(
            "[{\"Name\":\"\",\"StartHz\":28000000,\"EndHz\":25000000,\"StepHz\":1}," +
            "{\"Name\":\"  My   Range \",\"StartHz\":1000000,\"EndHz\":2000000,\"StepHz\":99999999}," +
            "{\"Name\":\"bad\",\"StartHz\":0,\"EndHz\":1000000,\"StepHz\":1000}]");

        Assert.Equal(2, parsed.Count);
        Assert.Equal("25-28 MHz", parsed[0].Name);
        Assert.Equal(25_000_000, parsed[0].StartHz);
        Assert.Equal(28_000_000, parsed[0].EndHz);
        Assert.Equal(ScanRangeStore.MinStepHz, parsed[0].StepHz);
        Assert.Equal("My Range", parsed[1].Name);
        Assert.Equal(ScanRangeStore.MaxStepHz, parsed[1].StepHz);
    }

    [Fact]
    public void Parse_InvalidOrEmpty_ReturnsEmptyList()
    {
        Assert.Empty(ScanRangeStore.Parse(null));
        Assert.Empty(ScanRangeStore.Parse("   "));
        Assert.Empty(ScanRangeStore.Parse("not json"));
        Assert.Empty(ScanRangeStore.Parse("{}"));
        Assert.Empty(ScanRangeStore.Serialize(Array.Empty<ScanRange>()));
    }
}
