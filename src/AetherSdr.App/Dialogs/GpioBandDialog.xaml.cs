using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Receivers;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Dialogs;

public partial class GpioBandDialog : Window
{
    private sealed record RowRefs(BandPreset Band, TextBox BankBox, TextBox ValueBox);

    private readonly List<RowRefs> _rows = new();
    private readonly List<BandPreset> _bands;
    private readonly List<string> _availableBanks;
    private readonly Dictionary<string, GpioBandSetting> _initial;

    public Dictionary<string, GpioBandSetting> Result { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    public GpioBandDialog(
        IReadOnlyList<BandPreset> bands,
        IReadOnlyDictionary<string, GpioBandSetting> current,
        IReadOnlyList<string> availableBanks,
        string? activeBandName)
    {
        InitializeComponent();
        _bands = bands.ToList();
        _availableBanks = availableBanks
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        _initial = new Dictionary<string, GpioBandSetting>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in current)
        {
            var name = GpioBandStore.NormalizeBandName(pair.Key);
            if (name.Length == 0 || pair.Value == null) continue;
            var bank = GpioBandStore.NormalizeBankName(pair.Value.Bank);
            if (bank.Length == 0) continue;
            _initial[name] = new GpioBandSetting(bank, pair.Value.Value);
        }

        AvailableBanksText.Text = _availableBanks.Count == 0
            ? "Available GPIO banks: none reported (start a SoapySDR receiver to discover banks)"
            : $"Available GPIO banks: {string.Join(", ", _availableBanks)}";
        ActiveBandText.Text = string.IsNullOrWhiteSpace(activeBandName)
            ? "Active band: outside band presets"
            : $"Active band: {activeBandName}";
        BuildRows();
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            if (_rows.Count > 0) _rows[0].BankBox.Focus();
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
            AutomationProperties.SetAutomationId(row, $"GpioBandRow_{i}");

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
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

            _initial.TryGetValue(band.Name, out var mapping);

            var bankBox = new TextBox
            {
                Style = (Style)FindResource("DarkTextBox"),
                Text = mapping?.Bank ?? string.Empty,
                Tag = "bank",
                Width = 104,
                MaxLength = 32,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0),
            };
            AutomationProperties.SetName(bankBox, $"GPIO bank for {band.Name}");
            AutomationProperties.SetHelpText(bankBox, $"SoapySDR GPIO bank name for {band.Name}. Leave blank for no mapping.");
            AutomationProperties.SetAutomationId(bankBox, $"GpioBandBank_{i}");

            var valueBox = new TextBox
            {
                Style = (Style)FindResource("DarkTextBox"),
                Text = mapping == null ? string.Empty : GpioPolicy.FormatMask(mapping.Value),
                Tag = "0x0",
                Width = 82,
                MaxLength = 10,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
            };
            AutomationProperties.SetName(valueBox, $"GPIO output value for {band.Name}");
            AutomationProperties.SetHelpText(valueBox, $"Output bitmask for {band.Name}, in decimal, 0x hex, or 0b binary.");
            AutomationProperties.SetAutomationId(valueBox, $"GpioBandValue_{i}");

            Grid.SetColumn(labelPanel, 0);
            Grid.SetColumn(bankBox, 1);
            Grid.SetColumn(valueBox, 2);
            grid.Children.Add(labelPanel);
            grid.Children.Add(bankBox);
            grid.Children.Add(valueBox);
            row.Child = grid;

            _rows.Add(new RowRefs(band, bankBox, valueBox));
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

    private void ClearAllButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var row in _rows)
        {
            row.BankBox.Text = string.Empty;
            row.ValueBox.Text = string.Empty;
        }

        SetStatus("All band mappings cleared. Select Apply to save.", error: false);
        if (_rows.Count > 0) _rows[0].BankBox.Focus();
    }

    private bool TryReadRows(out Dictionary<string, GpioBandSetting> result)
    {
        result = new Dictionary<string, GpioBandSetting>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in _rows)
        {
            var bank = GpioBandStore.NormalizeBankName(row.BankBox.Text);
            var valueText = row.ValueBox.Text.Trim();
            if (bank.Length == 0 && valueText.Length == 0) continue;
            if (bank.Length == 0)
            {
                SetStatus($"{row.Band.Name}: enter a GPIO bank name or leave both fields blank.", error: true);
                row.BankBox.Focus();
                row.BankBox.SelectAll();
                return false;
            }

            if (valueText.Length == 0)
            {
                SetStatus($"{row.Band.Name}: enter an output value (use 0x0 to turn off).", error: true);
                row.ValueBox.Focus();
                row.ValueBox.SelectAll();
                return false;
            }

            if (!GpioPolicy.TryParseMask(valueText, out var value))
            {
                SetStatus($"{row.Band.Name}: enter a 32-bit value in decimal, 0x hex, or 0b binary.", error: true);
                row.ValueBox.Focus();
                row.ValueBox.SelectAll();
                return false;
            }

            if (_availableBanks.Count > 0 &&
                !_availableBanks.Any(available => string.Equals(available, bank, StringComparison.OrdinalIgnoreCase)))
            {
                SetStatus($"{row.Band.Name}: bank '{bank}' is not available ({string.Join(", ", _availableBanks)}).", error: true);
                row.BankBox.Focus();
                row.BankBox.SelectAll();
                return false;
            }

            result[row.Band.Name] = new GpioBandSetting(bank, value);
        }

        return true;
    }

    private void SetStatus(string text, bool error)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, error ? "RedBrush" : "MutedBrush");
    }

    public static Dictionary<string, GpioBandSetting>? Show(
        Window? owner,
        IReadOnlyList<BandPreset> bands,
        IReadOnlyDictionary<string, GpioBandSetting> current,
        IReadOnlyList<string> availableBanks,
        string? activeBandName)
    {
        var dialog = new GpioBandDialog(bands, current, availableBanks, activeBandName);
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
