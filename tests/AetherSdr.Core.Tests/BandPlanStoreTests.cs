using AetherSdr.Core.Dsp;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class BandPlanStoreTests
{
    [Fact]
    public void CreateDefaults_HasExpectedBands()
    {
        var defaults = BandPlanStore.CreateDefaults();

        Assert.Equal(11, defaults.Count);
        Assert.Equal("FM Broadcast", defaults[0].Name);
        Assert.Equal("87.5 – 108 MHz", defaults[0].RangeLabel);
        Assert.Equal(87_500_000, defaults[0].StartHz);
        Assert.Equal(108_000_000, defaults[0].EndHz);
        Assert.Equal(100_000, defaults[0].StepHz);
        Assert.Equal(DemodMode.WFM, defaults[0].Mode);
        Assert.Equal("11m CB", defaults[^1].Name);
        Assert.Equal(DemodMode.AM, defaults[^1].Mode);
    }

    [Fact]
    public void Serialize_DefaultPlan_ReturnsEmptyString()
    {
        Assert.Equal(string.Empty, BandPlanStore.Serialize(BandPlanStore.CreateDefaults()));
        Assert.True(BandPlanStore.IsDefault(BandPlanStore.CreateDefaults()));
    }

    [Fact]
    public void SerializeAndParse_RoundTripsCustomizedBand()
    {
        var bands = new[]
        {
            new BandPreset("Airband Custom", "118 – 136 MHz", 118_000_000, 136_000_000, 121_500_000, 12_500, DemodMode.NFM, 12_500),
            new BandPreset("CB Custom", "26.5 – 27.5 MHz", 26_500_000, 27_500_000, 27_185_000, 5_000, DemodMode.AM, 8_000),
        };

        var text = BandPlanStore.Serialize(bands);
        var parsed = BandPlanStore.Parse(text);

        Assert.False(BandPlanStore.IsDefault(parsed));
        Assert.Equal(2, parsed.Count);
        Assert.Equal("Airband Custom", parsed[0].Name);
        Assert.Equal(12_500, parsed[0].StepHz);
        Assert.Equal(DemodMode.NFM, parsed[0].Mode);
        Assert.Equal("CB Custom", parsed[1].Name);
        Assert.Equal(DemodMode.AM, parsed[1].Mode);
        Assert.Contains("\"Mode\":\"NFM\"", text);
    }

    [Fact]
    public void Parse_EmptyOrInvalid_ReturnsDefaults()
    {
        Assert.Equal(11, BandPlanStore.Parse(null).Count);
        Assert.Equal(11, BandPlanStore.Parse("   ").Count);
        Assert.Equal(11, BandPlanStore.Parse("not json").Count);
        Assert.Equal(11, BandPlanStore.Parse("{}").Count);
        Assert.Equal(11, BandPlanStore.Parse("[{\"Name\":\"Bad\",\"Mode\":\"Nope\"}]").Count);
    }

    [Fact]
    public void Normalize_SwapsBoundsClampsStepAndNormalizesName()
    {
        var parsed = BandPlanStore.Parse(
            "[{\"Name\":\"  My   Band \",\"StartHz\":28000000,\"EndHz\":25000000,\"DefaultHz\":27000000,\"StepHz\":1,\"Mode\":\"AM\",\"BandwidthHz\":999999}]");

        Assert.Single(parsed);
        Assert.Equal("My Band", parsed[0].Name);
        Assert.Equal(25_000_000, parsed[0].StartHz);
        Assert.Equal(28_000_000, parsed[0].EndHz);
        Assert.Equal(27_000_000, parsed[0].DefaultHz);
        Assert.Equal(BandPlanStore.MinStepHz, parsed[0].StepHz);
        Assert.Equal(20_000, parsed[0].BandwidthHz);
        Assert.Equal("25 – 28 MHz", parsed[0].RangeLabel);
    }

    [Fact]
    public void Normalize_ClampsDefaultFrequencyAndModeBandwidth()
    {
        var parsed = BandPlanStore.Parse(
            "[{\"Name\":\"Test\",\"RangeLabel\":\"Custom\",\"StartHz\":100000000,\"EndHz\":110000000,\"DefaultHz\":50000000,\"StepHz\":25000,\"Mode\":\"NFM\",\"BandwidthHz\":200000}]");

        Assert.Single(parsed);
        Assert.Equal("Custom", parsed[0].RangeLabel);
        Assert.Equal(100_000_000, parsed[0].DefaultHz);
        Assert.Equal(25_000, parsed[0].BandwidthHz);
    }

    [Fact]
    public void Normalize_DuplicateNames_ReplacesEarlierBand()
    {
        var parsed = BandPlanStore.Parse(
            "[{\"Name\":\"Repeater\",\"StartHz\":145000000,\"EndHz\":146000000,\"StepHz\":12500,\"Mode\":\"NFM\"}," +
            "{\"Name\":\"repeater\",\"StartHz\":146000000,\"EndHz\":147000000,\"StepHz\":25000,\"Mode\":\"AM\"}]");

        Assert.Single(parsed);
        Assert.Equal("repeater", parsed[0].Name);
        Assert.Equal(146_000_000, parsed[0].StartHz);
        Assert.Equal(DemodMode.AM, parsed[0].Mode);
    }

    [Fact]
    public void Normalize_InvalidEntries_AreFiltered()
    {
        var parsed = BandPlanStore.Parse(
            "[{\"Name\":\"\",\"StartHz\":145000000,\"EndHz\":146000000,\"Mode\":\"NFM\"}," +
            "{\"Name\":\"Zero\",\"StartHz\":0,\"EndHz\":1000000,\"Mode\":\"AM\"}," +
            "{\"Name\":\"Equal\",\"StartHz\":145000000,\"EndHz\":145000000,\"Mode\":\"NFM\"}," +
            "{\"Name\":\"Good\",\"StartHz\":145000000,\"EndHz\":146000000,\"Mode\":\"NFM\"}]");

        Assert.Single(parsed);
        Assert.Equal("Good", parsed[0].Name);
    }

    [Fact]
    public void IsDefault_DetectsChanges()
    {
        var bands = BandPlanStore.CreateDefaults();
        Assert.True(BandPlanStore.IsDefault(bands));

        bands[1] = bands[1] with { StepHz = 12_500 };
        Assert.False(BandPlanStore.IsDefault(bands));
    }

    [Fact]
    public void FormatRangeLabel_UsesCompactMHz()
    {
        Assert.Equal("118 – 136 MHz", BandPlanStore.FormatRangeLabel(118_000_000, 136_000_000));
        Assert.Equal("446.00625 – 446.19375 MHz", BandPlanStore.FormatRangeLabel(446_006_250, 446_193_750));
    }

    [Fact]
    public void FormatStepHz_FormatsUnits()
    {
        Assert.Equal("12.5 kHz", BandPlanStore.FormatStepHz(12_500));
        Assert.Equal("1 MHz", BandPlanStore.FormatStepHz(1_000_000));
        Assert.Equal("100 Hz", BandPlanStore.FormatStepHz(100));
    }

    [Fact]
    public void NormalizeName_TruncatesToMaximumLength()
    {
        var name = new string('A', BandPlanStore.MaxNameLength + 10);
        Assert.Equal(BandPlanStore.MaxNameLength, BandPlanStore.NormalizeName(name).Length);
    }
}
