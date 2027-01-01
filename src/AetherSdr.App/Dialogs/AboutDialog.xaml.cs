using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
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
        var exePath = Environment.ProcessPath;
        var productVersion = string.Empty;
        var fileVersion = string.Empty;
        var buildDate = DateTime.Now;
        if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
        {
            var info = FileVersionInfo.GetVersionInfo(exePath);
            productVersion = info.ProductVersion ?? string.Empty;
            fileVersion = info.FileVersion ?? string.Empty;
            buildDate = File.GetLastWriteTime(exePath);
        }

        if (string.IsNullOrWhiteSpace(productVersion))
        {
            var assembly = Assembly.GetExecutingAssembly();
            productVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? assembly.GetName().Version?.ToString()
                ?? "Unknown";
        }

        if (string.IsNullOrWhiteSpace(fileVersion))
        {
            fileVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "Unknown";
        }

        AboutVersionText.Text = productVersion;
        AboutBuildText.Text = fileVersion;
        AboutBuildDateText.Text = buildDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        AboutUserText.Text = Environment.UserName;
        AboutOsText.Text = RuntimeInformation.OSDescription;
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
