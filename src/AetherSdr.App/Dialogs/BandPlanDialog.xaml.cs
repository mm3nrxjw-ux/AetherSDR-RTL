using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Dsp;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Dialogs;

public partial class BandPlanDialog : Window
{
    private List<BandPreset> _working;
    private readonly string? _initialBandName;
    private int _selectedIndex = -1;
    private bool _refreshing;

    public List<BandPreset> Result { get; private set; } = new();

    public BandPlanDialog(IReadOnlyList<BandPreset> current, string? selectedBandName = null)
    {
        InitializeComponent();
        _initialBandName = selectedBandName;
        var normalized = BandPlanStore.Normalize(current);
        _working = normalized.Count == 0 ? BandPlanStore.CreateDefaults() : normalized;
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            var initialIndex = 0;
            if (!string.IsNullOrWhiteSpace(_initialBandName))
            {
                var match = _working.FindIndex(band =>
                    string.Equals(band.Name, _initialBandName, StringComparison.OrdinalIgnoreCase));
                if (match >= 0) initialIndex = match;
            }

            RefreshCombo(_working.Count > 0 ? initialIndex : -1);
            if (_working.Count == 0) NameBox.Focus();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void RefreshCombo(int selectIndex)
    {
        _refreshing = true;
        try
        {
            BandCombo.ItemsSource = _working.Select(FormatBand).ToList();
            if (_working.Count == 0)
            {
                _selectedIndex = -1;
                BandCombo.SelectedIndex = -1;
            }
            else
            {
                _selectedIndex = Math.Clamp(selectIndex, 0, _working.Count - 1);
                BandCombo.SelectedIndex = _selectedIndex;
            }
        }
        finally
        {
            _refreshing = false;
        }

        if (_selectedIndex >= 0 && _selectedIndex < _working.Count) PopulateFields(_working[_selectedIndex]);
        else ClearFields();
    }

    private static string FormatBand(BandPreset band) =>
        $"{band.Name} · {band.RangeLabel} · {band.Mode} · {BandPlanStore.FormatStepHz(band.StepHz)} step";

    private void PopulateFields(BandPreset band)
    {
        NameBox.Text = band.Name;
        StartBox.Text = FrequencyParser.FormatMHz(band.StartHz);
        EndBox.Text = FrequencyParser.FormatMHz(band.EndHz);
        SetMode(band.Mode);
        StepBox.Text = (band.StepHz / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
        SaveBandButton.Content = "Update band";
    }

    private void ClearFields()
    {
        NameBox.Text = string.Empty;
        StartBox.Text = string.Empty;
        EndBox.Text = string.Empty;
        SetMode(DemodMode.WFM);
        StepBox.Text = "25";
        SaveBandButton.Content = "Update band";
    }

    private void SetMode(DemodMode mode)
    {
        foreach (var item in ModeCombo.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Content?.ToString(), mode.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                ModeCombo.SelectedItem = item;
                return;
            }
        }

        ModeCombo.SelectedIndex = 0;
    }

    private DemodMode? GetSelectedMode()
    {
        var text = ModeCombo.SelectedItem switch
        {
            ComboBoxItem { Content: string content } => content,
            string value => value,
            _ => null,
        };
        return text != null && Enum.TryParse<DemodMode>(text, ignoreCase: true, out var mode) ? mode : null;
    }

    private void BandCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_refreshing) return;
        if (BandCombo.SelectedIndex < 0 || BandCombo.SelectedIndex >= _working.Count)
        {
            _selectedIndex = -1;
            ClearFields();
            return;
        }

        _selectedIndex = BandCombo.SelectedIndex;
        PopulateFields(_working[_selectedIndex]);
        SetStatus("Select Update band to save changes.", error: false);
    }

    private void SaveBandButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedIndex < 0 || _selectedIndex >= _working.Count)
        {
            SetStatus("Select a band to edit.", error: true);
            return;
        }

        if (!TryBuildBand(_working[_selectedIndex], out var band, out var error))
        {
            SetStatus(error, error: true);
            return;
        }

        var duplicateIndex = _working.FindIndex(candidate =>
            string.Equals(candidate.Name, band.Name, StringComparison.OrdinalIgnoreCase));
        if (duplicateIndex >= 0 && duplicateIndex != _selectedIndex)
        {
            SetStatus($"A band named '{band.Name}' already exists.", error: true);
            return;
        }

        _working[_selectedIndex] = band;
        RefreshCombo(_selectedIndex);
        SetStatus($"Updated '{band.Name}'. Select Apply to save.", error: false);
    }

    private bool TryBuildBand(BandPreset existing, out BandPreset band, out string error)
    {
        band = existing;
        error = string.Empty;
        var name = BandPlanStore.NormalizeName(NameBox.Text);
        if (name.Length == 0)
        {
            error = "Enter a band name.";
            return false;
        }

        if (!FrequencyParser.TryParseHz(StartBox.Text, out var startHz))
        {
            error = "Enter a valid start frequency, e.g. 87.5 or 87.5 MHz.";
            return false;
        }

        if (!FrequencyParser.TryParseHz(EndBox.Text, out var endHz))
        {
            error = "Enter a valid end frequency, e.g. 108 or 108 MHz.";
            return false;
        }

        if (startHz < BandPlanStore.MinFrequencyHz || endHz > BandPlanStore.MaxFrequencyHz)
        {
            error = "Frequencies must be between 0.5 and 1766 MHz.";
            return false;
        }

        if (endHz <= startHz)
        {
            error = "End frequency must be greater than start frequency.";
            return false;
        }

        var stepText = StepBox.Text.Trim();
        if (!double.TryParse(stepText, NumberStyles.Float, CultureInfo.InvariantCulture, out var stepKHz) &&
            !double.TryParse(stepText, NumberStyles.Float, CultureInfo.CurrentCulture, out stepKHz))
        {
            error = "Enter a valid step in kHz, e.g. 10 or 12.5.";
            return false;
        }

        var stepHz = stepKHz * 1000.0;
        if (!double.IsFinite(stepHz) || stepHz < BandPlanStore.MinStepHz || stepHz > BandPlanStore.MaxStepHz)
        {
            error = "Step must be between 0.1 and 5000 kHz.";
            return false;
        }

        var mode = GetSelectedMode();
        if (mode == null)
        {
            error = "Select a demodulation mode.";
            return false;
        }

        var defaultHz = double.IsFinite(existing.DefaultHz)
            ? Math.Clamp(existing.DefaultHz, startHz, endHz)
            : (startHz + endHz) / 2.0;
        var bandwidthHz = existing.Mode == mode.Value
            ? BandPlanStore.NormalizeBandwidthHz(mode.Value, existing.BandwidthHz)
            : BandPlanStore.DefaultBandwidthHz(mode.Value);
        band = new BandPreset(
            name,
            BandPlanStore.FormatRangeLabel(startHz, endHz),
            startHz,
            endHz,
            defaultHz,
            stepHz,
            mode.Value,
            bandwidthHz);
        return true;
    }

    private void AddBandButton_Click(object sender, RoutedEventArgs e)
    {
        var seed = new BandPreset(string.Empty, string.Empty, 0, 0, 0, 0, DemodMode.WFM, BandPlanStore.DefaultBandwidthHz(DemodMode.WFM));
        if (!TryBuildBand(seed, out var band, out var error))
        {
            SetStatus(error, error: true);
            return;
        }

        if (_working.Any(candidate => string.Equals(candidate.Name, band.Name, StringComparison.OrdinalIgnoreCase)))
        {
            SetStatus($"A band named '{band.Name}' already exists.", error: true);
            return;
        }

        _working.Add(band);
        RefreshCombo(_working.Count - 1);
        SetStatus($"Added '{band.Name}'. Select Apply to save.", error: false);
    }

    private void DeleteBandButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedIndex < 0 || _selectedIndex >= _working.Count)
        {
            SetStatus("Select a band to remove.", error: true);
            return;
        }

        var removed = _working[_selectedIndex];
        _working.RemoveAt(_selectedIndex);
        RefreshCombo(Math.Min(_selectedIndex, _working.Count - 1));
        SetStatus($"Removed '{removed.Name}'. Select Apply to save.", error: false);
    }

    private void MoveUpButton_Click(object sender, RoutedEventArgs e) => MoveSelected(-1);

    private void MoveDownButton_Click(object sender, RoutedEventArgs e) => MoveSelected(1);

    private void MoveSelected(int delta)
    {
        if (_selectedIndex < 0 || _selectedIndex >= _working.Count)
        {
            SetStatus("Select a band to move.", error: true);
            return;
        }

        var target = _selectedIndex + delta;
        if (target < 0 || target >= _working.Count)
        {
            SetStatus(delta < 0 ? "Band is already first." : "Band is already last.", error: true);
            return;
        }

        (_working[_selectedIndex], _working[target]) = (_working[target], _working[_selectedIndex]);
        RefreshCombo(target);
        SetStatus("Band order changed. Select Apply to save.", error: false);
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        _working = BandPlanStore.CreateDefaults();
        RefreshCombo(0);
        SetStatus("Defaults restored. Select Apply to save.", error: false);
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        Result = BandPlanStore.Normalize(_working);
        if (Result.Count == 0) Result = BandPlanStore.CreateDefaults();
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

    public static List<BandPreset>? Show(Window? owner, IReadOnlyList<BandPreset> current, string? selectedBandName = null)
    {
        var dialog = new BandPlanDialog(current, selectedBandName);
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
