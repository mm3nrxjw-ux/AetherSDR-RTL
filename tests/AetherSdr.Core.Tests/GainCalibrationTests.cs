using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class GainCalibrationTests
{
    [Fact]
    public void SerializeAndParse_RoundTripsCorrections()
    {
        var corrections = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            ["FM Broadcast"] = 2.5,
            ["2m Ham"] = -3.4,
            ["70cm Ham"] = 0.04,
            ["Airband"] = 0,
        };

        var text = GainCalibrationStore.Serialize(corrections);
        var parsed = GainCalibrationStore.Parse(text);

        Assert.Contains("FM Broadcast", text);
        Assert.Contains("2m Ham", text);
        Assert.DoesNotContain("70cm Ham", text);
        Assert.DoesNotContain("Airband", text);
        Assert.Equal(2, parsed.Count);
        Assert.Equal(2.5, parsed["FM Broadcast"]);
        Assert.Equal(-3.4, parsed["2m Ham"]);
        Assert.Equal(2.5, GainCalibrationStore.GetCorrection(parsed, "FM Broadcast"));
        Assert.Equal(0, GainCalibrationStore.GetCorrection(parsed, "Weather"));
    }

    [Fact]
    public void Parse_InvalidOrEmpty_ReturnsEmptyTable()
    {
        Assert.Empty(GainCalibrationStore.Parse(null));
        Assert.Empty(GainCalibrationStore.Parse("   "));
        Assert.Empty(GainCalibrationStore.Parse("not json"));
        Assert.Empty(GainCalibrationStore.Parse("[]"));
        Assert.Empty(GainCalibrationStore.Serialize(new Dictionary<string, double>()));
    }

    [Fact]
    public void Serialize_NormalizesNamesDuplicatesAndClamps()
    {
        var corrections = new Dictionary<string, double>
        {
            ["  My   Band  "] = 40,
            ["my band"] = -2,
            ["   "] = 5,
            ["Noise"] = double.NaN,
            ["Infinite"] = double.PositiveInfinity,
        };

        var parsed = GainCalibrationStore.Parse(GainCalibrationStore.Serialize(corrections));

        Assert.Single(parsed);
        Assert.Equal(-2, parsed["my band"]);
    }

    [Fact]
    public void Parse_ClampsOutOfRangeAndSkipsZeroAndEmpty()
    {
        var parsed = GainCalibrationStore.Parse(
            "{\"2m Ham\":99,\"Airband\":-200,\"Weather\":0,\"\":4,\"12m Ham\":-4.25}");

        Assert.Equal(3, parsed.Count);
        Assert.Equal(GainCalibrationStore.MaxCorrectionDb, parsed["2m Ham"]);
        Assert.Equal(GainCalibrationStore.MinCorrectionDb, parsed["Airband"]);
        Assert.Equal(-4.3, parsed["12m Ham"]);
        Assert.False(parsed.ContainsKey("Weather"));
        Assert.False(parsed.ContainsKey(string.Empty));
    }

    [Fact]
    public void GetCorrection_NormalizesBandNameAndValue()
    {
        var corrections = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            ["2m Ham"] = -4.25,
        };

        Assert.Equal(-4.3, GainCalibrationStore.GetCorrection(corrections, "  2m   Ham  "));
        Assert.Equal(0, GainCalibrationStore.GetCorrection(corrections, null));
        Assert.Equal(0, GainCalibrationStore.GetCorrection(corrections, "Unknown"));
        Assert.Equal(0, GainCalibrationStore.NormalizeCorrectionDb(double.NaN));
        Assert.Equal(30, GainCalibrationStore.NormalizeCorrectionDb(100));
        Assert.Equal(-100, GainCalibrationStore.NormalizeCorrectionDb(-500));
    }
}
