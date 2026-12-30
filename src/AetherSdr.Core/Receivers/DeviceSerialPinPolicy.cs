namespace AetherSdr.Core.Receivers;

public static class DeviceSerialPinPolicy
{
    public static string NormalizeSerial(string? serial) => serial?.Trim() ?? string.Empty;

    public static SdrDeviceInfo? FindBySerial(IReadOnlyList<SdrDeviceInfo> devices, string? serial)
    {
        var normalized = NormalizeSerial(serial);
        if (normalized.Length == 0) return null;
        for (var i = 0; i < devices.Count; i++)
        {
            if (string.Equals(NormalizeSerial(devices[i].Serial), normalized, StringComparison.OrdinalIgnoreCase))
            {
                return devices[i];
            }
        }

        return null;
    }

    public static int ResolveIndex(
        IReadOnlyList<SdrDeviceInfo> devices,
        int preferredIndex,
        string? pinnedSerial,
        out bool pinMissing)
    {
        pinMissing = false;
        var normalized = NormalizeSerial(pinnedSerial);
        if (normalized.Length > 0)
        {
            for (var i = 0; i < devices.Count; i++)
            {
                if (string.Equals(NormalizeSerial(devices[i].Serial), normalized, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            pinMissing = true;
            return -1;
        }

        if (devices.Count == 0) return -1;
        return Math.Clamp(preferredIndex, 0, devices.Count - 1);
    }
}
