using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Dialogs;

public partial class ScanRangesDialog : Window
{
    private readonly List<ScanRange> _working;
    private int _selectedIndex = -1;
    private bool _refreshing;

    public List<ScanRange> Result { get; private set; } = new();

    public ScanRangesDialog(IReadOnlyList<ScanRange> current)
    {
        InitializeComponent();
        _working = ScanRangeStore.Normalize(current.Select(range => new ScanRange
        {
            Name = range.Name,
            StartHz = range.StartHz,
            EndHz = range.EndHz,
            StepHz = range.StepHz,
        }));
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            RefreshCombo(_working.Count > 0 ? 0 : -1);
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
            RangeCombo.ItemsSource = _working.Select(FormatRange).ToList();
            if (_working.Count == 0)
            {
                _selectedIndex = -1;
                RangeCombo.SelectedIndex = -1;
                DeleteRangeButton.IsEnabled = false;
            }
            else
            {
                _selectedIndex = Math.Clamp(selectIndex, 0, _working.Count - 1);
                RangeCombo.SelectedIndex = _selectedIndex;
                DeleteRangeButton.IsEnabled = true;
            }
        }
        finally
        {
            _refreshing = false;
        }

        if (_selectedIndex >= 0 && _selectedIndex < _working.Count) PopulateFields(_working[_selectedIndex]);
        else ClearFields();
    }

    private static string FormatRange(ScanRange range) =>
        $"{range.Name} · {FrequencyParser.FormatMHz(range.StartHz)}-{FrequencyParser.FormatMHz(range.EndHz)} MHz · {ScanRangeStore.FormatStepHz(range.StepHz)} step";

    private void PopulateFields(ScanRange range)
    {
        NameBox.Text = range.Name;
        StartBox.Text = FrequencyParser.FormatMHz(range.StartHz);
        EndBox.Text = FrequencyParser.FormatMHz(range.EndHz);
        StepBox.Text = (range.StepHz / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
        SaveRangeButton.Content = "Update range";
    }

    private void ClearFields()
    {
        NameBox.Text = string.Empty;
        StartBox.Text = string.Empty;
        EndBox.Text = string.Empty;
        StepBox.Text = "25";
        SaveRangeButton.Content = "Add range";
        DeleteRangeButton.IsEnabled = false;
    }

    private void RangeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_refreshing) return;
        if (RangeCombo.SelectedIndex < 0 || RangeCombo.SelectedIndex >= _working.Count)
        {
            _selectedIndex = -1;
            ClearFields();
            return;
        }

        _selectedIndex = RangeCombo.SelectedIndex;
        PopulateFields(_working[_selectedIndex]);
        DeleteRangeButton.IsEnabled = true;
        SetStatus("Select Update range to save changes.", error: false);
    }

    private void NewRangeButton_Click(object sender, RoutedEventArgs e)
    {
        _selectedIndex = -1;
        _refreshing = true;
        RangeCombo.SelectedIndex = -1;
        _refreshing = false;
        ClearFields();
        SetStatus("Enter a start, end, and step, then select Add range.", error: false);
        NameBox.Focus();
    }

    private void DeleteRangeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedIndex < 0 || _selectedIndex >= _working.Count) return;
        var name = _working[_selectedIndex].Name;
        _working.RemoveAt(_selectedIndex);
        RefreshCombo(_working.Count == 0 ? -1 : Math.Min(_selectedIndex, _working.Count - 1));
        SetStatus($"Deleted '{name}'. Select Apply to save.", error: false);
    }

    private void SaveRangeButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryBuildRange(out var range, out var error))
        {
            SetStatus(error, error: true);
            return;
        }

        var duplicateIndex = _working.FindIndex(candidate =>
            string.Equals(candidate.Name, range.Name, StringComparison.OrdinalIgnoreCase));
        if (duplicateIndex >= 0 && duplicateIndex != _selectedIndex)
        {
            SetStatus($"A range named '{range.Name}' already exists.", error: true);
            return;
        }

        if (_selectedIndex >= 0 && _selectedIndex < _working.Count)
        {
            _working[_selectedIndex] = range;
            RefreshCombo(_selectedIndex);
            SetStatus($"Updated '{range.Name}'. Select Apply to save.", error: false);
        }
        else
        {
            _working.Add(range);
            RefreshCombo(_working.Count - 1);
            SetStatus($"Added '{range.Name}'. Select Apply to save.", error: false);
        }
    }

    private bool TryBuildRange(out ScanRange range, out string error)
    {
        range = new ScanRange();
        error = string.Empty;
        if (!FrequencyParser.TryParseHz(StartBox.Text, out var startHz))
        {
            error = "Enter a valid start frequency, e.g. 27.5 or 27.5 MHz.";
            return false;
        }

        if (!FrequencyParser.TryParseHz(EndBox.Text, out var endHz))
        {
            error = "Enter a valid end frequency, e.g. 27.6 or 27.6 MHz.";
            return false;
        }

        if (startHz < 500_000 || endHz > 1_766_000_000)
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
        if (!double.IsFinite(stepHz) || stepHz < ScanRangeStore.MinStepHz || stepHz > ScanRangeStore.MaxStepHz)
        {
            error = "Step must be between 0.1 and 5000 kHz.";
            return false;
        }

        range = new ScanRange
        {
            Name = ScanRangeStore.NormalizeName(NameBox.Text, startHz, endHz),
            StartHz = startHz,
            EndHz = endHz,
            StepHz = stepHz,
        };
        return true;
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        Result = ScanRangeStore.Normalize(_working);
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

    public static List<ScanRange>? Show(Window? owner, IReadOnlyList<ScanRange> current)
    {
        var dialog = new ScanRangesDialog(current);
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
