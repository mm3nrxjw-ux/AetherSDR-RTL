using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Tests;

public class SensorPolicyTests
{
    [Fact]
    public void FormatName_MapsCommonSoapySensorNames()
    {
        Assert.Equal("Temperature", SensorPolicy.FormatName(new SdrSensor("temp", "42.5")));
        Assert.Equal("Temperature", SensorPolicy.FormatName(new SdrSensor("board_temperature", "40")));
        Assert.Equal("RSSI", SensorPolicy.FormatName(new SdrSensor("rssi", "-45.2")));
        Assert.Equal("LO Lock", SensorPolicy.FormatName(new SdrSensor("lo_locked", "true")));
        Assert.Equal("GPS Lock", SensorPolicy.FormatName(new SdrSensor("gps_locked", "false")));
        Assert.Equal("Lock Status", SensorPolicy.FormatName(new SdrSensor("ref_lock", "true")));
        Assert.Equal("Fan", SensorPolicy.FormatName(new SdrSensor("fan_rpm", "1800")));
        Assert.Equal("Voltage", SensorPolicy.FormatName(new SdrSensor("supply_voltage", "5.0")));
        Assert.Equal("RX0 RSSI", SensorPolicy.FormatName(new SdrSensor("rssi", "-60", 0)));
        Assert.Equal("Sensor", SensorPolicy.FormatName(new SdrSensor("", "x")));
    }

    [Fact]
    public void FormatValue_FormatsLockBooleanAndTemperatureValues()
    {
        Assert.Equal("Locked", SensorPolicy.FormatValue(new SdrSensor("lo_locked", "true")));
        Assert.Equal("Locked", SensorPolicy.FormatValue(new SdrSensor("lo_locked", "1")));
        Assert.Equal("Unlocked", SensorPolicy.FormatValue(new SdrSensor("lo_locked", "false")));
        Assert.Equal("Unlocked", SensorPolicy.FormatValue(new SdrSensor("lo_locked", "0")));
        Assert.Equal("Locked", SensorPolicy.FormatValue(new SdrSensor("gps_locked", "locked")));
        Assert.Equal("Unlocked", SensorPolicy.FormatValue(new SdrSensor("gps_locked", "unlocked")));
        Assert.Equal("42.5 °C", SensorPolicy.FormatValue(new SdrSensor("temp", "42.5")));
        Assert.Equal("40.0 °C", SensorPolicy.FormatValue(new SdrSensor("temp", " 40 ")));
        Assert.Equal("-45.2", SensorPolicy.FormatValue(new SdrSensor("rssi", "-45.2")));
        Assert.Equal("On", SensorPolicy.FormatValue(new SdrSensor("bias_tee", "true")));
        Assert.Equal("Off", SensorPolicy.FormatValue(new SdrSensor("bias_tee", "false")));
        Assert.Equal("unavailable", SensorPolicy.FormatValue(new SdrSensor("temp", "")));
        Assert.Equal("unavailable", SensorPolicy.FormatValue(new SdrSensor("temp", "   ")));
    }

    [Fact]
    public void FormatLineAndSummary_IncludeNamesAndValues()
    {
        var sensors = new[]
        {
            new SdrSensor("temp", "42.5"),
            new SdrSensor("rssi", "-45.2"),
            new SdrSensor("lo_locked", "true"),
            new SdrSensor("rssi", "-61", 0),
        };

        Assert.Equal("Temperature: 42.5 °C", SensorPolicy.FormatLine(sensors[0]));
        Assert.Equal("RSSI: -45.2", SensorPolicy.FormatLine(sensors[1]));
        Assert.Equal("LO Lock: Locked", SensorPolicy.FormatLine(sensors[2]));
        Assert.Equal("RX0 RSSI: -61", SensorPolicy.FormatLine(sensors[3]));
        Assert.Equal(
            "Temperature: 42.5 °C; RSSI: -45.2; LO Lock: Locked; RX0 RSSI: -61",
            SensorPolicy.FormatSummary(sensors));
        Assert.Equal("none", SensorPolicy.FormatSummary(Array.Empty<SdrSensor>()));
        Assert.Equal(
            "Temperature: 42.5 °C" + Environment.NewLine + "RSSI: -45.2" + Environment.NewLine + "LO Lock: Locked" + Environment.NewLine + "RX0 RSSI: -61",
            SensorPolicy.FormatUi(sensors));
        Assert.Equal("none reported by this receiver.", SensorPolicy.FormatUi(Array.Empty<SdrSensor>()));
    }

    [Fact]
    public void SensorRecord_ExposesGlobalAndChannelKeys()
    {
        var global = new SdrSensor("temp", "42");
        var channel = new SdrSensor("rssi", "-60", 0);
        Assert.False(global.IsChannelSensor);
        Assert.Equal("temp", global.Key);
        Assert.True(channel.IsChannelSensor);
        Assert.Equal("RX0:rssi", channel.Key);
        Assert.True(SensorPolicy.IsTemperatureSensor(global));
        Assert.True(SensorPolicy.IsRssiSensor(channel));
        Assert.True(SensorPolicy.IsLockSensor(new SdrSensor("lo_locked", "true")));
    }
}
