using System.Runtime.InteropServices;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Interop;

internal readonly record struct PixelRect(int Left, int Top, int Width, int Height)
{
    public int Right => Left + Width;
    public int Bottom => Top + Height;
}

internal readonly record struct MonitorInfo(string DeviceId, PixelRect MonitorBounds, PixelRect WorkArea, bool IsPrimary);

internal static class MonitorLayoutInterop
{
    private const uint MonitorDefaultToNearest = 2;
    private const int ShowMaximized = 3;
    private const int ShowMinimized = 2;
    private const int ShowMinNoActivate = 7;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    public static IReadOnlyList<MonitorInfo> GetMonitors()
    {
        var monitors = new List<MonitorInfo>();
        MonitorEnumProc callback = (monitorHandle, _, ref _, _) =>
        {
            if (TryReadMonitor(monitorHandle, out var info))
            {
                monitors.Add(info);
            }

            return true;
        };
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
        GC.KeepAlive(callback);
        return monitors;
    }

    public static bool TryGetMonitorForWindow(IntPtr windowHandle, out MonitorInfo monitor)
    {
        monitor = default;
        if (windowHandle == IntPtr.Zero) return false;
        var monitorHandle = MonitorFromWindow(windowHandle, MonitorDefaultToNearest);
        return TryReadMonitor(monitorHandle, out monitor);
    }

    public static bool TryGetMonitorById(string? deviceId, out MonitorInfo monitor)
    {
        monitor = default;
        if (string.IsNullOrWhiteSpace(deviceId)) return false;
        foreach (var candidate in GetMonitors())
        {
            if (string.Equals(candidate.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase))
            {
                monitor = candidate;
                return true;
            }
        }

        return false;
    }

    public static bool TryGetPrimaryMonitor(out MonitorInfo monitor)
    {
        var monitors = GetMonitors();
        foreach (var candidate in monitors)
        {
            if (candidate.IsPrimary)
            {
                monitor = candidate;
                return true;
            }
        }

        if (monitors.Count > 0)
        {
            monitor = monitors[0];
            return true;
        }

        monitor = default;
        return false;
    }

    public static bool TryCaptureLayout(IntPtr windowHandle, out MonitorInfo monitor, out MonitorLayout layout)
    {
        monitor = default;
        layout = null!;
        if (!TryGetMonitorForWindow(windowHandle, out monitor)) return false;
        if (!TryGetNormalBounds(windowHandle, out var bounds, out var maximized)) return false;
        if (bounds.Width <= 0 || bounds.Height <= 0) return false;
        layout = new MonitorLayout(monitor.DeviceId, bounds.Left, bounds.Top, bounds.Width, bounds.Height, maximized);
        return true;
    }

    public static bool TryGetNormalBounds(IntPtr windowHandle, out PixelRect bounds, out bool maximized)
    {
        bounds = default;
        maximized = false;
        if (windowHandle == IntPtr.Zero) return false;

        var placement = new WindowPlacement { Length = Marshal.SizeOf<WindowPlacement>() };
        if (!GetWindowPlacement(windowHandle, ref placement)) return false;
        maximized = placement.ShowCmd == ShowMaximized;
        var minimized = placement.ShowCmd == ShowMinimized || placement.ShowCmd == ShowMinNoActivate;
        if (!maximized && !minimized)
        {
            if (!GetWindowRect(windowHandle, out var rect)) return false;
            bounds = new PixelRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
            return bounds.Width > 0 && bounds.Height > 0;
        }

        var normal = placement.NormalPosition;
        bounds = new PixelRect(normal.Left, normal.Top, normal.Right - normal.Left, normal.Bottom - normal.Top);
        return bounds.Width > 0 && bounds.Height > 0;
    }

    public static PixelRect ClampToWorkArea(MonitorLayout layout, MonitorInfo monitor)
    {
        var work = monitor.WorkArea;
        var minWidth = Math.Min(320, work.Width);
        var minHeight = Math.Min(240, work.Height);
        var width = Math.Clamp(layout.Width, minWidth, work.Width);
        var height = Math.Clamp(layout.Height, minHeight, work.Height);
        var left = Math.Clamp(layout.Left, work.Left, Math.Max(work.Left, work.Right - width));
        var top = Math.Clamp(layout.Top, work.Top, Math.Max(work.Top, work.Bottom - height));
        return new PixelRect(left, top, width, height);
    }

    public static PixelRect CenterInWorkArea(int width, int height, MonitorInfo monitor)
    {
        var work = monitor.WorkArea;
        var clampedWidth = Math.Clamp(width, Math.Min(320, work.Width), work.Width);
        var clampedHeight = Math.Clamp(height, Math.Min(240, work.Height), work.Height);
        var left = work.Left + Math.Max(0, (work.Width - clampedWidth) / 2);
        var top = work.Top + Math.Max(0, (work.Height - clampedHeight) / 2);
        return new PixelRect(left, top, clampedWidth, clampedHeight);
    }

    public static bool MoveWindow(IntPtr windowHandle, PixelRect bounds)
    {
        if (windowHandle == IntPtr.Zero) return false;
        return SetWindowPos(windowHandle, IntPtr.Zero, bounds.Left, bounds.Top, bounds.Width, bounds.Height, SwpNoZOrder | SwpNoActivate);
    }

    private static bool TryReadMonitor(IntPtr monitorHandle, out MonitorInfo monitor)
    {
        monitor = default;
        if (monitorHandle == IntPtr.Zero) return false;
        var info = new MonitorInfoEx
        {
            Size = Marshal.SizeOf<MonitorInfoEx>(),
            DeviceName = string.Empty,
        };
        if (!GetMonitorInfo(monitorHandle, ref info)) return false;
        if (string.IsNullOrWhiteSpace(info.DeviceName)) return false;

        var monitorBounds = new PixelRect(
            info.Monitor.Left,
            info.Monitor.Top,
            info.Monitor.Right - info.Monitor.Left,
            info.Monitor.Bottom - info.Monitor.Top);
        var workArea = new PixelRect(
            info.Work.Left,
            info.Work.Top,
            info.Work.Right - info.Work.Left,
            info.Work.Bottom - info.Work.Top);
        monitor = new MonitorInfo(info.DeviceName, monitorBounds, workArea, (info.Flags & 1) != 0);
        return true;
    }

    private delegate bool MonitorEnumProc(IntPtr monitorHandle, IntPtr deviceContext, ref Rect rect, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPlacement
    {
        public int Length;
        public int Flags;
        public int ShowCmd;
        public Point MinPosition;
        public Point MaxPosition;
        public Rect NormalPosition;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr deviceContext, IntPtr clipRect, MonitorEnumProc callback, IntPtr data);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr windowHandle, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitorHandle, ref MonitorInfoEx info);

    [DllImport("user32.dll")]
    private static extern bool GetWindowPlacement(IntPtr windowHandle, ref WindowPlacement placement);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr windowHandle, out Rect rect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr windowHandle, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
}
