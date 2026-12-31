using AetherSdr.Core.Engine;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class SignalCalibrationAndFrequencyTests
{
    [Fact]
    public void SignalScale_DynamicS9Reference_ShiftsSUnitsAndMeter()
    {
        Assert.Equal(-73.0, SignalScale.S9Dbfs);
        Assert.Equal(-97.0, SignalScale.S1DbfsFor(SignalScale.S9Dbfs));
        Assert.Equal(-13.0, SignalScale.S9Plus60DbfsFor(SignalScale.S9Dbfs));
        Assert.Equal("S9", SignalScale.FormatSPoints(-73.0, -73.0));
        Assert.Equal("S9", SignalScale.FormatSPoints(-63.0, -63.0));
        Assert.Equal("S9+3", SignalScale.FormatSPoints(-60.0, -63.0));
        Assert.Equal("S9+60", SignalScale.FormatSPoints(-3.0, -63.0));
        Assert.Equal("S0", SignalScale.FormatSPoints(-100.0, -63.0));
        Assert.Equal("S1", SignalScale.FormatSPoints(-87.0, -63.0));
        Assert.Equal(0.0, SignalScale.NormalizeSPoints(-87.0, -63.0), 6);
        Assert.Equal(1.0, SignalScale.NormalizeSPoints(-3.0, -63.0), 6);
        Assert.Equal(24.0 / 84.0, SignalScale.NormalizeSPoints(-63.0, -63.0), 6);
        Assert.Equal(SignalScale.FormatSPoints(-73.0), SignalScale.FormatSPoints(-73.0, double.NaN));
    }

    [Fact]
    public void SignalScale_DbmConversionOffset_NormalizesAndFormats()
    {
        Assert.Equal(0.0, SignalScale.DefaultDbmOffsetDb);
        Assert.Equal(0.0, SignalScale.NormalizeDbmOffset(double.NaN));
        Assert.Equal(-150.0, SignalScale.NormalizeDbmOffset(-999));
        Assert.Equal(150.0, SignalScale.NormalizeDbmOffset(999));
        Assert.Equal(107.3, SignalScale.NormalizeDbmOffset(107.26));
        Assert.Equal("-73.0 dBm", SignalScale.FormatDbm(-73.0, 0));
        Assert.Equal("34.0 dBm", SignalScale.FormatDbm(-73.0, 107));
        Assert.Equal("-123.0 dBm", SignalScale.FormatDbm(-73.0, -50));
    }

    [Fact]
    public void SignalScale_AntennaOffset_NormalizesAndFormats()
    {
        Assert.Equal(0.0, SignalScale.DefaultAntennaOffsetDb);
        Assert.Equal(0.0, SignalScale.NormalizeAntennaOffset(double.PositiveInfinity));
        Assert.Equal(-60.0, SignalScale.NormalizeAntennaOffset(-100));
        Assert.Equal(60.0, SignalScale.NormalizeAntennaOffset(100));
        Assert.Equal(3.5, SignalScale.NormalizeAntennaOffset(3.46));
        Assert.Equal("+0.0 dB", SignalScale.FormatSignedOffsetDb(0));
        Assert.Equal("+2.5 dB", SignalScale.FormatSignedOffsetDb(2.5));
        Assert.Equal("-4.0 dB", SignalScale.FormatSignedOffsetDb(-4));
    }

    [Fact]
    public void S9CalibrationStore_RoundTripsNormalizesAndClamps()
    {
        var offsets = new Dictionary<string, double>
        {
            ["  Receiver   Profile  "] = 2.5,
            ["FM Broadcast"] = -1.25,
            ["Zero Band"] = 0.0,
            ["Too High"] = 500,
            ["Too Low"] = -500,
        };
        var text = S9CalibrationStore.Serialize(offsets);
        var parsed = S9CalibrationStore.Parse(text);
        Assert.Equal(4, parsed.Count);
        Assert.False(parsed.ContainsKey("Zero Band"));
        Assert.Equal(2.5, parsed["Receiver Profile"]);
        Assert.Equal(-1.3, parsed["FM Broadcast"]);
        Assert.Equal(S9CalibrationStore.MaxOffsetDb, parsed["Too High"]);
        Assert.Equal(S9CalibrationStore.MinOffsetDb, parsed["Too Low"]);
        Assert.Equal(2.5, S9CalibrationStore.GetOffset(parsed, "  Receiver   Profile "));
        Assert.Equal(0, S9CalibrationStore.GetOffset(parsed, "Missing"));
        Assert.Equal(0, S9CalibrationStore.GetOffset(parsed, null));
        Assert.Equal(0, S9CalibrationStore.NormalizeOffsetDb(double.NaN));
        Assert.Empty(S9CalibrationStore.Parse(null));
        Assert.Empty(S9CalibrationStore.Parse("   "));
        Assert.Empty(S9CalibrationStore.Parse("not json"));
        Assert.Empty(S9CalibrationStore.Serialize(new Dictionary<string, double>()));
    }

    [Fact]
    public void FrequencyCalibrationStore_RoundTripsNormalizesAndClamps()
    {
        var offsets = new Dictionary<string, double>
        {
            ["  HF   Ham  "] = 900.4,
            ["FM Broadcast"] = -1250,
            ["Zero Band"] = 0.0,
            ["Too High"] = 500_000,
            ["Too Low"] = -500_000,
        };
        var text = FrequencyCalibrationStore.Serialize(offsets);
        var parsed = FrequencyCalibrationStore.Parse(text);
        Assert.Equal(4, parsed.Count);
        Assert.False(parsed.ContainsKey("Zero Band"));
        Assert.Equal(900, parsed["HF Ham"]);
        Assert.Equal(-1250, parsed["FM Broadcast"]);
        Assert.Equal(FrequencyCalibrationStore.MaxOffsetHz, parsed["Too High"]);
        Assert.Equal(FrequencyCalibrationStore.MinOffsetHz, parsed["Too Low"]);
        Assert.Equal(900, FrequencyCalibrationStore.GetOffset(parsed, "  HF   Ham "));
        Assert.Equal(0, FrequencyCalibrationStore.GetOffset(parsed, "Missing"));
        Assert.Equal(0, FrequencyCalibrationStore.GetOffset(parsed, null));
        Assert.Equal(0, FrequencyCalibrationStore.NormalizeOffsetHz(double.NaN));
        Assert.Equal("0 Hz", FrequencyCalibrationStore.FormatOffsetHz(0));
        Assert.Equal("+900 Hz", FrequencyCalibrationStore.FormatOffsetHz(900));
        Assert.Equal("-450 Hz", FrequencyCalibrationStore.FormatOffsetHz(-450));
        Assert.Empty(FrequencyCalibrationStore.Parse(null));
        Assert.Empty(FrequencyCalibrationStore.Parse("   "));
        Assert.Empty(FrequencyCalibrationStore.Parse("not json"));
        Assert.Empty(FrequencyCalibrationStore.Serialize(new Dictionary<string, double>()));
    }

    [Fact]
    public void IniSettings_RoundTripsSignalCalibrationAndFrequencyCalibration()
    {
        var settings = new AppSettings
        {
            SignalScaleDbm = true,
            SignalDbmOffsetDb = 107.3,
            AntennaOffsetDb = -2.5,
            S9ReceiverOffsets = "{\"Receiver Profile\":2.5}",
            S9BandOffsets = "{\"FM Broadcast\":-1.3}",
            FrequencyCalibrationTable = "{\"FM Broadcast\":900}",
        };
        var ini = IniSettings.Write(settings);
        Assert.Contains("SignalScaleDbm=true", ini);
        Assert.Contains("SignalDbmOffsetDb=107.3", ini);
        Assert.Contains("AntennaOffsetDb=-2.5", ini);
        Assert.Contains("S9ReceiverOffsets={\"Receiver Profile\":2.5}", ini);
        Assert.Contains("S9BandOffsets={\"FM Broadcast\":-1.3}", ini);
        Assert.Contains("FrequencyCalibrationTable={\"FM Broadcast\":900}", ini);
        var loaded = IniSettings.Parse(ini);
        Assert.True(loaded.SignalScaleDbm);
        Assert.Equal(107.3, loaded.SignalDbmOffsetDb);
        Assert.Equal(-2.5, loaded.AntennaOffsetDb);
        Assert.Equal(settings.S9ReceiverOffsets, loaded.S9ReceiverOffsets);
        Assert.Equal(settings.S9BandOffsets, loaded.S9BandOffsets);
        Assert.Equal(settings.FrequencyCalibrationTable, loaded.FrequencyCalibrationTable);
    }
}
