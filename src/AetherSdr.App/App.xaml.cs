using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using AetherSdr.App.Themes;
using AetherSdr.Core.Settings;

namespace AetherSdr.App;

public partial class App : Application
{
    public bool RestartRequested { get; set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        var saved = SettingsStore.Load();
        var theme = saved.Theme;
        var accent = saved.AccentColor;
        var fontScalePercent = saved.FontScalePercent;
        var config = ConfigFile.FindExisting();
        if (config != null && ConfigFile.TryLoad(config, out var settings))
        {
            theme = settings.Theme;
            accent = settings.AccentColor;
            fontScalePercent = settings.FontScalePercent;
        }

        ThemeManager.Apply(theme, accent);
        UiFontScale.Initialize();
        UiFontScale.Apply(UiFontScale.NormalizePercent(fontScalePercent) / 100.0);
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        base.OnExit(e);
        if (!RestartRequested) return;

        try
        {
            var executable = Environment.ProcessPath;
            if (string.IsNullOrEmpty(executable)) return;
            Process.Start(new ProcessStartInfo
            {
                FileName = executable,
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = true,
            });
        }
        catch
        {
            // Restart is best-effort; the user can launch the app again manually.
        }
    }

    private void ToolTip_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.ToolTip toolTip)
        {
            UiFontScale.ApplyToElement(toolTip);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AetherSDR");
            Directory.CreateDirectory(folder);
            File.AppendAllText(
                Path.Combine(folder, "crash.log"),
                $"[{DateTime.Now:O}] {e.Exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // Logging is best-effort; never mask the original failure.
        }

        MessageBox.Show(
            $"AetherSDR hit an unexpected error and will close.{Environment.NewLine}{Environment.NewLine}{e.Exception.Message}{Environment.NewLine}{Environment.NewLine}Details were written to %LOCALAPPDATA%\\AetherSDR\\crash.log.",
            "AetherSDR",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
        if (MainWindow is MainWindow main) main.SuppressExitConfirmation = true;
        Shutdown(1);
    }
}
