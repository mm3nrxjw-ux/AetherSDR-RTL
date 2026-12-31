using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Dialogs;

public partial class FrequencyCalibrationDialog : Window
{
    private sealed record RowRefs(BandPreset Band, TextBox Box);

    private readonly List<RowRefs> _rows = new();
    private readonly List<BandPreset> _bands;
    private readonly Dictionary<string, double> _initial;

    public Dictionary<string, double> Result { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    public FrequencyCalibrationDialog(IReadOnlyList<BandPreset> bands, IReadOnlyDictionary<string, double> current, string? activeBandName)
    {
        InitializeComponent();
        _bands = bands.ToList();
        _initial = current.ToDictionary(
            pair => pair.Key,
            pair => FrequencyCalibrationStore.NormalizeOffsetHz(pair.Value),
            StringComparer.OrdinalIgnoreCase);
        ActiveBandText.Text = string.IsNullOrWhiteSpace(activeBandName)
            ? "Active band: outside band presets"
            : $"Active band: {activeBandName}";
        BuildRows();
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            if (_rows.Count > 0) _rows[0].Box.Focus();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void BuildRows()
    {
        for (var i = 0; i < _bands.Count; i++)
        {
            var band = _bands[i];
            var row = new Border
            {
                Padding = new Thickness(12, 7, 12, 7),
                Margin = new Thickness(0, 0, 0, 6),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
            };
            row.SetResourceReference(Border.BackgroundProperty, "CardBrush");
            row.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
            AutomationProperties.SetAutomationId(row, $"FrequencyCalibrationRow_{i}");

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var labelPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var nameText = new TextBlock
            {
                Text = band.Name,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
            };
            nameText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            var rangeText = new TextBlock
            {
                Text = band.RangeLabel,
                FontSize = 10.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0),
            };
            rangeText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            labelPanel.Children.Add(nameText);
            labelPanel.Children.Add(rangeText);

            var valuePanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0),
            };
            var box = new TextBox
            {
                Style = (Style)FindResource("DarkTextBox"),
                Text = FormatOffset(FrequencyCalibrationStore.GetOffset(_initial, band.Name)),
                Width = 88,
                MaxLength = 9,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(box, $"Frequency correction for {band.Name}");
            AutomationProperties.SetHelpText(box, $"Frequency correction in Hz for {band.Name}, from -100,000 to +100,000. Leave blank or 0 for no correction.");
            AutomationProperties.SetAutomationId(box, $"FrequencyCorrection_{i}");
            var unit = new TextBlock
            {
                Text = "Hz",
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0),
            };
            unit.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            valuePanel.Children.Add(box);
            valuePanel.Children.Add(unit);

            Grid.SetColumn(labelPanel, 0);
            Grid.SetColumn(valuePanel, 1);
            grid.Children.Add(labelPanel);
            grid.Children.Add(valuePanel);
            row.Child = grid;

            _rows.Add(new RowRefs(band, box));
            RowsPanel.Children.Add(row);
        }
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryReadRows(out var result)) return;
        Result = result;
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void ResetAllButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var row in _rows)
        {
            row.Box.Text = "0";
        }

        SetStatus("All bands set to 0 Hz. Select Apply to save.", error: false);
        if (_rows.Count > 0) _rows[0].Box.Focus();
    }

    private bool TryReadRows(out Dictionary<string, double> result)
    {
        result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in _rows)
        {
            var text = row.Box.Text.Trim();
            var value = 0.0;
            if (text.Length > 0)
            {
                if (!TryParseOffset(text, out value) || !double.IsFinite(value) ||
                    value < FrequencyCalibrationStore.MinOffsetHz || value > FrequencyCalibrationStore.MaxOffsetHz)
                {
                    SetStatus($"{row.Band.Name}: enter a correction from -100,000 to +100,000 Hz.", error: true);
                    row.Box.Focus();
                    row.Box.SelectAll();
                    return false;
                }

                value = FrequencyCalibrationStore.NormalizeOffsetHz(value);
            }

            if (value != 0) result[row.Band.Name] = value;
        }

        return true;
    }

    private void SetStatus(string text, bool error)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, error ? "RedBrush" : "MutedBrush");
    }

    private static bool TryParseOffset(string text, out double value)
    {
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
               double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
    }

    private static string FormatOffset(double value) =>
        FrequencyCalibrationStore.NormalizeOffsetHz(value).ToString("0", CultureInfo.InvariantCulture);

    public static Dictionary<string, double>? Show(Window? owner, IReadOnlyList<BandPreset> bands, IReadOnlyDictionary<string, double> current, string? activeBandName)
    {
        var dialog = new FrequencyCalibrationDialog(bands, current, activeBandName);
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
