using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Tests;

public class DeviceSerialPinPolicyTests
{
    private static SdrDeviceInfo Device(int index, string serial) =>
        new(index, $"RTL-SDR {index}", "Generic", "RTL2832U", serial, "rtlsdr");

    [Fact]
    public void NormalizeSerial_TrimsAndHandlesNull()
    {
        Assert.Equal(string.Empty, DeviceSerialPinPolicy.NormalizeSerial(null));
        Assert.Equal(string.Empty, DeviceSerialPinPolicy.NormalizeSerial("   "));
        Assert.Equal("00000001", DeviceSerialPinPolicy.NormalizeSerial(" 00000001 "));
    }

    [Fact]
    public void ResolveIndex_NoPin_ClampsPreferredIndex()
    {
        var devices = new[] { Device(0, "A"), Device(1, "B"), Device(2, "C") };

        Assert.Equal(0, DeviceSerialPinPolicy.ResolveIndex(devices, -5, null, out var missingLow));
        Assert.False(missingLow);
        Assert.Equal(2, DeviceSerialPinPolicy.ResolveIndex(devices, 99, string.Empty, out var missingHigh));
        Assert.False(missingHigh);
        Assert.Equal(1, DeviceSerialPinPolicy.ResolveIndex(devices, 1, "  ", out var missingBlank));
        Assert.False(missingBlank);
    }

    [Fact]
    public void ResolveIndex_PinnedSerial_OverridesPreferredIndex()
    {
        var devices = new[] { Device(0, "00000001"), Device(1, "00000002"), Device(2, "00000003") };

        Assert.Equal(1, DeviceSerialPinPolicy.ResolveIndex(devices, 2, "00000002", out var missing));
        Assert.False(missing);
    }

    [Fact]
    public void ResolveIndex_PinnedSerial_IgnoresCaseAndWhitespace()
    {
        var devices = new[] { Device(0, "ABC123"), Device(1, "abc124") };

        Assert.Equal(1, DeviceSerialPinPolicy.ResolveIndex(devices, 0, "  ABC124 ", out var missing));
        Assert.False(missing);
    }

    [Fact]
    public void ResolveIndex_PinnedSerialMissing_ReturnsMinusOne()
    {
        var devices = new[] { Device(0, "00000001"), Device(1, "00000002") };

        Assert.Equal(-1, DeviceSerialPinPolicy.ResolveIndex(devices, 1, "MISSING", out var missing));
        Assert.True(missing);
    }

    [Fact]
    public void ResolveIndex_EmptyDeviceList_ReturnsMinusOne()
    {
        Assert.Equal(-1, DeviceSerialPinPolicy.ResolveIndex(Array.Empty<SdrDeviceInfo>(), 0, null, out var missing));
        Assert.False(missing);
        Assert.Equal(-1, DeviceSerialPinPolicy.ResolveIndex(Array.Empty<SdrDeviceInfo>(), 0, "00000001", out var missingPin));
        Assert.True(missingPin);
    }

    [Fact]
    public void FindBySerial_MatchesPinnedDeviceAndSkipsBlankSerials()
    {
        var devices = new[] { Device(0, ""), Device(1, "00000002"), Device(2, "00000002") };

        Assert.Null(DeviceSerialPinPolicy.FindBySerial(devices, ""));
        Assert.Null(DeviceSerialPinPolicy.FindBySerial(devices, "   "));
        Assert.Null(DeviceSerialPinPolicy.FindBySerial(devices, "00000001"));
        var match = DeviceSerialPinPolicy.FindBySerial(devices, " 00000002 ");
        Assert.NotNull(match);
        Assert.Equal(1, match.Index);
    }
}
