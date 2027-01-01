using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Dsp;

namespace AetherSdr.App.Dialogs;

public partial class WaterfallColorMapDialog : Window
{
    private readonly TextBox[] _positionBoxes;
    private readonly TextBox[] _colorBoxes;
    private bool _loading = true;

    public string Result { get; private set; } = string.Empty;

    public WaterfallColorMapDialog(string? currentMap)
    {
        InitializeComponent();
        _positionBoxes = new[] { Pos1, Pos2, Pos3, Pos4, Pos5, Pos6 };
        _colorBoxes = new[] { Color1, Color2, Color3, Color4, Color5, Color6 };
        LoadStops(string.IsNullOrWhiteSpace(currentMap) ? WaterfallColorMap.Serialize(WaterfallColorMap.DefaultStops) : currentMap);
        Loaded += (_, _) => UiFontScale.ApplyToElement(this);
    }

    public static string? Show(Window owner, string? currentMap)
    {
        var dialog = new WaterfallColorMapDialog(currentMap) { Owner = owner };
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void LoadStops(string mapText)
    {
        _loading = true;
        try
        {
            var stops = WaterfallColorMap.Parse(mapText);
            var palette = WaterfallColorMap.BuildBgra(stops);
            var six = new List<WaterfallColorStop>();
            for (var i = 0; i < 6; i++)
            {
                var position = i / 5.0;
                var index = Math.Clamp((int)Math.Round(position * 255.0), 0, 255) * 4;
                six.Add(new WaterfallColorStop(position, palette[index + 2], palette[index + 1], palette[index]));
            }

            for (var i = 0; i < 6; i++)
            {
                _positionBoxes[i].Text = six[i].Position.ToString("0.###", CultureInfo.InvariantCulture);
                _colorBoxes[i].Text = $"#{six[i].R:X2}{six[i].G:X2}{six[i].B:X2}";
            }

            UpdatePreview();
        }
        finally
        {
            _loading = false;
        }
    }

    private string ComposeText()
    {
        var parts = new List<string>();
        for (var i = 0; i < 6; i++)
        {
            parts.Add($"{_positionBoxes[i].Text.Trim()}:{_colorBoxes[i].Text.Trim()}");
        }

        return string.Join(';', parts);
    }

    private void StopTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (!WaterfallColorMap.TryParse(ComposeText(), out var stops))
        {
            StatusText.Text = "Enter valid positions (0-1, increasing) and #RRGGBB colors.";
            return;
        }

        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
        foreach (var stop in stops)
        {
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(stop.R, stop.G, stop.B), stop.Position));
        }

        PreviewBorder.Background = brush;
        StatusText.Text = "Color map is valid. Save to apply it to the waterfall.";
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        LoadStops(WaterfallColorMap.Serialize(WaterfallColorMap.DefaultStops));
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var text = ComposeText();
        if (!WaterfallColorMap.TryParse(text, out _))
        {
            StatusText.Text = "Enter valid positions (0-1, increasing) and #RRGGBB colors.";
            return;
        }

        Result = WaterfallColorMap.Serialize(WaterfallColorMap.Parse(text));
        DialogResult = true;
    }
}
