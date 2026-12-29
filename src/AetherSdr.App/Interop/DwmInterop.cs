using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Interop;

internal static class DwmInterop
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
    private const int DwmwaCaptionColor = 35;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void ApplyTheme(Window window, AppTheme theme)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;

        var enabled = theme == AppTheme.Light ? 0 : 1;
        DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref enabled, sizeof(int));
        DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkModeBefore20H1, ref enabled, sizeof(int));

        var captionColor = theme switch
        {
            AppTheme.Light => 0x00FBF6F3,
            AppTheme.HighContrast => 0x00000000,
            _ => 0x00170F0B,
        };
        DwmSetWindowAttribute(handle, DwmwaCaptionColor, ref captionColor, sizeof(int));
    }
}
