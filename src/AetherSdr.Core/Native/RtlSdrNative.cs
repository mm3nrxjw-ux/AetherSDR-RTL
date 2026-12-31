using System.Runtime.InteropServices;
using System.Text;

namespace AetherSdr.Core.Native;

public sealed record RtlSdrDeviceInfo(
    int Index,
    string Name,
    string Manufacturer,
    string Product,
    string Serial)
{
    public string DisplayName => string.IsNullOrWhiteSpace(Serial)
        ? Name
        : $"{Name} · {Serial}";

    public override string ToString() => DisplayName;
}

public static class RtlSdrNative
{
    private const string Dll = "librtlsdr.dll";

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public unsafe delegate void ReadAsyncCallback(byte* buffer, uint length, IntPtr context);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern uint rtlsdr_get_device_count();

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr rtlsdr_get_device_name(uint index);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern int rtlsdr_get_device_usb_strings(
        uint index,
        StringBuilder manufacturer,
        StringBuilder product,
        StringBuilder serial);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_open(out IntPtr dev, uint index);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_close(IntPtr dev);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_set_sample_rate(IntPtr dev, uint rate);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern uint rtlsdr_get_sample_rate(IntPtr dev);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_set_center_freq(IntPtr dev, uint freq);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_set_tuner_bandwidth(IntPtr dev, uint bw);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern uint rtlsdr_get_center_freq(IntPtr dev);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_set_tuner_gain_mode(IntPtr dev, int manual);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_set_tuner_gain(IntPtr dev, int gain);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_get_tuner_gain(IntPtr dev);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_get_tuner_gains(IntPtr dev, [In, Out] int[]? gains);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_get_tuner_type(IntPtr dev);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_set_agc_mode(IntPtr dev, int on);

    [DllImport(Dll, EntryPoint = "rtlsdr_set_i2c_repeater", CallingConvention = CallingConvention.Cdecl)]
    private static extern void rtlsdr_set_i2c_repeater(IntPtr dev, int on);

    [DllImport(Dll, EntryPoint = "rtlsdr_i2c_write_reg", CallingConvention = CallingConvention.Cdecl)]
    private static extern int rtlsdr_i2c_write_reg(IntPtr dev, byte i2cAddr, byte reg, byte val);

    public static bool TryWriteI2cRegisters(IntPtr dev, byte i2cAddr, (byte Reg, byte Value)[] registers)
    {
        if (dev == IntPtr.Zero) return false;
        try
        {
            rtlsdr_set_i2c_repeater(dev, 1);
            try
            {
                foreach (var (reg, value) in registers)
                {
                    if (rtlsdr_i2c_write_reg(dev, i2cAddr, reg, value) < 0) return false;
                }

                return true;
            }
            finally
            {
                rtlsdr_set_i2c_repeater(dev, 0);
            }
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern ushort rtlsdr_demod_read_reg(IntPtr dev, byte page, ushort addr, byte len);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_demod_write_reg(IntPtr dev, byte page, ushort addr, ushort val, byte len);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_set_freq_correction(IntPtr dev, int ppm);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int rtlsdr_set_bias_tee(IntPtr dev, int on);

    public static bool TrySetBiasTee(IntPtr dev, bool enabled)
    {
        try
        {
            return rtlsdr_set_bias_tee(dev, enabled ? 1 : 0) == 0;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int rtlsdr_set_direct_sampling(IntPtr dev, int mode);

    public static bool TrySetDirectSampling(IntPtr dev, int mode)
    {
        try
        {
            return rtlsdr_set_direct_sampling(dev, mode) == 0;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_reset_buffer(IntPtr dev);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_read_async(
        IntPtr dev,
        ReadAsyncCallback callback,
        IntPtr context,
        uint bufferCount,
        uint bufferLength);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_cancel_async(IntPtr dev);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int rtlsdr_read_sync(IntPtr dev, byte[] buffer, int length, out int read);

    public static IReadOnlyList<RtlSdrDeviceInfo> GetDevices()
    {
        var result = new List<RtlSdrDeviceInfo>();
        uint count;
        try
        {
            count = rtlsdr_get_device_count();
        }
        catch (DllNotFoundException)
        {
            throw new InvalidOperationException(
                "librtlsdr.dll was not found next to AetherSDR.exe. Reinstall the application folder.");
        }
        catch (BadImageFormatException)
        {
            throw new InvalidOperationException(
                "librtlsdr.dll is not a 64-bit Windows library. Replace it with the x64 build.");
        }

        for (uint i = 0; i < count; i++)
        {
            var name = Marshal.PtrToStringAnsi(rtlsdr_get_device_name(i)) ?? $"RTL-SDR #{i}";
            var manufacturer = new StringBuilder(256);
            var product = new StringBuilder(256);
            var serial = new StringBuilder(256);
            if (rtlsdr_get_device_usb_strings(i, manufacturer, product, serial) != 0)
            {
                manufacturer.Clear();
                product.Clear();
                serial.Clear();
            }

            result.Add(new RtlSdrDeviceInfo(
                (int)i,
                name,
                manufacturer.ToString(),
                product.ToString(),
                serial.ToString()));
        }

        return result;
    }

    public static bool TryGetDeviceUsbStrings(uint index, out string manufacturer, out string product)
    {
        manufacturer = string.Empty;
        product = string.Empty;
        try
        {
            var manufacturerBuilder = new StringBuilder(256);
            var productBuilder = new StringBuilder(256);
            var serialBuilder = new StringBuilder(256);
            if (rtlsdr_get_device_usb_strings(index, manufacturerBuilder, productBuilder, serialBuilder) != 0)
            {
                return false;
            }

            manufacturer = manufacturerBuilder.ToString();
            product = productBuilder.ToString();
            return true;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return false;
        }
    }

    public static string GetTunerName(int tunerType) => tunerType switch
    {
        1 => "Elonics E4000",
        2 => "Fitipower FC0012",
        3 => "Fitipower FC0013",
        4 => "FCI FC2580",
        5 => "Rafael Micro R820T",
        6 => "Rafael Micro R828D",
        _ => "Unknown tuner",
    };
}
