using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Engine;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Dialogs;

public sealed record S9CalibrationResult(
    Dictionary<string, double> ReceiverOffsets,
    Dictionary<string, double> BandOffsets);

public partial class S9CalibrationDialog : Window
{
    private sealed record RowRefs(BandPreset Band, TextBox Box);

    private readonly List<RowRefs> _rows = new();
    private readonly string _receiverProfileKey;
    private readonly string? _activeBandName;
    private readonly Dictionary<string, double> _initialReceiverOffsets;
    private readonly Dictionary<string, double> _initialBandOffsets;

    public S9CalibrationResult Result { get; private set; } = new(
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase));

    public S9CalibrationDialog(
        string receiverProfileKey,
        IReadOnlyList<BandPreset> bands,
        IReadOnlyDictionary<string, double> receiverOffsets,
        IReadOnlyDictionary<string, double> bandOffsets,
        string? activeBandName)
    {
        InitializeComponent();
        _receiverProfileKey = S9CalibrationStore.NormalizeKey(receiverProfileKey);
        _activeBandName = activeBandName;
        _initialReceiverOffsets = receiverOffsets.ToDictionary(
            pair => pair.Key,
            pair => S9CalibrationStore.NormalizeOffsetDb(pair.Value),
            StringComparer.OrdinalIgnoreCase);
        _initialBandOffsets = bandOffsets.ToDictionary(
            pair => pair.Key,
            pair => S9CalibrationStore.NormalizeOffsetDb(pair.Value),
            StringComparer.OrdinalIgnoreCase);
        ReceiverProfileText.Text = string.IsNullOrEmpty(_receiverProfileKey)
            ? "No active receiver profile"
            : _receiverProfileKey;
        ReceiverS9Box.Text = FormatOffset(S9CalibrationStore.GetOffset(_initialReceiverOffsets, _receiverProfileKey));
        BuildRows(bands);
        UpdateEffectivePreview();
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            ReceiverS9Box.Focus();
            ReceiverS9Box.SelectAll();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void BuildRows(IReadOnlyList<BandPreset> bands)
    {
        for (var i = 0; i < bands.Count; i++)
        {
            var band = bands[i];
            var row = new Border
            {
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 0, 5),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
            };
            row.SetResourceReference(Border.BackgroundProperty, "CardBrush");
            row.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
            AutomationProperties.SetAutomationId(row, $"S9CalibrationRow_{i}");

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
                Margin = new Thickness(0, 1, 0, 0),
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
                Text = FormatOffset(S9CalibrationStore.GetOffset(_initialBandOffsets, band.Name)),
                Width = 78,
                MaxLength = 8,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(box, $"S9 reference offset for {band.Name}");
            AutomationProperties.SetHelpText(box, $"S9 reference offset in dB for {band.Name}, from -60 to +60. Leave blank or 0 for no band offset.");
            AutomationProperties.SetAutomationId(box, $"S9BandOffset_{i}");
            box.TextChanged += OffsetBox_TextChanged;
            var unit = new TextBlock
            {
                Text = "dB",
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

    private void OffsetBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateEffectivePreview();

    private void UpdateEffectivePreview()
    {
        if (EffectiveS9Text == null) return;
        var receiverOffset = TryReadOffset(ReceiverS9Box.Text, out var parsedReceiver) ? parsedReceiver : 0;
        var bandOffset = 0.0;
        if (!string.IsNullOrEmpty(_activeBandName))
        {
            var row = _rows.FirstOrDefault(r => string.Equals(r.Band.Name, _activeBandName, StringComparison.OrdinalIgnoreCase));
            if (row != null && TryReadOffset(row.Box.Text, out var parsedBand)) bandOffset = parsedBand;
        }

        var effective = SignalScale.S9Dbfs + receiverOffset + bandOffset;
        var bandLabel = string.IsNullOrEmpty(_activeBandName) ? "outside band presets" : _activeBandName;
        EffectiveS9Text.Text = string.Create(CultureInfo.InvariantCulture,
            $"Effective S9 reference: {effective:0.0} dBFS (nominal -73.0 {FormatSigned(receiverOffset)} receiver {FormatSigned(bandOffset)} {bandLabel})");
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
        ReceiverS9Box.Text = "0";
        foreach (var row in _rows) row.Box.Text = "0";
        UpdateEffectivePreview();
        SetStatus("All receiver and band S9 offsets set to 0 dB. Select Apply to save.", error: false);
    }

    private bool TryReadRows(out S9CalibrationResult result)
    {
        result = new S9CalibrationResult(
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase));
        if (!TryReadOffset(ReceiverS9Box.Text, out var receiverOffset))
        {
            SetStatus("Receiver profile: enter an S9 offset from -60 to +60 dB.", error: true);
            ReceiverS9Box.Focus();
            ReceiverS9Box.SelectAll();
            return false;
        }

        if (receiverOffset != 0 && _receiverProfileKey.Length > 0)
        {
            result.ReceiverOffsets[_receiverProfileKey] = receiverOffset;
        }

        foreach (var row in _rows)
        {
            if (!TryReadOffset(row.Box.Text, out var offset))
            {
                SetStatus($"{row.Band.Name}: enter an S9 offset from -60 to +60 dB.", error: true);
                row.Box.Focus();
                row.Box.SelectAll();
                return false;
            }

            if (offset != 0) result.BandOffsets[row.Band.Name] = offset;
        }

        return true;
    }

    private static bool TryReadOffset(string text, out double offset)
    {
        offset = 0;
        var trimmed = text.Trim();
        if (trimmed.Length == 0) return true;
        if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
            !double.IsFinite(value) ||
            value < S9CalibrationStore.MinOffsetDb ||
            value > S9CalibrationStore.MaxOffsetDb)
        {
            return false;
        }

        offset = S9CalibrationStore.NormalizeOffsetDb(value);
        return true;
    }

    private void SetStatus(string text, bool error)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, error ? "RedBrush" : "MutedBrush");
    }

    private static string FormatOffset(double offset) =>
        string.Create(CultureInfo.InvariantCulture, $"{offset:0.#}");

    private static string FormatSigned(double value)
    {
        if (Math.Abs(value) < 0.05) return "+0.0";
        return value > 0
            ? string.Create(CultureInfo.InvariantCulture, $"+{value:0.0}")
            : string.Create(CultureInfo.InvariantCulture, $"{value:0.0}");
    }

    public static S9CalibrationResult? Show(
        Window? owner,
        string receiverProfileKey,
        IReadOnlyList<BandPreset> bands,
        IReadOnlyDictionary<string, double> receiverOffsets,
        IReadOnlyDictionary<string, double> bandOffsets,
        string? activeBandName)
    {
        var dialog = new S9CalibrationDialog(receiverProfileKey, bands, receiverOffsets, bandOffsets, activeBandName);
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
