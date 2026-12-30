using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AetherSdr.App.Input;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Dialogs;

public partial class ShortcutEditorDialog : Window
{
    private sealed record RowRefs(Border Row, TextBlock ValueText, Button ChangeButton, Button ResetButton);

    private readonly Dictionary<ShortcutAction, string> _working;
    private readonly Dictionary<ShortcutAction, RowRefs> _rows = new();
    private ShortcutAction? _capturing;

    public IReadOnlyDictionary<ShortcutAction, string> Result { get; private set; }

    public ShortcutEditorDialog(IReadOnlyDictionary<ShortcutAction, string> current)
    {
        InitializeComponent();
        _working = KeyboardShortcuts.Normalize(current.ToDictionary(pair => pair.Key, pair => (string?)pair.Value));
        Result = new Dictionary<ShortcutAction, string>(_working);
        BuildRows();
        RefreshRows();
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            Focus();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void BuildRows()
    {
        foreach (var definition in KeyboardShortcuts.All)
        {
            var row = new Border
            {
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 8),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
            };
            row.SetResourceReference(Border.BackgroundProperty, "CardBrush");
            row.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
            AutomationProperties.SetAutomationId(row, $"ShortcutRow_{definition.Key}");

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var label = new TextBlock
            {
                Text = definition.Label,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 12, 0),
            };
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

            var valueBorder = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 4, 10, 4),
                MinWidth = 120,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
            };
            valueBorder.SetResourceReference(Border.BackgroundProperty, "InputBrush");
            valueBorder.SetResourceReference(Border.BorderBrushProperty, "InputBorderBrush");

            var valueText = new TextBlock
            {
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            valueText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            AutomationProperties.SetAutomationId(valueText, $"ShortcutValue_{definition.Key}");
            AutomationProperties.SetHelpText(valueText, $"Current shortcut for {definition.Label}.");
            valueBorder.Child = valueText;

            var changeButton = new Button
            {
                Content = "Change",
                Style = (Style)FindResource("SecondaryButton"),
                MinWidth = 88,
                Padding = new Thickness(10, 5, 10, 5),
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 6, 0),
            };
            AutomationProperties.SetAutomationId(changeButton, $"ShortcutChange_{definition.Key}");
            AutomationProperties.SetName(changeButton, $"Change shortcut for {definition.Label}");
            AutomationProperties.SetHelpText(changeButton, "Select, then press the new key combination. Escape cancels.");
            changeButton.Click += (_, _) => BeginCapture(definition.Action);

            var resetButton = new Button
            {
                Content = "Reset",
                Style = (Style)FindResource("SecondaryButton"),
                MinWidth = 72,
                Padding = new Thickness(10, 5, 10, 5),
                FontSize = 11.5,
            };
            AutomationProperties.SetAutomationId(resetButton, $"ShortcutReset_{definition.Key}");
            AutomationProperties.SetName(resetButton, $"Reset shortcut for {definition.Label}");
            AutomationProperties.SetHelpText(resetButton, $"Restore the default shortcut {definition.DefaultShortcut}.");
            resetButton.Click += (_, _) => ResetRow(definition.Action);

            Grid.SetColumn(label, 0);
            Grid.SetColumn(valueBorder, 1);
            Grid.SetColumn(changeButton, 2);
            Grid.SetColumn(resetButton, 3);
            grid.Children.Add(label);
            grid.Children.Add(valueBorder);
            grid.Children.Add(changeButton);
            grid.Children.Add(resetButton);
            row.Child = grid;

            _rows[definition.Action] = new RowRefs(row, valueText, changeButton, resetButton);
            RowsPanel.Children.Add(row);
        }
    }

    private void RefreshRows()
    {
        foreach (var definition in KeyboardShortcuts.All)
        {
            var refs = _rows[definition.Action];
            var shortcut = _working.TryGetValue(definition.Action, out var value) ? value : string.Empty;
            refs.ValueText.Text = string.IsNullOrEmpty(shortcut) ? "Unassigned" : shortcut;
            refs.ChangeButton.Content = _capturing == definition.Action ? "Press keys..." : "Change";
            refs.ResetButton.IsEnabled = !string.Equals(shortcut, definition.DefaultShortcut, StringComparison.OrdinalIgnoreCase);
            if (_capturing == definition.Action)
            {
                refs.Row.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            }
            else
            {
                refs.Row.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
            }
        }
    }

    private void BeginCapture(ShortcutAction action)
    {
        _capturing = action;
        var definition = KeyboardShortcuts.Get(action);
        SetStatus($"Press a shortcut for {definition.Label}. Escape cancels.", error: false);
        RefreshRows();
        Focus();
    }

    private void CancelCapture()
    {
        if (_capturing == null) return;
        _capturing = null;
        SetStatus("Capture cancelled.", error: false);
        RefreshRows();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_capturing is not { } action) return;
        e.Handled = true;
        var key = ShortcutGesture.EffectiveKey(e);
        if (key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            CancelCapture();
            return;
        }

        if (ShortcutGesture.IsModifierKey(key))
        {
            SetStatus("Hold modifiers and press a key. Escape cancels.", error: false);
            return;
        }

        if (!ShortcutGesture.TryGetShortcut(e, out var shortcut, out var error))
        {
            SetStatus(error, error: true);
            return;
        }

        var conflict = KeyboardShortcuts.FindConflict(_working, action, shortcut);
        if (conflict != null)
        {
            SetStatus($"{shortcut} is already assigned to {conflict.Label}.", error: true);
            return;
        }

        _working[action] = shortcut;
        _capturing = null;
        SetStatus($"{KeyboardShortcuts.Get(action).Label}: {shortcut}. Select Save to apply.", error: false);
        RefreshRows();
    }

    private void ResetRow(ShortcutAction action)
    {
        var definition = KeyboardShortcuts.Get(action);
        var conflict = KeyboardShortcuts.FindConflict(_working, action, definition.DefaultShortcut);
        if (conflict != null)
        {
            SetStatus($"Default shortcut {definition.DefaultShortcut} is already assigned to {conflict.Label}.", error: true);
            return;
        }

        _working[action] = definition.DefaultShortcut;
        _capturing = null;
        SetStatus($"{definition.Label} reset to {definition.DefaultShortcut}. Select Save to apply.", error: false);
        RefreshRows();
    }

    private void ResetAllButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var definition in KeyboardShortcuts.All)
        {
            _working[definition.Action] = definition.DefaultShortcut;
        }

        _capturing = null;
        SetStatus("All shortcuts reset to defaults. Select Save to apply.", error: false);
        RefreshRows();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        _capturing = null;
        Result = new Dictionary<ShortcutAction, string>(_working);
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void SetStatus(string message, bool error)
    {
        StatusText.Text = message;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, error ? "RedBrush" : "MutedBrush");
    }

    public static IReadOnlyDictionary<ShortcutAction, string>? Show(
        Window? owner,
        IReadOnlyDictionary<ShortcutAction, string> current)
    {
        var dialog = new ShortcutEditorDialog(current);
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
