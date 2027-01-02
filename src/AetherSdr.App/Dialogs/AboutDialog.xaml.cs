using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Logging;

namespace AetherSdr.App.Dialogs;

public partial class AboutDialog : Window
{
    public AboutDialog()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            PopulateInfo();
        };
    }

    public static void Show(Window owner)
    {
        var dialog = new AboutDialog { Owner = owner };
        dialog.ShowDialog();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void PopulateInfo()
    {
        AboutVersionText.Text = AppBuildInfo.Version;
        AboutBuildText.Text = AppBuildInfo.BuildNumber;
        AboutBuildDateText.Text = AppBuildInfo.BuildDate;
        AboutUserText.Text = AppBuildInfo.LocalUser;
        AboutOsText.Text = AppBuildInfo.OperatingSystem;
    }

    private void GithubLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Warning("Could not open GitHub link", ex);
        }

        e.Handled = true;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
