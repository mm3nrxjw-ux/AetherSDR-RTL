using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using AetherSdr.App.Themes;
using AetherSdr.Core.Engine;
using AetherSdr.Core.Logging;
using AetherSdr.Core.Settings;
using AetherSdr.Core.Startup;

namespace AetherSdr.App;

public partial class App : Application
{
    public static CrashRecoverySnapshot? RecoveredSnapshot { get; set; }
    public static bool AppliedGpuRenderingEnabled { get; private set; } = GpuRenderingPolicy.DefaultEnabled;

    public bool RestartRequested { get; set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var options = CommandLineOptions.Parse(e.Args);
        CommandLineRuntime.Options = options;
        var startupSettings = LoadStartupSettings(options);
        AppLog.Configure(startupSettings.LogLevel, startupSettings.LogRotationSizeMb, startupSettings.LogMaxFiles);
        var version = typeof(App).Assembly.GetName().Version;
        AppLog.Info($"Starting AetherSDR {version} ({(options.Headless ? "headless" : "windowed")})");
        if (RecoveredSnapshot != null)
        {
            AppLog.Info($"Crash recovery: restoring state from checkpoint saved at {RecoveredSnapshot.SavedAt:O}");
        }
        if (!string.IsNullOrEmpty(options.ProfilePath))
        {
            AppLog.Info($"Profile: {options.ProfilePath}{(ProfileStore.Exists(options.ProfilePath) ? " (loaded)" : " (new)")}");
        }

        if (options.StartFrequencyHz.HasValue)
        {
            AppLog.Info(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"Command line start frequency: {options.StartFrequencyHz.Value / 1e6:F6} MHz"));
        }

        if (options.Mode.HasValue) AppLog.Info($"Command line mode: {options.Mode.Value}");
        if (options.Headless) AppLog.Info("Headless mode enabled");
        if (options.ExitAfterSeconds.HasValue) AppLog.Info($"Auto-exit after {options.ExitAfterSeconds.Value} seconds");
        foreach (var warning in options.Warnings) AppLog.Warning("Command line: " + warning);

        if (options.Help)
        {
            AppLog.Info("Command line help requested");
            MessageBox.Show(CommandLineOptions.Usage, "AetherSDR", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown(0);
            return;
        }

        AppliedGpuRenderingEnabled = startupSettings.GpuRenderingEnabled;
        RenderOptions.ProcessRenderMode = startupSettings.GpuRenderingEnabled
            ? RenderMode.Default
            : RenderMode.SoftwareOnly;
        ThemeManager.Apply(startupSettings.Theme, startupSettings.AccentColor);
        UiFontScale.Initialize();
        UiFontScale.Apply(UiFontScale.NormalizePercent(startupSettings.FontScalePercent) / 100.0);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        var main = new MainWindow { HeadlessMode = options.Headless };
        MainWindow = main;
        if (options.Headless)
        {
            main.ShowInTaskbar = false;
            main.WindowStartupLocation = WindowStartupLocation.Manual;
            main.Left = -10000;
            main.Top = -10000;
            main.Opacity = 0;
        }

        main.Show();
    }

    private static AppSettings LoadStartupSettings(CommandLineOptions options)
    {
        RecoveredSnapshot = null;
        if (!string.IsNullOrEmpty(options.ProfilePath)) return ProfileStore.Load(options.ProfilePath);
        var recovery = CrashRecoveryStore.TryLoad();
        if (recovery != null)
        {
            RecoveredSnapshot = recovery;
            return recovery.Settings;
        }

        var saved = SettingsStore.Load();
        var config = ConfigFile.FindExisting();
        if (config != null && ConfigFile.TryLoad(config, out var settings)) return settings;
        return saved;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppLog.Info($"Exiting AetherSDR (code {e.ApplicationExitCode})");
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
            AppLog.Error("Unhandled exception", e.Exception);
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
