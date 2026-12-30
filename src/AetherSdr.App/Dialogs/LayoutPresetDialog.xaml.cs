using System.Windows;
using System.Windows.Input;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Dialogs;

public partial class LayoutPresetDialog : Window
{
    public string PresetName { get; private set; } = string.Empty;

    public LayoutPresetDialog(string initialName)
    {
        InitializeComponent();
        PresetNameBox.Text = initialName;
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            PresetNameBox.Focus();
            PresetNameBox.SelectAll();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e) => Accept();

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void PresetNameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Accept();
            e.Handled = true;
        }
    }

    private void Accept()
    {
        var name = PanelLayoutPresetStore.NormalizeName(PresetNameBox.Text);
        if (name.Length == 0)
        {
            ValidationText.Text = "Enter a layout name.";
            ValidationText.Visibility = Visibility.Visible;
            PresetNameBox.Focus();
            return;
        }

        PresetName = name;
        DialogResult = true;
    }

    public static string? Show(Window? owner, string initialName)
    {
        var dialog = new LayoutPresetDialog(initialName);
        if (owner != null && owner.IsVisible)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        return dialog.ShowDialog() == true ? dialog.PresetName : null;
    }
}
