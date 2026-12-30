using System.Windows;
using System.Windows.Controls;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;

namespace AetherSdr.App.Dialogs;

public partial class PanelLayoutsDialog : Window
{
    private readonly List<string> _names;
    private readonly List<string> _deleted = new();

    public IReadOnlyList<string> DeletedNames => _deleted;

    public PanelLayoutsDialog(IReadOnlyList<string> names)
    {
        InitializeComponent();
        _names = names.ToList();
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            RefreshList();
            if (_names.Count > 0) PresetCombo.Focus();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void RefreshList()
    {
        var previous = PresetCombo.SelectedItem as string;
        PresetCombo.ItemsSource = null;
        PresetCombo.ItemsSource = _names;
        if (_names.Count == 0)
        {
            PresetCombo.SelectedIndex = -1;
            StatusText.Text = "No saved layouts.";
        }
        else
        {
            var index = previous != null ? _names.IndexOf(previous) : 0;
            PresetCombo.SelectedIndex = Math.Clamp(index, 0, _names.Count - 1);
        }

        UpdateState();
    }

    private void UpdateState()
    {
        DeleteButton.IsEnabled = _names.Count > 0 && PresetCombo.SelectedIndex >= 0;
    }

    private void PresetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateState();

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (PresetCombo.SelectedItem is not string name) return;
        _deleted.Add(name);
        _names.Remove(name);
        RefreshList();
        StatusText.Text = $"Deleted '{name}'.";
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
