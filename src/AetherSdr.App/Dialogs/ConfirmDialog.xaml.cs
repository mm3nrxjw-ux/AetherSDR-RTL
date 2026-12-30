using System.Windows;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;

namespace AetherSdr.App.Dialogs;

public partial class ConfirmDialog : Window
{
    public ConfirmDialog(string title, string message, string confirmLabel)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmLabel;
        System.Windows.Automation.AutomationProperties.SetHelpText(ConfirmButton, $"{confirmLabel} and continue.");
        System.Windows.Automation.AutomationProperties.SetHelpText(CancelButton, "Close this dialog without making changes.");
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            CancelButton.Focus();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    public static bool Show(Window? owner, string title, string message, string confirmLabel)
    {
        var dialog = new ConfirmDialog(title, message, confirmLabel);
        if (owner != null && owner.IsVisible)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        return dialog.ShowDialog() == true;
    }
}
