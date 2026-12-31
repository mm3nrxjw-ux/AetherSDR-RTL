using System.Globalization;

namespace AetherSdr.Core.Receivers;

/// <summary>
/// One SoapySDR sensor readout. Channel is -1 for a global sensor or the RX channel index.
/// </summary>
public sealed record SdrSensor(string Name, string Value, int Channel = -1)
{
    public bool IsChannelSensor => Channel >= 0;

    public string Key => Channel >= 0 ? $"RX{Channel}:{Name}" : Name;
}

public static class SensorPolicy
{
    public const int MinRefreshIntervalMs = 500;

    public static bool IsTemperatureSensor(SdrSensor sensor) =>
        sensor.Name.Contains("temp", StringComparison.OrdinalIgnoreCase);

    public static bool IsRssiSensor(SdrSensor sensor) =>
        sensor.Name.Contains("rssi", StringComparison.OrdinalIgnoreCase);

    public static bool IsLockSensor(SdrSensor sensor) =>
        sensor.Name.Contains("lock", StringComparison.OrdinalIgnoreCase);

    public static string FormatName(SdrSensor sensor)
    {
        var label = FriendlyName(sensor.Name);
        return sensor.Channel >= 0 ? $"RX{sensor.Channel} {label}" : label;
    }

    public static string FormatValue(SdrSensor sensor)
    {
        var value = (sensor.Value ?? string.Empty).Trim();
        if (value.Length == 0) return "unavailable";

        var lower = value.ToLowerInvariant();
        if (IsLockSensor(sensor))
        {
            if (lower is "true" or "1" or "locked" or "lock" or "yes") return "Locked";
            if (lower is "false" or "0" or "unlocked" or "unlock" or "no") return "Unlocked";
            return value;
        }

        if (IsTemperatureSensor(sensor) &&
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var temperature))
        {
            return temperature.ToString("0.0", CultureInfo.InvariantCulture) + " °C";
        }

        if (lower == "true") return "On";
        if (lower == "false") return "Off";
        return value;
    }

    public static string FormatLine(SdrSensor sensor) =>
        $"{FormatName(sensor)}: {FormatValue(sensor)}";

    public static string FormatSummary(IReadOnlyList<SdrSensor> sensors) =>
        sensors.Count == 0 ? "none" : string.Join("; ", sensors.Select(FormatLine));

    public static string FormatUi(IReadOnlyList<SdrSensor> sensors) =>
        sensors.Count == 0 ? "none reported by this receiver." : string.Join(Environment.NewLine, sensors.Select(FormatLine));

    private static string FriendlyName(string name)
    {
        var normalized = (name ?? string.Empty).Replace('_', ' ').Replace('-', ' ').Trim();
        var lower = normalized.ToLowerInvariant();
        if (lower.Contains("temp")) return "Temperature";
        if (lower.Contains("rssi")) return "RSSI";
        if (lower.Contains("lo lock")) return "LO Lock";
        if (lower.Contains("gps lock")) return "GPS Lock";
        if (lower.Contains("lock")) return "Lock Status";
        if (lower.Contains("fan")) return "Fan";
        if (lower.Contains("voltage")) return "Voltage";
        if (lower.Contains("current")) return "Current";
        if (lower.Contains("power")) return "Power";
        if (lower.Contains("pps")) return "PPS";
        if (lower.Length == 0) return "Sensor";
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(lower);
    }
}
