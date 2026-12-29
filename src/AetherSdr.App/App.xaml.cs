using System.IO;
using System.Windows;
using System.Windows.Threading;
using AetherSdr.App.Themes;
using AetherSdr.Core.Settings;

namespace AetherSdr.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        var saved = SettingsStore.Load();
        var theme = saved.Theme;
        var accent = saved.AccentColor;
        var config = ConfigFile.FindExisting();
        if (config != null && ConfigFile.TryLoad(config, out var settings))
        {
            theme = settings.Theme;
            accent = settings.AccentColor;
        }

        ThemeManager.Apply(theme, accent);
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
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
