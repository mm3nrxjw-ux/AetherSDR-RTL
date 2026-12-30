using System.Windows;
using System.Windows.Controls;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Engine;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Dialogs;

public sealed record PriorityChannelSettings(double FrequencyHz, int IntervalMs);

public partial class PriorityChannelDialog : Window
{
    public PriorityChannelSettings? Result { get; private set; }

    public PriorityChannelDialog(double frequencyHz, int intervalMs)
    {
        InitializeComponent();
        FrequencyBox.Text = FrequencyParser.FormatMHz(PriorityPolicy.NormalizeFrequencyHz(frequencyHz));
        IntervalSlider.Value = Math.Clamp(intervalMs / 1000.0, IntervalSlider.Minimum, IntervalSlider.Maximum);
        UpdateIntervalLabel();
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            FrequencyBox.Focus();
            FrequencyBox.SelectAll();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void IntervalSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IntervalValue != null) UpdateIntervalLabel();
    }

    private void UpdateIntervalLabel()
    {
        IntervalValue.Text = $"{Math.Round(IntervalSlider.Value):0} s";
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (!FrequencyParser.TryParseHz(FrequencyBox.Text, out var frequencyHz))
        {
            SetStatus("Enter a valid frequency, e.g. 121.5 or 121.5 MHz.", error: true);
            FrequencyBox.Focus();
            return;
        }

        if (frequencyHz < PriorityPolicy.MinFrequencyHz || frequencyHz > PriorityPolicy.MaxFrequencyHz)
        {
            SetStatus("Priority frequency must be between 0.5 and 1766 MHz.", error: true);
            FrequencyBox.Focus();
            return;
        }

        var intervalMs = PriorityPolicy.NormalizeIntervalMs((int)Math.Round(IntervalSlider.Value * 1000.0));
        Result = new PriorityChannelSettings(frequencyHz, intervalMs);
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void SetStatus(string text, bool error)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, error ? "RedBrush" : "MutedBrush");
    }

    public static PriorityChannelSettings? Show(Window? owner, double frequencyHz, int intervalMs)
    {
        var dialog = new PriorityChannelDialog(frequencyHz, intervalMs);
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
