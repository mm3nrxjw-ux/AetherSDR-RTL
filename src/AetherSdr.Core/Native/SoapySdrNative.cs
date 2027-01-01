using System.Runtime.InteropServices;
using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Native;

/// <summary>
/// P/Invoke import file for the SoapySDR C API. Place SoapySDR.dll and the vendor
/// modules for the selected receiver next to AetherSDR.exe to enable these backends.
/// </summary>
public static class SoapySdrNative
{
    private const string Dll = "SoapySDR.dll";

    [StructLayout(LayoutKind.Sequential)]
    public struct SoapySDRKwargs
    {
        public nuint size;
        public IntPtr keys;
        public IntPtr vals;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SoapySDRRange
    {
        public double minimum;
        public double maximum;
        public double step;
    }

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDRDevice_enumerate(IntPtr args, out nuint length);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void SoapySDRDevice_freeList(IntPtr list, nuint length);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDRDevice_make(ref SoapySDRKwargs args);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern void SoapySDRDevice_unmake(IntPtr device);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int SoapySDRDevice_setSampleRate(IntPtr device, int direction, double rate);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern double SoapySDRDevice_getSampleRate(IntPtr device, int direction);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int SoapySDRDevice_setFrequency(IntPtr device, int direction, nuint channel, double frequency, IntPtr args);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern double SoapySDRDevice_getFrequency(IntPtr device, int direction, nuint channel);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int SoapySDRDevice_setGainMode(IntPtr device, int direction, nuint channel, byte automatic);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int SoapySDRDevice_setGain(IntPtr device, int direction, nuint channel, double gain);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern double SoapySDRDevice_getGain(IntPtr device, int direction, nuint channel);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern SoapySDRRange SoapySDRDevice_getGainRange(IntPtr device, int direction, nuint channel);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDRDevice_listGains(IntPtr device, int direction, nuint channel, out nuint length);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern int SoapySDRDevice_setGainElement(IntPtr device, int direction, nuint channel, string name, double value);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern double SoapySDRDevice_getGainElement(IntPtr device, int direction, nuint channel, string name);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern SoapySDRRange SoapySDRDevice_getGainElementRange(IntPtr device, int direction, nuint channel, string name);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int SoapySDRDevice_setFrequencyCorrection(IntPtr device, int direction, nuint channel, double ppm);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    public static extern int SoapySDRDevice_writeSetting(IntPtr device, string key, string value);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern IntPtr SoapySDRDevice_setupStream(
        IntPtr device,
        int direction,
        string format,
        IntPtr channels,
        nuint numChannels,
        IntPtr args);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int SoapySDRDevice_activateStream(IntPtr device, IntPtr stream, int flags, nuint numElems, long timeNs);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int SoapySDRDevice_deactivateStream(IntPtr device, IntPtr stream, int flags, long timeNs);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int SoapySDRDevice_closeStream(IntPtr device, IntPtr stream);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern int SoapySDRDevice_readStream(
        IntPtr device,
        IntPtr stream,
        IntPtr buffs,
        nuint numElems,
        out int flags,
        out long timeNs,
        long timeoutUs);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void SoapySDR_free(IntPtr ptr);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDRDevice_listClockSources(IntPtr device, out nuint length);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern int SoapySDRDevice_setClockSource(IntPtr device, string source);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDRDevice_getClockSource(IntPtr device);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDRDevice_listTimeSources(IntPtr device, out nuint length);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern int SoapySDRDevice_setTimeSource(IntPtr device, string source);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDRDevice_getTimeSource(IntPtr device);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDRDevice_listAntennas(IntPtr device, int direction, nuint channel, out nuint length);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern int SoapySDRDevice_setAntenna(IntPtr device, int direction, nuint channel, string name);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDRDevice_getAntenna(IntPtr device, int direction, nuint channel);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDRDevice_listSensors(IntPtr device, out nuint length);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern IntPtr SoapySDRDevice_readSensor(IntPtr device, string key);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDRDevice_listChannelSensors(IntPtr device, int direction, nuint channel, out nuint length);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern IntPtr SoapySDRDevice_readChannelSensor(IntPtr device, int direction, nuint channel, string key);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDRDevice_listGPIOBanks(IntPtr device, out nuint length);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern int SoapySDRDevice_writeGPIO(IntPtr device, string bank, uint value);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern int SoapySDRDevice_writeGPIODir(IntPtr device, string bank, uint dir);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern uint SoapySDRDevice_readGPIO(IntPtr device, string bank);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern uint SoapySDRDevice_readGPIODir(IntPtr device, string bank);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void SoapySDRStrings_clear(ref IntPtr elems, nuint length);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDR_listSearchPaths(out nuint length);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SoapySDR_listModules(out nuint length);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void SoapySDR_loadModules();

    public static IReadOnlyList<SdrDeviceInfo> GetDevices(string driverKey)
    {
        var entries = EnumerateRaw();
        var result = new List<SdrDeviceInfo>();
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var driver = GetValue(entry, "driver");
            if (!string.IsNullOrWhiteSpace(driverKey) &&
                !driver.Equals(driverKey, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var label = GetValue(entry, "label");
            var manufacturer = GetValue(entry, "manufacturer");
            var product = GetValue(entry, "product");
            var serial = GetValue(entry, "serial");
            var hardware = GetValue(entry, "hardware");
            var name = !string.IsNullOrWhiteSpace(label)
                ? label
                : !string.IsNullOrWhiteSpace(product)
                    ? product
                    : !string.IsNullOrWhiteSpace(hardware)
                        ? hardware
                        : !string.IsNullOrWhiteSpace(driver)
                            ? driver
                            : $"SoapySDR device {i}";

            result.Add(new SdrDeviceInfo(i, name, manufacturer, product, serial, driver));
        }

        return result;
    }

    public static IntPtr OpenDevice(int index)
    {
        var entries = EnumerateRaw();
        if (index < 0 || index >= entries.Count)
        {
            throw new InvalidOperationException($"SoapySDR device {index} was not found.");
        }

        var entry = entries[index];
        var keys = entry.Keys.ToArray();
        var values = entry.Values.ToArray();
        var count = keys.Length;
        var keyPtrs = new IntPtr[count];
        var valuePtrs = new IntPtr[count];
        var keysArray = Marshal.AllocHGlobal(IntPtr.Size * count);
        var valuesArray = Marshal.AllocHGlobal(IntPtr.Size * count);
        try
        {
            for (var i = 0; i < count; i++)
            {
                keyPtrs[i] = Marshal.StringToHGlobalAnsi(keys[i]);
                valuePtrs[i] = Marshal.StringToHGlobalAnsi(values[i]);
                Marshal.WriteIntPtr(keysArray, i * IntPtr.Size, keyPtrs[i]);
                Marshal.WriteIntPtr(valuesArray, i * IntPtr.Size, valuePtrs[i]);
            }

            var kwargs = new SoapySDRKwargs
            {
                size = (nuint)count,
                keys = keysArray,
                vals = valuesArray,
            };
            var device = SoapySDRDevice_make(ref kwargs);
            if (device == IntPtr.Zero)
            {
                throw new InvalidOperationException(
                    $"SoapySDR could not open device {index}. Check that the vendor module is installed and the device is not in use.");
            }

            return device;
        }
        finally
        {
            for (var i = 0; i < count; i++)
            {
                if (keyPtrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(keyPtrs[i]);
                if (valuePtrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(valuePtrs[i]);
            }

            Marshal.FreeHGlobal(keysArray);
            Marshal.FreeHGlobal(valuesArray);
        }
    }

    public static IntPtr SetupStream(
        IntPtr device,
        int direction,
        string format,
        IntPtr channels,
        nuint numChannels,
        IReadOnlyDictionary<string, string>? args)
    {
        if (args == null || args.Count == 0)
        {
            return SoapySDRDevice_setupStream(device, direction, format, channels, numChannels, IntPtr.Zero);
        }

        var entries = args
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Key))
            .ToArray();
        if (entries.Length == 0)
        {
            return SoapySDRDevice_setupStream(device, direction, format, channels, numChannels, IntPtr.Zero);
        }

        var count = entries.Length;
        var keyPtrs = new IntPtr[count];
        var valuePtrs = new IntPtr[count];
        var keysArray = Marshal.AllocHGlobal(IntPtr.Size * count);
        var valuesArray = Marshal.AllocHGlobal(IntPtr.Size * count);
        var kwargsPtr = Marshal.AllocHGlobal(Marshal.SizeOf<SoapySDRKwargs>());
        try
        {
            for (var i = 0; i < count; i++)
            {
                keyPtrs[i] = Marshal.StringToHGlobalAnsi(entries[i].Key.Trim());
                valuePtrs[i] = Marshal.StringToHGlobalAnsi((entries[i].Value ?? string.Empty).Trim());
                Marshal.WriteIntPtr(keysArray, i * IntPtr.Size, keyPtrs[i]);
                Marshal.WriteIntPtr(valuesArray, i * IntPtr.Size, valuePtrs[i]);
            }

            var kwargs = new SoapySDRKwargs
            {
                size = (nuint)count,
                keys = keysArray,
                vals = valuesArray,
            };
            Marshal.StructureToPtr(kwargs, kwargsPtr, false);
            return SoapySDRDevice_setupStream(device, direction, format, channels, numChannels, kwargsPtr);
        }
        finally
        {
            for (var i = 0; i < count; i++)
            {
                if (keyPtrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(keyPtrs[i]);
                if (valuePtrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(valuePtrs[i]);
            }

            Marshal.FreeHGlobal(keysArray);
            Marshal.FreeHGlobal(valuesArray);
            Marshal.FreeHGlobal(kwargsPtr);
        }
    }

    public static void FreeString(IntPtr ptr)
    {
        if (ptr == IntPtr.Zero) return;
        try
        {
            SoapySDR_free(ptr);
        }
        catch (EntryPointNotFoundException)
        {
            // Older SoapySDR builds may not export SoapySDR_free.
        }
    }

    public static IReadOnlyList<string> GetGainNames(IntPtr device, int direction, nuint channel)
    {
        if (device == IntPtr.Zero) return Array.Empty<string>();
        try
        {
            var list = SoapySDRDevice_listGains(device, direction, channel, out var length);
            return ReadStringList(ref list, length);
        }
        catch (EntryPointNotFoundException)
        {
            return Array.Empty<string>();
        }
    }

    public static double GetGainElement(IntPtr device, int direction, nuint channel, string name)
    {
        if (device == IntPtr.Zero || string.IsNullOrWhiteSpace(name)) return double.NaN;
        try
        {
            return SoapySDRDevice_getGainElement(device, direction, channel, name);
        }
        catch (EntryPointNotFoundException)
        {
            return double.NaN;
        }
    }

    public static int SetGainElement(IntPtr device, int direction, nuint channel, string name, double value)
    {
        if (device == IntPtr.Zero || string.IsNullOrWhiteSpace(name)) return -1;
        try
        {
            return SoapySDRDevice_setGainElement(device, direction, channel, name, value);
        }
        catch (EntryPointNotFoundException)
        {
            return -1;
        }
    }

    public static SoapySDRRange GetGainElementRange(IntPtr device, int direction, nuint channel, string name)
    {
        var invalid = new SoapySDRRange { minimum = double.NaN, maximum = double.NaN, step = 0.0 };
        if (device == IntPtr.Zero || string.IsNullOrWhiteSpace(name)) return invalid;
        try
        {
            return SoapySDRDevice_getGainElementRange(device, direction, channel, name);
        }
        catch (EntryPointNotFoundException)
        {
            return invalid;
        }
    }

    public static IReadOnlyList<string> GetClockSources(IntPtr device)
    {
        if (device == IntPtr.Zero) return Array.Empty<string>();
        try
        {
            var list = SoapySDRDevice_listClockSources(device, out var length);
            return ReadStringList(ref list, length);
        }
        catch (EntryPointNotFoundException)
        {
            return Array.Empty<string>();
        }
    }

    public static IReadOnlyList<string> GetTimeSources(IntPtr device)
    {
        if (device == IntPtr.Zero) return Array.Empty<string>();
        try
        {
            var list = SoapySDRDevice_listTimeSources(device, out var length);
            return ReadStringList(ref list, length);
        }
        catch (EntryPointNotFoundException)
        {
            return Array.Empty<string>();
        }
    }

    public static IReadOnlyList<string> GetAntennas(IntPtr device, int direction, nuint channel)
    {
        if (device == IntPtr.Zero) return Array.Empty<string>();
        try
        {
            var list = SoapySDRDevice_listAntennas(device, direction, channel, out var length);
            return ReadStringList(ref list, length);
        }
        catch (EntryPointNotFoundException)
        {
            return Array.Empty<string>();
        }
    }

    public static string GetAntenna(IntPtr device, int direction, nuint channel)
    {
        if (device == IntPtr.Zero) return string.Empty;
        try
        {
            var ptr = SoapySDRDevice_getAntenna(device, direction, channel);
            if (ptr == IntPtr.Zero) return string.Empty;
            var antenna = Marshal.PtrToStringAnsi(ptr) ?? string.Empty;
            FreeString(ptr);
            return antenna;
        }
        catch (EntryPointNotFoundException)
        {
            return string.Empty;
        }
    }

    public static int SetAntenna(IntPtr device, int direction, nuint channel, string name)
    {
        if (device == IntPtr.Zero || string.IsNullOrWhiteSpace(name)) return -1;
        try
        {
            return SoapySDRDevice_setAntenna(device, direction, channel, name);
        }
        catch (EntryPointNotFoundException)
        {
            return -1;
        }
    }

    public static IReadOnlyList<string> GetSensorNames(IntPtr device)
    {
        if (device == IntPtr.Zero) return Array.Empty<string>();
        try
        {
            var list = SoapySDRDevice_listSensors(device, out var length);
            return ReadStringList(ref list, length);
        }
        catch (EntryPointNotFoundException)
        {
            return Array.Empty<string>();
        }
    }

    public static IReadOnlyList<string> GetChannelSensorNames(IntPtr device, int direction, nuint channel)
    {
        if (device == IntPtr.Zero) return Array.Empty<string>();
        try
        {
            var list = SoapySDRDevice_listChannelSensors(device, direction, channel, out var length);
            return ReadStringList(ref list, length);
        }
        catch (EntryPointNotFoundException)
        {
            return Array.Empty<string>();
        }
    }

    public static IReadOnlyList<string> GetModuleSearchPaths()
    {
        try
        {
            var list = SoapySDR_listSearchPaths(out var length);
            return ReadStringList(ref list, length);
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            return Array.Empty<string>();
        }
    }

    public static IReadOnlyList<string> GetModules()
    {
        try
        {
            var list = SoapySDR_listModules(out var length);
            return ReadStringList(ref list, length);
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            return Array.Empty<string>();
        }
    }

    public static bool LoadModules(out string? error)
    {
        try
        {
            SoapySDR_loadModules();
            error = null;
            return true;
        }
        catch (EntryPointNotFoundException)
        {
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException)
        {
            error = ex.Message;
            return false;
        }
    }

    public static IReadOnlyList<string> GetGpioBanks(IntPtr device)
    {
        if (device == IntPtr.Zero) return Array.Empty<string>();
        try
        {
            var list = SoapySDRDevice_listGPIOBanks(device, out var length);
            return ReadStringList(ref list, length);
        }
        catch (EntryPointNotFoundException)
        {
            return Array.Empty<string>();
        }
    }

    public static int WriteGpioDirection(IntPtr device, string bank, uint dir)
    {
        if (device == IntPtr.Zero || string.IsNullOrWhiteSpace(bank)) return -1;
        try
        {
            return SoapySDRDevice_writeGPIODir(device, bank, dir);
        }
        catch (EntryPointNotFoundException)
        {
            return -1;
        }
    }

    public static int WriteGpio(IntPtr device, string bank, uint value)
    {
        if (device == IntPtr.Zero || string.IsNullOrWhiteSpace(bank)) return -1;
        try
        {
            return SoapySDRDevice_writeGPIO(device, bank, value);
        }
        catch (EntryPointNotFoundException)
        {
            return -1;
        }
    }

    public static uint ReadGpioDirection(IntPtr device, string bank)
    {
        if (device == IntPtr.Zero || string.IsNullOrWhiteSpace(bank)) return 0;
        try
        {
            return SoapySDRDevice_readGPIODir(device, bank);
        }
        catch (EntryPointNotFoundException)
        {
            return 0;
        }
    }

    public static uint ReadGpio(IntPtr device, string bank)
    {
        if (device == IntPtr.Zero || string.IsNullOrWhiteSpace(bank)) return 0;
        try
        {
            return SoapySDRDevice_readGPIO(device, bank);
        }
        catch (EntryPointNotFoundException)
        {
            return 0;
        }
    }

    public static string ReadSensor(IntPtr device, string key)
    {
        if (device == IntPtr.Zero || string.IsNullOrWhiteSpace(key)) return string.Empty;
        try
        {
            var ptr = SoapySDRDevice_readSensor(device, key);
            if (ptr == IntPtr.Zero) return string.Empty;
            var value = Marshal.PtrToStringAnsi(ptr) ?? string.Empty;
            FreeString(ptr);
            return value;
        }
        catch (EntryPointNotFoundException)
        {
            return string.Empty;
        }
    }

    public static string ReadChannelSensor(IntPtr device, int direction, nuint channel, string key)
    {
        if (device == IntPtr.Zero || string.IsNullOrWhiteSpace(key)) return string.Empty;
        try
        {
            var ptr = SoapySDRDevice_readChannelSensor(device, direction, channel, key);
            if (ptr == IntPtr.Zero) return string.Empty;
            var value = Marshal.PtrToStringAnsi(ptr) ?? string.Empty;
            FreeString(ptr);
            return value;
        }
        catch (EntryPointNotFoundException)
        {
            return string.Empty;
        }
    }

    private static IReadOnlyList<string> ReadStringList(ref IntPtr list, nuint length)
    {
        if (list == IntPtr.Zero || length == 0) return Array.Empty<string>();
        var result = new List<string>((int)length);
        try
        {
            for (nuint i = 0; i < length; i++)
            {
                var ptr = Marshal.ReadIntPtr(list, (int)i * IntPtr.Size);
                var value = Marshal.PtrToStringAnsi(ptr);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    result.Add(value);
                }
            }
        }
        finally
        {
            try
            {
                SoapySDRStrings_clear(ref list, length);
            }
            catch (EntryPointNotFoundException)
            {
                // Older SoapySDR builds may not export SoapySDRStrings_clear.
            }
        }

        return result;
    }

    public static string GetClockSource(IntPtr device)
    {
        if (device == IntPtr.Zero) return string.Empty;
        try
        {
            var ptr = SoapySDRDevice_getClockSource(device);
            if (ptr == IntPtr.Zero) return string.Empty;
            var source = Marshal.PtrToStringAnsi(ptr) ?? string.Empty;
            FreeString(ptr);
            return source;
        }
        catch (EntryPointNotFoundException)
        {
            return string.Empty;
        }
    }

    public static int SetClockSource(IntPtr device, string source)
    {
        if (device == IntPtr.Zero) return -1;
        try
        {
            return SoapySDRDevice_setClockSource(device, source);
        }
        catch (EntryPointNotFoundException)
        {
            return -1;
        }
    }

    public static string GetTimeSource(IntPtr device)
    {
        if (device == IntPtr.Zero) return string.Empty;
        try
        {
            var ptr = SoapySDRDevice_getTimeSource(device);
            if (ptr == IntPtr.Zero) return string.Empty;
            var source = Marshal.PtrToStringAnsi(ptr) ?? string.Empty;
            FreeString(ptr);
            return source;
        }
        catch (EntryPointNotFoundException)
        {
            return string.Empty;
        }
    }

    public static int SetTimeSource(IntPtr device, string source)
    {
        if (device == IntPtr.Zero) return -1;
        try
        {
            return SoapySDRDevice_setTimeSource(device, source);
        }
        catch (EntryPointNotFoundException)
        {
            return -1;
        }
    }

    private static List<Dictionary<string, string>> EnumerateRaw()
    {
        var result = new List<Dictionary<string, string>>();
        IntPtr list;
        nuint length;
        try
        {
            try
            {
                SoapySDR_loadModules();
            }
            catch (EntryPointNotFoundException)
            {
                // Older SoapySDR builds load modules automatically during enumerate.
            }

            list = SoapySDRDevice_enumerate(IntPtr.Zero, out length);
        }
        catch (DllNotFoundException)
        {
            throw new InvalidOperationException(
                "SoapySDR.dll was not found next to AetherSDR.exe. Install SoapySDR and the vendor module for the selected receiver to use this model.");
        }
        catch (BadImageFormatException)
        {
            throw new InvalidOperationException(
                "SoapySDR.dll is not a 64-bit Windows library. Replace it with the x64 build.");
        }

        if (list == IntPtr.Zero || length == 0) return result;

        try
        {
            var structSize = Marshal.SizeOf<SoapySDRKwargs>();
            for (nuint i = 0; i < length; i++)
            {
                var kwargs = Marshal.PtrToStructure<SoapySDRKwargs>(IntPtr.Add(list, (int)i * structSize));
                var entry = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var count = (int)kwargs.size;
                for (var j = 0; j < count; j++)
                {
                    var keyPtr = Marshal.ReadIntPtr(kwargs.keys, j * IntPtr.Size);
                    var valuePtr = Marshal.ReadIntPtr(kwargs.vals, j * IntPtr.Size);
                    var key = Marshal.PtrToStringAnsi(keyPtr);
                    var value = Marshal.PtrToStringAnsi(valuePtr);
                    if (!string.IsNullOrEmpty(key))
                    {
                        entry[key] = value ?? string.Empty;
                    }
                }

                result.Add(entry);
            }
        }
        finally
        {
            SoapySDRDevice_freeList(list, length);
        }

        return result;
    }

    private static string GetValue(Dictionary<string, string> entry, string key) =>
        entry.TryGetValue(key, out var value) ? value : string.Empty;
}
