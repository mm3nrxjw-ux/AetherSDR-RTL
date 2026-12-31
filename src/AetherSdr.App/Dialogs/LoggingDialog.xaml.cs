using System.Diagnostics;
using System.IO;
using System.Windows;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Logging;

namespace AetherSdr.App.Dialogs;

public sealed record LoggingDialogResult(LogLevel Level, int RotationSizeMb, int MaxFiles);

public partial class LoggingDialog : Window
{
    public LoggingDialogResult Result { get; private set; }

    public LoggingDialog(LogLevel level, int rotationSizeMb, int maxFiles)
    {
        InitializeComponent();
        Result = new LoggingDialogResult(
            LogPolicy.NormalizeLevel(level),
            LogPolicy.NormalizeRotationSizeMb(rotationSizeMb),
            LogPolicy.NormalizeMaxFiles(maxFiles));
        SelectByTag(LogLevelCombo, LogPolicy.DisplayLabel(Result.Level));
        SelectByTag(LogRotationCombo, LogPolicy.NormalizeRotationSizeMb(Result.RotationSizeMb).ToString());
        SelectByTag(LogMaxFilesCombo, LogPolicy.NormalizeMaxFiles(Result.MaxFiles).ToString());
        LoggingPathText.Text = $"Log folder: {AppLog.LogDirectory}";
        UpdateSummary();
        LogLevelCombo.SelectionChanged += (_, _) => UpdateSummary();
        LogRotationCombo.SelectionChanged += (_, _) => UpdateSummary();
        LogMaxFilesCombo.SelectionChanged += (_, _) => UpdateSummary();
        Loaded += (_, _) => UiFontScale.ApplyToElement(this);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void UpdateSummary()
    {
        if (LoggingSummaryText == null) return;
        var level = SelectedLevel();
        var size = SelectedInt(LogRotationCombo, LogPolicy.DefaultRotationSizeMb);
        var files = SelectedInt(LogMaxFilesCombo, LogPolicy.DefaultMaxFiles);
        LoggingSummaryText.Text = $"Active policy: {LogPolicy.FormatSummary(level, size, files)}";
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        Result = new LoggingDialogResult(
            SelectedLevel(),
            SelectedInt(LogRotationCombo, LogPolicy.DefaultRotationSizeMb),
            SelectedInt(LogMaxFilesCombo, LogPolicy.DefaultMaxFiles));
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void OpenLogsFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppLog.LogDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = AppLog.LogDirectory,
                UseShellExecute = true,
            });
        }
        catch
        {
            // Best-effort UI helper.
        }
    }

    private LogLevel SelectedLevel()
    {
        if (LogLevelCombo.SelectedItem is System.Windows.Controls.ComboBoxItem { Tag: string tag } &&
            Enum.TryParse<LogLevel>(tag, true, out var level))
        {
            return LogPolicy.NormalizeLevel(level);
        }

        return LogPolicy.DefaultLevel;
    }

    private static int SelectedInt(System.Windows.Controls.ComboBox combo, int fallback)
    {
        if (combo.SelectedItem is System.Windows.Controls.ComboBoxItem { Tag: string tag } &&
            int.TryParse(tag, out var value))
        {
            return value;
        }

        return fallback;
    }

    private static void SelectByTag(System.Windows.Controls.ComboBox combo, string value)
    {
        foreach (var item in combo.Items)
        {
            if (item is System.Windows.Controls.ComboBoxItem { Tag: string tag } &&
                string.Equals(tag, value, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = item;
                return;
            }
        }

        combo.SelectedIndex = 0;
    }

    public static LoggingDialogResult? Show(Window? owner, LogLevel level, int rotationSizeMb, int maxFiles)
    {
        var dialog = new LoggingDialog(level, rotationSizeMb, maxFiles);
        if (owner != null && owner.IsVisible)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        return dialog.ShowDialog() == true ? dialog.Result : null;
    }
}
