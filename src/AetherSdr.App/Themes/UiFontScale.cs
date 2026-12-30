using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AetherSdr.App.Themes;

internal static class UiFontScale
{
    public static readonly int[] Presets = { 80, 90, 100, 110, 120, 130, 140, 150 };

    private static readonly DependencyProperty BaseFontSizeProperty =
        DependencyProperty.RegisterAttached("BaseFontSize", typeof(double), typeof(UiFontScale), new PropertyMetadata(double.NaN));

    private static double _scale = 1.0;
    private static bool _registered;

    public static double Scale => _scale;

    public static void Initialize()
    {
        if (_registered) return;
        _registered = true;
        EventManager.RegisterClassHandler(
            typeof(FrameworkElement),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnElementLoaded));
        EventManager.RegisterClassHandler(
            typeof(ToolTip),
            ToolTip.OpenedEvent,
            new RoutedEventHandler(OnPopupOpened));
        EventManager.RegisterClassHandler(
            typeof(ContextMenu),
            ContextMenu.OpenedEvent,
            new RoutedEventHandler(OnPopupOpened));
    }

    public static int NormalizePercent(int percent)
    {
        if (percent <= 0) return 100;
        var clamped = Math.Clamp(percent, Presets[0], Presets[^1]);
        var best = Presets[0];
        foreach (var preset in Presets)
        {
            if (Math.Abs(preset - clamped) < Math.Abs(best - clamped)) best = preset;
        }

        return best;
    }

    public static void Apply(double scale)
    {
        _scale = Math.Clamp(scale, 0.5, 2.0);
        Initialize();
        if (Application.Current == null) return;

        var visited = new HashSet<DependencyObject>();
        foreach (Window window in Application.Current.Windows)
        {
            ScaleTree(window, visited);
        }
    }

    public static void ApplyToElement(FrameworkElement? element)
    {
        if (element == null) return;
        Initialize();
        ScaleTree(element, new HashSet<DependencyObject>());
    }

    private static void OnElementLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            ScaleElement(element, _scale);
        }
    }

    private static void OnPopupOpened(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            ApplyToElement(element);
        }
    }

    private static void ScaleTree(DependencyObject node, HashSet<DependencyObject> visited)
    {
        if (!visited.Add(node)) return;
        if (node is FrameworkElement element)
        {
            ScaleElement(element, _scale);
        }

        if (node is Visual)
        {
            var visualCount = VisualTreeHelper.GetChildrenCount(node);
            for (var i = 0; i < visualCount; i++)
            {
                ScaleTree(VisualTreeHelper.GetChild(node, i), visited);
            }
        }

        foreach (var child in LogicalTreeHelper.GetChildren(node))
        {
            if (child is DependencyObject dependencyObject)
            {
                ScaleTree(dependencyObject, visited);
            }
        }
    }

    private static void ScaleElement(FrameworkElement element, double scale)
    {
        var fontSizeProperty = GetFontSizeProperty(element);
        if (fontSizeProperty == null) return;

        var local = element.ReadLocalValue(fontSizeProperty);
        if (local != DependencyProperty.UnsetValue && local is not double) return;

        var baseSize = GetOrCaptureBaseSize(element, fontSizeProperty);
        if (double.IsNaN(baseSize)) return;

        var target = baseSize * scale;
        var current = (double)element.GetValue(fontSizeProperty);
        if (Math.Abs(current - target) > 0.001)
        {
            element.SetValue(fontSizeProperty, target);
        }
    }

    private static double GetOrCaptureBaseSize(FrameworkElement element, DependencyProperty fontSizeProperty)
    {
        if (element.ReadLocalValue(BaseFontSizeProperty) is double stored) return stored;

        var local = element.ReadLocalValue(fontSizeProperty);
        double baseSize;
        if (local is double localValue)
        {
            baseSize = localValue;
        }
        else if (local != DependencyProperty.UnsetValue)
        {
            return double.NaN;
        }
        else if (StyleSetsFontSize(element, fontSizeProperty))
        {
            baseSize = (double)element.GetValue(fontSizeProperty);
        }
        else
        {
            var parent = FindFontSizeAncestor(element);
            if (parent != null)
            {
                var parentBase = GetOrCaptureBaseSize(parent, GetFontSizeProperty(parent)!);
                baseSize = double.IsNaN(parentBase) ? (double)element.GetValue(fontSizeProperty) : parentBase;
            }
            else
            {
                baseSize = (double)element.GetValue(fontSizeProperty);
            }
        }

        element.SetValue(BaseFontSizeProperty, baseSize);
        return baseSize;
    }

    private static FrameworkElement? FindFontSizeAncestor(FrameworkElement element)
    {
        var current = VisualTreeHelper.GetParent(element);
        while (current != null)
        {
            if (current is Control || current is TextBlock) return (FrameworkElement)current;
            current = VisualTreeHelper.GetParent(current);
        }

        current = LogicalTreeHelper.GetParent(element);
        while (current != null)
        {
            if (current is Control || current is TextBlock) return (FrameworkElement)current;
            current = LogicalTreeHelper.GetParent(current);
        }

        return null;
    }

    private static bool StyleSetsFontSize(FrameworkElement element, DependencyProperty fontSizeProperty)
    {
        var style = element switch
        {
            Control control => control.Style,
            TextBlock textBlock => textBlock.Style,
            _ => null,
        };

        while (style != null)
        {
            foreach (var setter in style.Setters)
            {
                if (setter is Setter { Property: var property } && property == fontSizeProperty)
                {
                    return true;
                }
            }

            style = style.BasedOn;
        }

        return false;
    }

    private static DependencyProperty? GetFontSizeProperty(FrameworkElement element) => element switch
    {
        Control => Control.FontSizeProperty,
        TextBlock => TextBlock.FontSizeProperty,
        _ => null,
    };
}
