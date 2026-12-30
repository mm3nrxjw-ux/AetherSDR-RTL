using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Interop;

internal static class DpiAwareness
{
    private static readonly IntPtr UnawareContext = new(-1);
    private static readonly IntPtr SystemContext = new(-2);
    private static readonly IntPtr PerMonitorContext = new(-3);
    private static readonly IntPtr PerMonitorV2Context = new(-4);
    private static DpiAwarenessMode? _activeMode;

    [ModuleInitializer]
    internal static void Initialize()
    {
        try
        {
            var requested = LoadConfiguredMode();
            Apply(requested);
            _activeMode = DetectActiveMode() ?? requested;
        }
        catch
        {
            // Leave the process default if settings cannot be read or the API is unavailable.
        }
    }

    public static DpiAwarenessMode ActiveMode => _activeMode ?? DetectActiveMode() ?? DpiAwarenessMode.System;

    public static DpiAwarenessMode GetWindowMode(IntPtr windowHandle)
    {
        if (windowHandle == IntPtr.Zero) return ActiveMode;
        try
        {
            return DescribeContext(GetWindowDpiAwarenessContext(windowHandle)) ?? ActiveMode;
        }
        catch
        {
            return ActiveMode;
        }
    }

    private static DpiAwarenessMode? DetectActiveMode()
    {
        try
        {
            var detected = DescribeContext(GetThreadDpiAwarenessContext());
            if (detected.HasValue) return detected;
        }
        catch
        {
            // Fall back to the shcore process query on older Windows versions.
        }

        try
        {
            var hr = GetProcessDpiAwareness(GetCurrentProcess(), out var awareness);
            if (hr == 0)
            {
                return awareness switch
                {
                    2 => DpiAwarenessMode.PerMonitor,
                    1 => DpiAwarenessMode.System,
                    _ => DpiAwarenessMode.Unaware,
                };
            }
        }
        catch
        {
            // No DPI API available.
        }

        return null;
    }

    private static DpiAwarenessMode? DescribeContext(IntPtr context)
    {
        if (AreDpiAwarenessContextsEqual(context, PerMonitorV2Context)) return DpiAwarenessMode.PerMonitorV2;
        if (AreDpiAwarenessContextsEqual(context, PerMonitorContext)) return DpiAwarenessMode.PerMonitor;
        if (AreDpiAwarenessContextsEqual(context, SystemContext)) return DpiAwarenessMode.System;
        if (AreDpiAwarenessContextsEqual(context, UnawareContext)) return DpiAwarenessMode.Unaware;
        return null;
    }

    public static string DisplayName(DpiAwarenessMode mode) => mode switch
    {
        DpiAwarenessMode.PerMonitor => "Per-monitor",
        DpiAwarenessMode.System => "System DPI",
        DpiAwarenessMode.Unaware => "Windows scaling (unaware)",
        _ => "Per-monitor v2 (recommended)",
    };

    private static DpiAwarenessMode LoadConfiguredMode()
    {
        var settings = SettingsStore.Load();
        var config = ConfigFile.FindExisting();
        if (config != null && ConfigFile.TryLoad(config, out var configured))
        {
            settings = configured;
        }

        return settings.DpiAwareness;
    }

    private static void Apply(DpiAwarenessMode mode)
    {
        var context = mode switch
        {
            DpiAwarenessMode.PerMonitor => PerMonitorContext,
            DpiAwarenessMode.System => SystemContext,
            DpiAwarenessMode.Unaware => UnawareContext,
            _ => PerMonitorV2Context,
        };

        try
        {
            if (SetProcessDpiAwarenessContext(context)) return;
        }
        catch
        {
            // SetProcessDpiAwarenessContext requires Windows 10 1703 or later.
        }

        try
        {
            var awareness = mode switch
            {
                DpiAwarenessMode.PerMonitor or DpiAwarenessMode.PerMonitorV2 => 2,
                DpiAwarenessMode.System => 1,
                _ => 0,
            };
            if (SetProcessDpiAwareness(awareness) == 0) return;
        }
        catch
        {
            // shcore.dll is available on Windows 8.1 and later.
        }

        try
        {
            if (mode != DpiAwarenessMode.Unaware) SetProcessDPIAware();
        }
        catch
        {
            // Leave the process default if no DPI API is available.
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    [DllImport("user32.dll")]
    private static extern IntPtr GetThreadDpiAwarenessContext();

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr windowHandle);

    [DllImport("user32.dll")]
    private static extern bool AreDpiAwarenessContextsEqual(IntPtr first, IntPtr second);

    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    [DllImport("shcore.dll")]
    private static extern int SetProcessDpiAwareness(int awareness);

    [DllImport("shcore.dll")]
    private static extern int GetProcessDpiAwareness(IntPtr process, out int awareness);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();
}
