using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using AetherSdr.App.Themes;
using AetherSdr.Core.Dsp;

namespace AetherSdr.App.Windows;

public sealed class CwDecoderWindow : Window
{
    private readonly CheckBox _enabledSwitch;
    private readonly Slider _pitchSlider;
    private readonly Slider _bandwidthSlider;
    private readonly Slider _wpmSlider;
    private readonly Slider _thresholdSlider;
    private readonly TextBlock _pitchValue;
    private readonly TextBlock _bandwidthValue;
    private readonly TextBlock _wpmValue;
    private readonly TextBlock _thresholdValue;
    private readonly TextBlock _bandwidthHint;
    private readonly TextBlock _headerStatus;
    private readonly TextBlock _charCountText;
    private readonly TextBlock _copyStatus;
    private readonly TextBox _decodedText;
    private bool _updating;
    private bool _allowClose;
    private bool _positioned;
    private string _lastStatus = string.Empty;

    public event EventHandler<double>? PitchChanged;
    public event EventHandler<double>? BandwidthChanged;
    public event EventHandler<double>? WpmChanged;
    public event EventHandler<double>? ThresholdChanged;
    public event EventHandler<bool>? DecoderEnabledChanged;
    public event EventHandler? ClearRequested;
    public event EventHandler? HiddenByUser;

    public CwDecoderWindow(ImageSource? icon)
    {
        Title = "AetherSDR — CW Decoder";
        Width = 430;
        Height = 650;
        MinWidth = 360;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowInTaskbar = true;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
        Icon = icon;
        SetResourceReference(BackgroundProperty, "BgBrush");
        AutomationProperties.SetAutomationId(this, "CwDecoderWindow");
        AutomationProperties.SetName(this, "AetherSDR — CW Decoder");

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 10, 14, 10),
        };
        header.SetResourceReference(Border.BackgroundProperty, "TopBarBrush");
        header.SetResourceReference(Border.BorderBrushProperty, "TopBarBorderBrush");
        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleBlock = new TextBlock
        {
            Text = "CW DECODER",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        };
        titleBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        AutomationProperties.SetAutomationId(titleBlock, "CwDecoderTitle");
        _headerStatus = new TextBlock
        {
            Text = "Listening",
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _headerStatus.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        AutomationProperties.SetAutomationId(_headerStatus, "CwHeaderStatus");
        Grid.SetColumn(titleBlock, 0);
        Grid.SetColumn(_headerStatus, 1);
        headerGrid.Children.Add(titleBlock);
        headerGrid.Children.Add(_headerStatus);
        header.Child = headerGrid;
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var content = new StackPanel { Margin = new Thickness(14, 12, 14, 14) };

        var decoderCard = new Border { Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(12) };
        ApplyStyle(decoderCard, "Card");
        var decoderPanel = new StackPanel();
        var decoderRow = new Grid();
        decoderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        decoderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var decoderLabels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var decoderTitle = new TextBlock { Text = "DECODER", Margin = new Thickness(0) };
        ApplyStyle(decoderTitle, "FieldLabel");
        var decoderHint = new TextBlock
        {
            Text = "Built-in Morse decoder engine",
            FontSize = 10,
            Margin = new Thickness(0, 2, 0, 0),
        };
        ApplyStyle(decoderHint, "MutedText");
        decoderLabels.Children.Add(decoderTitle);
        decoderLabels.Children.Add(decoderHint);
        _enabledSwitch = new CheckBox
        {
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "Enable or disable the built-in Morse decoder",
        };
        ApplyStyle(_enabledSwitch, "ToggleSwitch");
        AutomationProperties.SetAutomationId(_enabledSwitch, "CwDecoderEnabledSwitch");
        AutomationProperties.SetName(_enabledSwitch, "CW decoder enabled");
        AutomationProperties.SetHelpText(_enabledSwitch, "Enable or disable the built-in Morse decoder engine.");
        _enabledSwitch.Checked += DecoderSwitch_Changed;
        _enabledSwitch.Unchecked += DecoderSwitch_Changed;
        Grid.SetColumn(decoderLabels, 0);
        Grid.SetColumn(_enabledSwitch, 1);
        decoderRow.Children.Add(decoderLabels);
        decoderRow.Children.Add(_enabledSwitch);
        decoderPanel.Children.Add(decoderRow);
        var visibilityHint = new TextBlock
        {
            Text = "Auto-opens for CW and NFM repeater identification; hidden on WFM, AM, USB and LSB.",
            FontSize = 10,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0),
        };
        ApplyStyle(visibilityHint, "MutedText");
        decoderPanel.Children.Add(visibilityHint);
        decoderCard.Child = decoderPanel;
        content.Children.Add(decoderCard);

        var settingsCard = new Border { Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(12) };
        ApplyStyle(settingsCard, "Card");
        var settingsPanel = new StackPanel();
        AddSliderBlock(settingsPanel, "CW PITCH", "CW pitch", "CwDecoderPitchValue",
            "CW demodulation and decoder tone pitch from 300 to 1200 Hz.",
            CwPolicy.MinPitchHz, CwPolicy.MaxPitchHz, CwPolicy.DefaultPitchHz, 5, 50, 5,
            out _pitchSlider, out _pitchValue);
        _pitchSlider.ValueChanged += PitchSlider_ValueChanged;
        AddSliderBlock(settingsPanel, "CW BANDWIDTH", "CW bandwidth", "CwDecoderBandwidthValue",
            "CW demodulation bandwidth from 50 to 2000 Hz. Available in CW mode.",
            CwPolicy.MinBandwidthHz, CwPolicy.MaxBandwidthHz, CwPolicy.DefaultBandwidthHz, 10, 50, 10,
            out _bandwidthSlider, out _bandwidthValue);
        _bandwidthSlider.ValueChanged += BandwidthSlider_ValueChanged;
        _bandwidthHint = new TextBlock
        {
            Text = "CW passband width",
            FontSize = 10,
            Margin = new Thickness(0, -2, 0, 8),
        };
        ApplyStyle(_bandwidthHint, "MutedText");
        AutomationProperties.SetAutomationId(_bandwidthHint, "CwBandwidthHint");
        settingsPanel.Children.Add(_bandwidthHint);
        AddSliderBlock(settingsPanel, "DECODER SPEED", "CW decoder speed", "CwDecoderWpmValue",
            "Morse decoding speed from 5 to 60 words per minute.",
            CwPolicy.MinWpm, CwPolicy.MaxWpm, CwPolicy.DefaultWpm, 1, 5, 1,
            out _wpmSlider, out _wpmValue);
        _wpmSlider.ValueChanged += WpmSlider_ValueChanged;
        AddSliderBlock(settingsPanel, "DECODE THRESHOLD", "CW decode threshold", "CwDecoderThresholdValue",
            "Decode threshold from 5 to 95 percent of nominal tone amplitude.",
            CwPolicy.MinThresholdPercent, CwPolicy.MaxThresholdPercent, CwPolicy.DefaultThresholdPercent, 1, 5, 1,
            out _thresholdSlider, out _thresholdValue);
        _thresholdSlider.ValueChanged += ThresholdSlider_ValueChanged;
        settingsCard.Child = settingsPanel;
        content.Children.Add(settingsCard);

        var outputCard = new Border { Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(12) };
        ApplyStyle(outputCard, "Card");
        var outputPanel = new StackPanel();
        var outputHeader = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        outputHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        outputHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var outputTitle = new TextBlock { Text = "DECODED TEXT", Margin = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        ApplyStyle(outputTitle, "FieldLabel");
        _charCountText = new TextBlock
        {
            Text = "0 chars",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ApplyStyle(_charCountText, "MutedText");
        AutomationProperties.SetAutomationId(_charCountText, "CwCharCountText");
        Grid.SetColumn(outputTitle, 0);
        Grid.SetColumn(_charCountText, 1);
        outputHeader.Children.Add(outputTitle);
        outputHeader.Children.Add(_charCountText);
        outputPanel.Children.Add(outputHeader);

        var outputBorder = new Border
        {
            MinHeight = 190,
            Padding = new Thickness(2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
        };
        outputBorder.SetResourceReference(Border.BackgroundProperty, "InputBrush");
        outputBorder.SetResourceReference(Border.BorderBrushProperty, "InputBorderBrush");
        _decodedText = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 14,
            Padding = new Thickness(8, 6, 8, 6),
            MinHeight = 184,
            IsReadOnlyCaretVisible = false,
        };
        _decodedText.SetResourceReference(TextBox.ForegroundProperty, "TextBrush");
        _decodedText.SetResourceReference(TextBox.CaretBrushProperty, "AccentBrush");
        _decodedText.SetResourceReference(TextBox.SelectionBrushProperty, "TextBoxSelectionBrush");
        AutomationProperties.SetAutomationId(_decodedText, "CwDecodedText");
        AutomationProperties.SetName(_decodedText, "Decoded CW text");
        AutomationProperties.SetHelpText(_decodedText, "Morse text decoded from the current CW or NFM audio.");
        outputBorder.Child = _decodedText;
        outputPanel.Children.Add(outputBorder);

        var buttonRow = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        buttonRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        buttonRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        buttonRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _copyStatus = new TextBlock
        {
            Text = string.Empty,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        ApplyStyle(_copyStatus, "MutedText");
        AutomationProperties.SetAutomationId(_copyStatus, "CwCopyStatus");
        var clearButton = new Button
        {
            Content = "Clear",
            Height = 28,
            Padding = new Thickness(12, 0, 12, 0),
            FontSize = 11,
            Margin = new Thickness(8, 0, 0, 0),
            ToolTip = "Clear decoded text",
        };
        ApplyStyle(clearButton, "SecondaryButton");
        AutomationProperties.SetAutomationId(clearButton, "CwClearButton");
        AutomationProperties.SetName(clearButton, "Clear decoded CW text");
        clearButton.Click += (_, _) =>
        {
            _copyStatus.Text = string.Empty;
            ClearRequested?.Invoke(this, EventArgs.Empty);
        };
        var copyButton = new Button
        {
            Content = "Copy",
            Height = 28,
            Padding = new Thickness(12, 0, 12, 0),
            FontSize = 11,
            Margin = new Thickness(6, 0, 0, 0),
            ToolTip = "Copy decoded text to the clipboard",
        };
        ApplyStyle(copyButton, "SecondaryButton");
        AutomationProperties.SetAutomationId(copyButton, "CwCopyButton");
        AutomationProperties.SetName(copyButton, "Copy decoded CW text");
        copyButton.Click += (_, _) =>
        {
            if (_decodedText.Text.Length == 0)
            {
                _copyStatus.Text = "Nothing to copy";
                return;
            }

            try
            {
                Clipboard.SetText(_decodedText.Text);
                _copyStatus.Text = "Copied to clipboard";
            }
            catch
            {
                _copyStatus.Text = "Clipboard unavailable";
            }
        };
        Grid.SetColumn(_copyStatus, 0);
        Grid.SetColumn(clearButton, 1);
        Grid.SetColumn(copyButton, 2);
        buttonRow.Children.Add(_copyStatus);
        buttonRow.Children.Add(clearButton);
        buttonRow.Children.Add(copyButton);
        outputPanel.Children.Add(buttonRow);
        outputCard.Child = outputPanel;
        content.Children.Add(outputCard);

        var footerHint = new TextBlock
        {
            Text = "Match CW pitch to the received tone. For NFM repeater identification, tune pitch to the repeater identifier tone.",
            FontSize = 10,
            TextWrapping = TextWrapping.Wrap,
        };
        ApplyStyle(footerHint, "MutedText");
        content.Children.Add(footerHint);

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Content = content,
        };
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);
        Content = root;

        UpdateLabels();
        Loaded += (_, _) => UiFontScale.ApplyToElement(this);
    }

    public void UpdateSettings(double pitchHz, double bandwidthHz, double wpm, double thresholdPercent, bool enabled, bool isCwMode)
    {
        _updating = true;
        _enabledSwitch.IsChecked = enabled;
        _pitchSlider.Value = CwPolicy.NormalizePitchHz(pitchHz);
        _bandwidthSlider.Value = CwPolicy.NormalizeBandwidthHz(bandwidthHz);
        _wpmSlider.Value = CwPolicy.NormalizeWpm(wpm);
        _thresholdSlider.Value = CwPolicy.NormalizeThresholdPercent(thresholdPercent);
        _bandwidthSlider.IsEnabled = isCwMode;
        _bandwidthSlider.ToolTip = isCwMode
            ? "CW passband width from 50 to 2000 Hz"
            : "Available in CW mode (NFM uses the main bandwidth control)";
        _bandwidthHint.Text = isCwMode
            ? "CW passband width"
            : "Available in CW mode; NFM uses the main bandwidth control";
        _updating = false;
        UpdateLabels();
    }

    public void UpdateDecoded(string text, bool keyed, bool signalPresent, int characters, bool enabled)
    {
        if (!string.Equals(_decodedText.Text, text, StringComparison.Ordinal))
        {
            _decodedText.Text = text;
            _decodedText.ScrollToEnd();
        }

        _charCountText.Text = characters == 1 ? "1 char" : $"{characters} chars";
        var status = !enabled
            ? "Decoder off"
            : keyed
                ? "Receiving"
                : signalPresent
                    ? "Tone detected"
                    : "Listening";
        _lastStatus = status;

        var wpm = CwPolicy.NormalizeWpm(_wpmSlider.Value);
        _headerStatus.Text = enabled
            ? $"{status} · {wpm.ToString("0", CultureInfo.InvariantCulture)} WPM"
            : "Off";
    }

    public void ClearDecodedText()
    {
        _decodedText.Text = string.Empty;
        _charCountText.Text = "0 chars";
        _copyStatus.Text = string.Empty;
    }

    public void ShowWindow(bool activate)
    {
        if (!_positioned)
        {
            PositionWindow();
            _positioned = true;
        }

        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        if (activate)
        {
            Activate();
        }
    }

    public void CloseForShutdown()
    {
        _allowClose = true;
        try
        {
            Hide();
            Close();
        }
        catch
        {
            // Best-effort cleanup on shutdown.
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
            HiddenByUser?.Invoke(this, EventArgs.Empty);
            return;
        }

        base.OnClosing(e);
    }

    private void PositionWindow()
    {
        var workArea = SystemParameters.WorkArea;
        var width = double.IsNaN(Width) ? 430 : Width;
        var height = double.IsNaN(Height) ? 650 : Height;
        double left;
        double top;
        if (Owner != null)
        {
            left = Owner.Left + Owner.Width - width - 36;
            top = Owner.Top + 96;
        }
        else
        {
            left = workArea.Right - width - 36;
            top = workArea.Top + 96;
        }

        left = Math.Clamp(left, workArea.Left + 8, Math.Max(workArea.Left + 8, workArea.Right - width - 8));
        top = Math.Clamp(top, workArea.Top + 8, Math.Max(workArea.Top + 8, workArea.Bottom - height - 8));
        Left = left;
        Top = top;
    }

    private void PitchSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updating) return;
        UpdateLabels();
        PitchChanged?.Invoke(this, CwPolicy.NormalizePitchHz(_pitchSlider.Value));
    }

    private void BandwidthSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updating) return;
        UpdateLabels();
        BandwidthChanged?.Invoke(this, CwPolicy.NormalizeBandwidthHz(_bandwidthSlider.Value));
    }

    private void WpmSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updating) return;
        UpdateLabels();
        WpmChanged?.Invoke(this, CwPolicy.NormalizeWpm(_wpmSlider.Value));
    }

    private void ThresholdSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updating) return;
        UpdateLabels();
        ThresholdChanged?.Invoke(this, CwPolicy.NormalizeThresholdPercent(_thresholdSlider.Value));
    }

    private void DecoderSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_updating) return;
        DecoderEnabledChanged?.Invoke(this, _enabledSwitch.IsChecked == true);
    }

    private void UpdateLabels()
    {
        _pitchValue.Text = CwPolicy.NormalizePitchHz(_pitchSlider.Value).ToString("0", CultureInfo.InvariantCulture) + " Hz";
        _bandwidthValue.Text = FormatBandwidth(CwPolicy.NormalizeBandwidthHz(_bandwidthSlider.Value));
        _wpmValue.Text = CwPolicy.NormalizeWpm(_wpmSlider.Value).ToString("0", CultureInfo.InvariantCulture) + " WPM";
        _thresholdValue.Text = CwPolicy.NormalizeThresholdPercent(_thresholdSlider.Value).ToString("0", CultureInfo.InvariantCulture) + "%";
        var enabled = _enabledSwitch.IsChecked == true;
        var wpm = CwPolicy.NormalizeWpm(_wpmSlider.Value);
        _headerStatus.Text = enabled
            ? $"{(_lastStatus.Length == 0 ? "Listening" : _lastStatus)} · {wpm.ToString("0", CultureInfo.InvariantCulture)} WPM"
            : "Off";
    }

    private static string FormatBandwidth(double bandwidthHz) =>
        bandwidthHz >= 1000.0
            ? (bandwidthHz / 1000.0).ToString("0.##", CultureInfo.InvariantCulture) + " kHz"
            : bandwidthHz.ToString("0", CultureInfo.InvariantCulture) + " Hz";

    private static void AddSliderBlock(
        Panel parent,
        string title,
        string automationName,
        string valueAutomationId,
        string helpText,
        double min,
        double max,
        double value,
        double smallChange,
        double largeChange,
        double tick,
        out Slider slider,
        out TextBlock valueLabel)
    {
        var header = new Grid();
        var label = new TextBlock { Text = title, Margin = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        ApplyStyle(label, "FieldLabel");
        valueLabel = new TextBlock
        {
            Text = string.Empty,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ApplyStyle(valueLabel, "ValueLabel");
        AutomationProperties.SetAutomationId(valueLabel, valueAutomationId);
        header.Children.Add(label);
        header.Children.Add(valueLabel);
        parent.Children.Add(header);

        slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            Value = value,
            SmallChange = smallChange,
            LargeChange = largeChange,
            IsSnapToTickEnabled = tick > 0,
            TickFrequency = tick > 0 ? tick : 1,
            Margin = new Thickness(0, 2, 0, 6),
        };
        ApplyStyle(slider, "DarkSlider");
        var sliderAutomationId = valueAutomationId.EndsWith("Value", StringComparison.Ordinal)
            ? valueAutomationId[..^5] + "Slider"
            : valueAutomationId + "Slider";
        AutomationProperties.SetAutomationId(slider, sliderAutomationId);
        AutomationProperties.SetName(slider, automationName);
        AutomationProperties.SetHelpText(slider, helpText);
        slider.ToolTip = helpText;
        parent.Children.Add(slider);
    }

    private static void ApplyStyle(FrameworkElement element, string key)
    {
        if (Application.Current?.TryFindResource(key) is Style style)
        {
            element.Style = style;
        }
    }
}
