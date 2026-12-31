using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Dsp;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Dialogs;

public partial class PpmCalibrationDialog : Window
{
    private readonly Func<double, PpmCalibrationMeasurement?> _measure;
    private readonly PpmBand _band;
    private PpmCalibrationMeasurement? _measurement;
    private bool _attempted;

    public int? Result { get; private set; }

    public PpmCalibrationDialog(double initialCarrierHz, int currentPpm, PpmBand band, Func<double, PpmCalibrationMeasurement?> measure)
    {
        InitializeComponent();
        _measure = measure;
        _band = band;
        CurrentBandText.Text = $"{PpmBandCalibrationPolicy.Label(band)} ({PpmBandCalibrationPolicy.RangeLabel(band)})";
        CarrierBox.Text = FrequencyParser.FormatMHz(Math.Clamp(
            initialCarrierHz,
            PpmCalibrationPolicy.MinCarrierHz,
            PpmCalibrationPolicy.MaxCarrierHz));
        CurrentPpmText.Text = FormatPpm(currentPpm);
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            CarrierBox.Focus();
            CarrierBox.SelectAll();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void CarrierBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_attempted) return;
        _attempted = false;
        _measurement = null;
        SuggestedValue.Text = "Not measured";
        SetStatus("Carrier frequency changed. Select Measure to recalculate.", error: false);
        UpdateApplyState();
    }

    private void MeasureButton_Click(object sender, RoutedEventArgs e)
    {
        if (!FrequencyParser.TryParseHz(CarrierBox.Text, out var frequencyHz))
        {
            SetStatus("Enter a valid frequency, e.g. 100.000 or 100.0 MHz.", error: true);
            CarrierBox.Focus();
            return;
        }

        if (frequencyHz < PpmCalibrationPolicy.MinCarrierHz || frequencyHz > PpmCalibrationPolicy.MaxCarrierHz)
        {
            SetStatus("Known carrier must be between 0.5 and 1766 MHz.", error: true);
            CarrierBox.Focus();
            return;
        }

        MeasureButton.IsEnabled = false;
        ApplyButton.IsEnabled = false;
        SuggestedValue.Text = "Measuring...";
        SetStatus("Measuring carrier...", error: false);
        UpdateLayout();

        _attempted = true;
        PpmCalibrationMeasurement? measurement = null;
        try
        {
            measurement = _measure(frequencyHz);
        }
        catch (Exception ex)
        {
            SetStatus("Measurement failed: " + ex.Message, error: true);
        }
        finally
        {
            MeasureButton.IsEnabled = true;
        }

        if (measurement == null)
        {
            _measurement = null;
            SuggestedValue.Text = "No carrier";
            SetStatus($"No carrier found near {FrequencyParser.FormatMHz(frequencyHz)} MHz. Check the frequency and antenna, then try again.", error: true);
            UpdateApplyState();
            return;
        }

        _measurement = measurement;
        SuggestedValue.Text = FormatPpm(measurement.SuggestedPpm);
        SetStatus(
            $"Carrier measured {FormatSignedHz(measurement.MeasuredOffsetHz)} from center (expected {FormatSignedHz(measurement.ExpectedOffsetHz)}). " +
            $"Residual offset {FormatSignedHz(measurement.FrequencyErrorHz)}; estimated crystal error {FormatSignedPpm(measurement.EstimatedPpm)}; SNR {measurement.SnrDb:0.0} dB. " +
            $"Suggested correction {FormatPpm(measurement.SuggestedPpm)}. Apply writes the {PpmBandCalibrationPolicy.Label(_band)} offset to reach this effective correction.",
            error: false);
        UpdateApplyState();
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_measurement == null) return;
        Result = _measurement.SuggestedPpm;
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void UpdateApplyState()
    {
        ApplyButton.IsEnabled = _measurement != null;
    }

    private void SetStatus(string text, bool error)
    {
        StatusText.Text = text;
        StatusText.Foreground = (Brush)FindResource(error ? "RedBrush" : "MutedBrush");
    }

    private static string FormatPpm(int ppm) => ppm > 0 ? $"+{ppm} ppm" : $"{ppm} ppm";

    private static string FormatSignedPpm(double ppm) =>
        Math.Abs(ppm) < 0.05 ? "0.0 ppm" : $"{ppm:+0.0;-0.0;0.0} ppm";

    private static string FormatSignedHz(double hz) =>
        Math.Abs(hz) < 0.5 ? "0 Hz" : $"{hz:+0;-0} Hz";

    public static int? Show(
        Window? owner,
        double initialCarrierHz,
        int currentPpm,
        PpmBand band,
        Func<double, PpmCalibrationMeasurement?> measure)
    {
        var dialog = new PpmCalibrationDialog(initialCarrierHz, currentPpm, band, measure);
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
