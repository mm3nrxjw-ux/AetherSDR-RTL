using System.Windows;
using System.Windows.Controls;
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
