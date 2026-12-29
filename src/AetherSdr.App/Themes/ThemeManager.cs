using System.Windows;
using System.Windows.Media;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Themes;

public static class ThemeManager
{
    private readonly record struct ThemeColor(string Dark, string Light, string HighContrast);

    private static readonly Dictionary<string, ThemeColor> Palette = new(StringComparer.Ordinal)
    {
        ["BgBrush"] = new("#0B0F17", "#F3F6FB", "#000000"),
        ["PanelBrush"] = new("#111824", "#FFFFFF", "#000000"),
        ["CardBrush"] = new("#121A27", "#FFFFFF", "#000000"),
        ["CardBorderBrush"] = new("#1F2B3E", "#D5DEEA", "#FFFFFF"),
        ["InputBrush"] = new("#0C121C", "#FFFFFF", "#000000"),
        ["InputBorderBrush"] = new("#26344A", "#B9C6D8", "#FFFFFF"),
        ["TextBrush"] = new("#E8EFF9", "#162033", "#FFFFFF"),
        ["MutedBrush"] = new("#8494AD", "#53657E", "#FFFF00"),
        ["DimBrush"] = new("#5E6D85", "#6B7C94", "#00FFFF"),
        ["AccentBrush"] = new("#4DE8FF", "#0077B6", "#00FFFF"),
        ["AccentDimBrush"] = new("#1B3A49", "#DCEFF8", "#003333"),
        ["AmberBrush"] = new("#FFB454", "#B45309", "#FFFF00"),
        ["GreenBrush"] = new("#4ADE80", "#15803D", "#00FF00"),
        ["RedBrush"] = new("#F87171", "#DC2626", "#FF0000"),
        ["RedDimBrush"] = new("#3A1A22", "#FEE2E2", "#330000"),
        ["TrackBrush"] = new("#263247", "#D7E1EE", "#333333"),
        ["HoverBrush"] = new("#1B2638", "#E8EEF7", "#333333"),

        ["PrimaryButtonForegroundBrush"] = new("#061018", "#FFFFFF", "#000000"),
        ["PrimaryButtonHoverBrush"] = new("#86F1FF", "#0B8BCB", "#66FFFF"),
        ["PrimaryButtonPressedBrush"] = new("#2BC8E0", "#005F91", "#00CCCC"),
        ["SecondaryButtonBrush"] = new("#182233", "#FFFFFF", "#000000"),
        ["SecondaryButtonBorderBrush"] = new("#2A3A52", "#C3D0E0", "#FFFFFF"),
        ["SecondaryButtonHoverBrush"] = new("#223049", "#EEF4FB", "#333333"),
        ["SecondaryButtonHoverBorderBrush"] = new("#3A5272", "#9FB5CF", "#FFFF00"),
        ["DangerButtonBrush"] = new("#2E1820", "#FEE2E2", "#000000"),
        ["DangerButtonBorderBrush"] = new("#6E2C3A", "#F0A3A3", "#FF0000"),
        ["DangerButtonForegroundBrush"] = new("#FFB4B4", "#991B1B", "#FFFFFF"),
        ["DangerButtonHoverBrush"] = new("#42202B", "#FECACA", "#550000"),
        ["DangerButtonHoverBorderBrush"] = new("#A33D4E", "#DC2626", "#FF0000"),
        ["DangerButtonPressedBrush"] = new("#55242F", "#FCA5A5", "#880000"),
        ["IconButtonHoverBrush"] = new("#1E2A3D", "#EEF4FB", "#333333"),
        ["IconButtonPressedBrush"] = new("#26364D", "#DCEFF8", "#555555"),
        ["BandButtonBrush"] = new("#0E1520", "#F7FAFD", "#000000"),
        ["BandButtonBorderBrush"] = new("#223047", "#D5DEEA", "#FFFFFF"),
        ["BandButtonHoverBrush"] = new("#162233", "#E8EEF7", "#333333"),
        ["BandButtonHoverBorderBrush"] = new("#3A5A78", "#9FB5CF", "#FFFF00"),
        ["SegmentedForegroundBrush"] = new("#9FB0C8", "#3B4A60", "#FFFFFF"),
        ["SegmentedHoverBrush"] = new("#182233", "#EEF4FB", "#333333"),
        ["SegmentedCheckedBrush"] = new("#1B3A49", "#DCEFF8", "#003333"),
        ["SegmentedCheckedBorderBrush"] = new("#2F6E82", "#7CB8D9", "#00FFFF"),
        ["ToggleTrackBrush"] = new("#263247", "#CBD7E6", "#333333"),
        ["ToggleTrackBorderBrush"] = new("#33445E", "#B4C2D4", "#FFFFFF"),
        ["ToggleThumbBrush"] = new("#9FB0C8", "#FFFFFF", "#FFFFFF"),
        ["ToggleCheckedTrackBrush"] = new("#1E5A6B", "#B8E2F4", "#003333"),
        ["ToggleCheckedBorderBrush"] = new("#4DE8FF", "#0077B6", "#00FFFF"),
        ["ToggleCheckedThumbBrush"] = new("#4DE8FF", "#0077B6", "#00FFFF"),
        ["RecordCheckedBrush"] = new("#3A1A22", "#FEE2E2", "#330000"),
        ["RecordCheckedBorderBrush"] = new("#F87171", "#DC2626", "#FF0000"),
        ["RecordCheckedForegroundBrush"] = new("#FFB4B4", "#991B1B", "#FFFFFF"),
        ["ScanCheckedBrush"] = new("#3A2A14", "#FEF3C7", "#333300"),
        ["ScanCheckedBorderBrush"] = new("#FFB454", "#B45309", "#FFFF00"),
        ["ScanCheckedForegroundBrush"] = new("#FFD9A8", "#92400E", "#FFFF00"),
        ["SliderThumbBrush"] = new("#4DE8FF", "#0077B6", "#00FFFF"),
        ["SliderThumbBorderBrush"] = new("#0B0F17", "#FFFFFF", "#000000"),
        ["SliderThumbHoverBrush"] = new("#8AF3FF", "#0B8BCB", "#66FFFF"),
        ["SliderThumbDragBrush"] = new("#FFFFFF", "#162033", "#FFFFFF"),
        ["SliderTrackFillBrush"] = new("#4DE8FF", "#0077B6", "#00FFFF"),
        ["SliderTrackEmptyBrush"] = new("#263247", "#D7E1EE", "#333333"),
        ["ComboPopupBrush"] = new("#141C2A", "#FFFFFF", "#000000"),
        ["ComboPopupBorderBrush"] = new("#2A3A52", "#C3D0E0", "#FFFFFF"),
        ["ComboItemHoverBrush"] = new("#1E2A3D", "#EEF4FB", "#333333"),
        ["ComboItemSelectedBrush"] = new("#1B3A49", "#DCEFF8", "#003333"),
        ["ComboItemSelectedForegroundBrush"] = new("#4DE8FF", "#0077B6", "#00FFFF"),
        ["ComboArrowBrush"] = new("#8494AD", "#53657E", "#FFFFFF"),
        ["TextBoxWatermarkBrush"] = new("#4F5F78", "#8A99AD", "#AAAAAA"),
        ["TextBoxSelectionBrush"] = new("#2F6E82", "#B8E2F4", "#006666"),
        ["ScrollBarThumbBrush"] = new("#2A3850", "#B9C6D8", "#666666"),
        ["ScrollBarThumbHoverBrush"] = new("#3A4C68", "#8FA5BF", "#AAAAAA"),
        ["ToolTipBackgroundBrush"] = new("#1A2434", "#FFFFFF", "#000000"),
        ["ToolTipBorderBrush"] = new("#2A3A52", "#C3D0E0", "#FFFFFF"),
        ["ToastBackgroundBrush"] = new("#1A2434", "#FFFFFF", "#000000"),
        ["ToastBorderBrush"] = new("#2A3A52", "#C3D0E0", "#FFFFFF"),
        ["ToastErrorBackgroundBrush"] = new("#3A1A22", "#FEE2E2", "#330000"),
        ["ToastErrorBorderBrush"] = new("#F87171", "#DC2626", "#FF0000"),
        ["FullScreenHudBackgroundBrush"] = new("#CC0D131E", "#CCFFFFFF", "#E6000000"),
        ["FullScreenHudBorderBrush"] = new("#2A3A52", "#C3D0E0", "#FFFFFF"),
        ["TopBarBrush"] = new("#0D131E", "#FFFFFF", "#000000"),
        ["TopBarBorderBrush"] = new("#1C283A", "#D5DEEA", "#FFFFFF"),
        ["StatusBarBrush"] = new("#0A0E15", "#E9EEF6", "#000000"),
        ["StatusBarBorderBrush"] = new("#1A2434", "#D5DEEA", "#FFFFFF"),
        ["CenterPanelBrush"] = new("#0D131D", "#FFFFFF", "#000000"),
        ["DisplayControlsBrush"] = new("#0C121C", "#F7FAFD", "#000000"),
        ["PillBrush"] = new("#101A26", "#EEF3FA", "#000000"),
        ["PillBorderBrush"] = new("#223047", "#D5DEEA", "#FFFFFF"),
        ["DividerBrush"] = new("#243247", "#D5DEEA", "#FFFFFF"),
        ["BadgeBorderBrush"] = new("#2F6E82", "#7CB8D9", "#FFFF00"),
        ["MiniViewBackgroundBrush"] = new("#0B0F17", "#F3F6FB", "#000000"),
        ["MiniViewCardBrush"] = new("#0D131D", "#FFFFFF", "#000000"),
        ["RecordDotBrush"] = new("#FFFFFF", "#FFFFFF", "#FFFFFF"),

        ["DisplayBackgroundBrush"] = new("#0A1019", "#F3F6FB", "#000000"),
        ["DisplayAxisBrush"] = new("#8494AD", "#53657E", "#FFFFFF"),
        ["DisplayTooltipBackgroundBrush"] = new("#0E1624", "#FFFFFF", "#000000"),
        ["DisplayTooltipTextBrush"] = new("#E8EFF9", "#162033", "#FFFFFF"),
        ["DisplayTooltipBorderBrush"] = new("#2A3A52", "#C3D0E0", "#FFFFFF"),
        ["DisplayStoppedOverlayBrush"] = new("#A5060A10", "#B3F3F6FB", "#CC000000"),
        ["DisplayStoppedTitleBrush"] = new("#E8EFF9", "#162033", "#FFFFFF"),
        ["DisplayStoppedSubtitleBrush"] = new("#8494AD", "#53657E", "#FFFF00"),
        ["DisplayGridBrush"] = new("#10FFFFFF", "#1A162033", "#33FFFFFF"),
        ["DisplayVerticalGridBrush"] = new("#0CFFFFFF", "#14162033", "#22FFFFFF"),
        ["DisplayCenterBrush"] = new("#22FFFFFF", "#33162033", "#55FFFFFF"),
        ["DisplayVfoBandBrush"] = new("#46FFB454", "#33B45309", "#33FFFF00"),
        ["DisplayWaterfallBorderBrush"] = new("#12FFFFFF", "#33162033", "#33FFFFFF"),
        ["DisplayHoverBrush"] = new("#46FFFFFF", "#66162033", "#88FFFFFF"),
        ["DisplayPillBorderBrush"] = new("#96FFB454", "#CCB45309", "#FFFFFF"),
        ["DisplayAmberTextBrush"] = new("#FFD9A8", "#92400E", "#FFFF00"),
        ["DisplayAmberPillBrush"] = new("#1A1408", "#FEF3C7", "#000000"),
        ["SignalLowBrush"] = new("#4ADE80", "#15803D", "#00FF00"),
        ["SignalMidBrush"] = new("#FFB454", "#B45309", "#FFFF00"),
        ["SignalHighBrush"] = new("#F87171", "#DC2626", "#FF0000"),
        ["SignalUnlitBrush"] = new("#1E2A3D", "#D7E1EE", "#333333"),
    };

    private static readonly Dictionary<string, ThemeColor> ColorPalette = new(StringComparer.Ordinal)
    {
        ["BackgroundGradientStartColor"] = new("#153B4D", "#EAF2FB", "#000000"),
        ["BackgroundGradientEndColor"] = new("#0B0F17", "#F3F6FB", "#000000"),
        ["LogoGradientStartColor"] = new("#143E56", "#D6ECF8", "#000000"),
        ["LogoGradientEndColor"] = new("#06101C", "#FFFFFF", "#000000"),
        ["DisplaySpectrumTopColor"] = new("#0E1725", "#FFFFFF", "#000000"),
        ["DisplaySpectrumBottomColor"] = new("#090F18", "#EAF0F8", "#000000"),
    };

    private readonly record struct AccentColors(string Dark, string Light, string HighContrast);

    private static readonly Dictionary<AppAccent, AccentColors> AccentPalette = new()
    {
        [AppAccent.Cyan] = new("#4DE8FF", "#0077B6", "#00FFFF"),
        [AppAccent.Blue] = new("#6EA8FF", "#1D4ED8", "#4DA6FF"),
        [AppAccent.Purple] = new("#B794FF", "#6D28D9", "#CC99FF"),
        [AppAccent.Pink] = new("#FF7AC8", "#BE185D", "#FF80C8"),
        [AppAccent.Red] = new("#FF7B7B", "#B91C1C", "#FF6666"),
        [AppAccent.Orange] = new("#FFA45C", "#C2410C", "#FFA040"),
        [AppAccent.Yellow] = new("#FFD75E", "#A16207", "#FFFF00"),
        [AppAccent.Green] = new("#4ADE80", "#15803D", "#00FF00"),
    };

    public static AppTheme Current { get; private set; } = AppTheme.Dark;

    public static AppAccent CurrentAccent { get; private set; } = AppAccent.Cyan;

    public static event Action? ThemeChanged;

    public static void Apply(AppTheme theme) => Apply(theme, CurrentAccent);

    public static void ApplyAccent(AppAccent accent) => Apply(Current, accent);

    public static void Apply(AppTheme theme, AppAccent accent)
    {
        Current = theme;
        CurrentAccent = accent;
        var resources = Application.Current?.Resources;
        if (resources == null) return;

        foreach (var (key, colors) in Palette)
        {
            SetBrush(resources, key, Parse(colors, theme));
        }

        foreach (var (key, colors) in ColorPalette)
        {
            resources[key] = Parse(colors, theme);
        }

        ApplyAccent(resources, theme, accent);
        ThemeChanged?.Invoke();
    }

    private static void ApplyAccent(ResourceDictionary resources, AppTheme theme, AppAccent accent)
    {
        var accentColor = ParseAccent(accent, theme);
        var background = Parse(Palette["BgBrush"], theme);
        var text = Parse(Palette["TextBrush"], theme);
        var isLight = theme == AppTheme.Light;
        var isHighContrast = theme == AppTheme.HighContrast;

        var dimFactor = isHighContrast ? 0.20 : isLight ? 0.14 : 0.20;
        var hoverFactor = isHighContrast ? 0.40 : isLight ? 0.12 : 0.35;
        var pressedFactor = isHighContrast ? 0.20 : isLight ? 0.20 : 0.18;
        var trackFactor = isHighContrast ? 0.20 : isLight ? 0.28 : 0.35;
        var selectionFactor = isHighContrast ? 0.40 : isLight ? 0.28 : 0.45;
        var borderFactor = isHighContrast ? 1.0 : isLight ? 0.50 : 0.45;
        var gradientFactor = isHighContrast ? 0.0 : isLight ? 0.04 : 0.18;
        var logoFactor = isHighContrast ? 0.0 : isLight ? 0.16 : 0.22;

        resources["AccentColor"] = accentColor;
        SetBrush(resources, "AccentBrush", accentColor);
        SetBrush(resources, "AccentDimBrush", Blend(accentColor, background, dimFactor));
        SetBrush(resources, "PrimaryButtonForegroundBrush", ContrastForeground(accentColor));
        SetBrush(resources, "PrimaryButtonHoverBrush", Blend(accentColor, Colors.White, hoverFactor));
        SetBrush(resources, "PrimaryButtonPressedBrush", Blend(accentColor, Colors.Black, pressedFactor));
        SetBrush(resources, "SegmentedCheckedBrush", Blend(accentColor, background, dimFactor));
        SetBrush(resources, "SegmentedCheckedBorderBrush", Blend(accentColor, background, borderFactor));
        SetBrush(resources, "ToggleCheckedTrackBrush", Blend(accentColor, background, trackFactor));
        SetBrush(resources, "ToggleCheckedBorderBrush", accentColor);
        SetBrush(resources, "ToggleCheckedThumbBrush", accentColor);
        SetBrush(resources, "SliderThumbBrush", accentColor);
        SetBrush(resources, "SliderThumbBorderBrush", background);
        SetBrush(resources, "SliderThumbHoverBrush", Blend(accentColor, Colors.White, hoverFactor));
        SetBrush(resources, "SliderThumbDragBrush", text);
        SetBrush(resources, "SliderTrackFillBrush", accentColor);
        SetBrush(resources, "ComboItemSelectedBrush", Blend(accentColor, background, dimFactor));
        SetBrush(resources, "ComboItemSelectedForegroundBrush", accentColor);
        SetBrush(resources, "TextBoxSelectionBrush", Blend(accentColor, background, selectionFactor));
        SetBrush(resources, "BadgeBorderBrush", Blend(accentColor, background, borderFactor));
        resources["BackgroundGradientStartColor"] = Blend(accentColor, background, gradientFactor);
        resources["LogoGradientStartColor"] = Blend(accentColor, isLight ? Colors.White : background, logoFactor);
    }

    private static void SetBrush(ResourceDictionary resources, string key, Color color)
    {
        if (resources[key] is SolidColorBrush brush && !brush.IsFrozen)
        {
            brush.Color = color;
        }
        else
        {
            resources[key] = new SolidColorBrush(color);
        }
    }

    public static Color GetColor(string key)
    {
        if (Application.Current?.Resources[key] is Color color) return color;
        if (Application.Current?.Resources[key] is SolidColorBrush brush) return brush.Color;
        return Colors.Transparent;
    }

    public static Brush GetBrush(string key)
    {
        if (Application.Current?.Resources[key] is Brush brush) return brush;
        return Brushes.Transparent;
    }

    public static string DisplayName(AppTheme theme) => theme switch
    {
        AppTheme.Light => "Light",
        AppTheme.HighContrast => "High contrast",
        _ => "Dark",
    };

    public static string DisplayAccentName(AppAccent accent) => accent switch
    {
        AppAccent.Blue => "Blue",
        AppAccent.Purple => "Purple",
        AppAccent.Pink => "Pink",
        AppAccent.Red => "Red",
        AppAccent.Orange => "Orange",
        AppAccent.Yellow => "Yellow",
        AppAccent.Green => "Green",
        _ => "Cyan",
    };

    private static Color Parse(ThemeColor colors, AppTheme theme)
    {
        var text = theme switch
        {
            AppTheme.Light => colors.Light,
            AppTheme.HighContrast => colors.HighContrast,
            _ => colors.Dark,
        };
        return (Color)ColorConverter.ConvertFromString(text)!;
    }

    private static Color ParseAccent(AppAccent accent, AppTheme theme)
    {
        var colors = AccentPalette.TryGetValue(accent, out var entry) ? entry : AccentPalette[AppAccent.Cyan];
        var text = theme switch
        {
            AppTheme.Light => colors.Light,
            AppTheme.HighContrast => colors.HighContrast,
            _ => colors.Dark,
        };
        return (Color)ColorConverter.ConvertFromString(text)!;
    }

    private static Color Blend(Color from, Color to, double amount)
    {
        amount = Math.Clamp(amount, 0.0, 1.0);
        return Color.FromRgb(
            (byte)Math.Round(from.R + (to.R - from.R) * amount),
            (byte)Math.Round(from.G + (to.G - from.G) * amount),
            (byte)Math.Round(from.B + (to.B - from.B) * amount));
    }

    private static Color ContrastForeground(Color accent)
    {
        var luminance = RelativeLuminance(accent);
        var contrastWithBlack = (luminance + 0.05) / 0.05;
        var contrastWithWhite = 1.05 / (luminance + 0.05);
        return contrastWithBlack >= contrastWithWhite ? Colors.Black : Colors.White;
    }

    private static double RelativeLuminance(Color color)
    {
        static double Linear(byte channel)
        {
            var value = channel / 255.0;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }
}
