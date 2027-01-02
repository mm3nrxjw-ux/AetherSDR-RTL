using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Dialogs;

public partial class ScanSkipListDialog : Window
{
    public List<ScanSkipRange> Result { get; private set; } = new();

    public ScanSkipListDialog(IReadOnlyList<ScanSkipRange> current)
    {
        InitializeComponent();
        EntriesBox.Text = ScanSkipListStore.FormatForEditing(current);
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            EntriesBox.Focus();
            EntriesBox.CaretIndex = EntriesBox.Text.Length;
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ScanSkipListStore.TryParse(EntriesBox.Text, out var ranges, out var error))
        {
            SetStatus($"Invalid skip entry: '{error}'. Use a frequency or range such as 433.92 or 145.5-146 MHz.", error: true);
            EntriesBox.Focus();
            return;
        }

        Result = ranges;
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        EntriesBox.Text = string.Empty;
        SetStatus("Skip list cleared. Select Apply to save.", error: false);
        EntriesBox.Focus();
    }

    private void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import scan skip list",
            Filter = "Text or CSV files (*.txt;*.csv)|*.txt;*.csv|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };
        try
        {
            if (dialog.ShowDialog(this) != true) return;
        }
        catch (Exception ex)
        {
            SetStatus($"Could not open file picker: {ex.Message}", error: true);
            return;
        }

        try
        {
            var text = File.ReadAllText(dialog.FileName);
            if (!ScanSkipListStore.TryParse(text, out var ranges, out var error))
            {
                SetStatus($"Could not import: invalid entry '{error}'.", error: true);
                return;
            }

            EntriesBox.Text = ScanSkipListStore.FormatForEditing(ranges);
            SetStatus($"Imported {ranges.Count} skip entr{(ranges.Count == 1 ? "y" : "ies")} from {Path.GetFileName(dialog.FileName)}. Select Apply to save.", error: false);
        }
        catch (Exception ex)
        {
            SetStatus($"Could not import skip list: {ex.Message}", error: true);
        }
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ScanSkipListStore.TryParse(EntriesBox.Text, out var ranges, out var error))
        {
            SetStatus($"Invalid skip entry: '{error}'. Fix it before exporting.", error: true);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Export scan skip list",
            Filter = "Text files (*.txt)|*.txt|CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            FileName = "scan-skip-list.txt",
            DefaultExt = ".txt",
            AddExtension = true,
        };
        try
        {
            if (dialog.ShowDialog(this) != true) return;
            File.WriteAllText(dialog.FileName, ScanSkipListStore.FormatForEditing(ranges) + Environment.NewLine);
            SetStatus($"Exported {ranges.Count} skip entr{(ranges.Count == 1 ? "y" : "ies")} to {Path.GetFileName(dialog.FileName)}.", error: false);
        }
        catch (Exception ex)
        {
            SetStatus($"Could not export skip list: {ex.Message}", error: true);
        }
    }

    private void SetStatus(string text, bool error)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, error ? "RedBrush" : "MutedBrush");
    }

    public static List<ScanSkipRange>? Show(Window? owner, IReadOnlyList<ScanSkipRange> current)
    {
        var dialog = new ScanSkipListDialog(current);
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
