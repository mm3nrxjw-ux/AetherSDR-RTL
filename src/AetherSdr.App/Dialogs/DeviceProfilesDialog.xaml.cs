using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Settings;
using Microsoft.Win32;

namespace AetherSdr.App.Dialogs;

public sealed record DeviceProfileDialogResult(
    string? LoadProfilePath,
    string StartupProfile,
    bool AutoSelectByBand = false,
    bool AutoSelectBySerial = false);

public partial class DeviceProfilesDialog : Window
{
    private readonly Func<AppSettings> _captureSettings;
    private readonly List<string> _profiles = new();
    private string _startupProfile;
    private bool _refreshing;

    public DeviceProfileDialogResult? Result { get; private set; }

    public DeviceProfilesDialog(
        Func<AppSettings> captureSettings,
        string currentStartupProfile,
        bool autoSelectByBand = false,
        bool autoSelectBySerial = false)
    {
        InitializeComponent();
        _captureSettings = captureSettings;
        _startupProfile = ProfileStore.NormalizeName(currentStartupProfile);
        AutoSelectBandCheck.IsChecked = autoSelectByBand;
        AutoSelectSerialCheck.IsChecked = autoSelectBySerial;
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            RefreshProfiles();
            UpdateStartupText();
        };
    }

    public static DeviceProfileDialogResult? Show(
        Window owner,
        Func<AppSettings> captureSettings,
        string currentStartupProfile,
        bool autoSelectByBand = false,
        bool autoSelectBySerial = false)
    {
        var dialog = new DeviceProfilesDialog(captureSettings, currentStartupProfile, autoSelectByBand, autoSelectBySerial) { Owner = owner };
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private bool AutoSelectByBand => AutoSelectBandCheck.IsChecked == true;

    private bool AutoSelectBySerial => AutoSelectSerialCheck.IsChecked == true;

    private void RefreshProfiles(string? selectName = null)
    {
        _refreshing = true;
        try
        {
            _profiles.Clear();
            _profiles.AddRange(ProfileStore.ListProfiles());
            ProfileCombo.ItemsSource = null;
            ProfileCombo.ItemsSource = _profiles.ToList();
            if (_profiles.Count == 0)
            {
                ProfileCombo.SelectedIndex = -1;
            }
            else
            {
                var index = selectName != null ? _profiles.FindIndex(name => string.Equals(name, selectName, StringComparison.OrdinalIgnoreCase)) : -1;
                if (index < 0 && !string.IsNullOrEmpty(_startupProfile)) index = _profiles.FindIndex(name => string.Equals(name, _startupProfile, StringComparison.OrdinalIgnoreCase));
                ProfileCombo.SelectedIndex = index >= 0 ? index : 0;
            }
        }
        finally
        {
            _refreshing = false;
        }
    }

    private string? SelectedName => ProfileCombo.SelectedItem as string;

    private void ProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_refreshing) return;
        if (SelectedName is { Length: > 0 } name) NameBox.Text = name;
    }

    private void UpdateStartupText()
    {
        StartupText.Text = string.IsNullOrEmpty(_startupProfile)
            ? "Startup profile: none"
            : $"Startup profile: {_startupProfile}";
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var name = ProfileStore.NormalizeName(NameBox.Text);
        if (name.Length == 0)
        {
            StatusText.Text = "Enter a profile name first.";
            return;
        }

        var path = ProfileStore.ResolvePath(name);
        if (ProfileStore.Exists(path) && !ConfirmDialog.Show(this, "Overwrite profile?", $"Profile {name} already exists. Overwrite it?", "Overwrite"))
        {
            return;
        }

        try
        {
            ProfileStore.Save(_captureSettings(), path);
            RefreshProfiles(name);
            StatusText.Text = $"Saved profile: {name}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Could not save profile: {ex.Message}";
        }
    }

    private void LoadButton_Click(object sender, RoutedEventArgs e)
    {
        var name = SelectedName;
        if (string.IsNullOrEmpty(name))
        {
            StatusText.Text = "Select a profile to load.";
            return;
        }

        var path = ProfileStore.ResolvePath(name);
        if (!ProfileStore.Exists(path))
        {
            StatusText.Text = "Profile file not found.";
            return;
        }

        Result = new DeviceProfileDialogResult(path, _startupProfile, AutoSelectByBand, AutoSelectBySerial);
        DialogResult = true;
    }

    private void RenameButton_Click(object sender, RoutedEventArgs e)
    {
        var name = SelectedName;
        if (string.IsNullOrEmpty(name))
        {
            StatusText.Text = "Select a profile to rename.";
            return;
        }

        var newName = ProfileStore.NormalizeName(NameBox.Text);
        if (newName.Length == 0)
        {
            StatusText.Text = "Enter a new profile name first.";
            return;
        }

        if (string.Equals(name, newName, StringComparison.OrdinalIgnoreCase))
        {
            StatusText.Text = "Enter a different profile name to rename.";
            return;
        }

        try
        {
            ProfileStore.Rename(name, newName);
            if (string.Equals(_startupProfile, name, StringComparison.OrdinalIgnoreCase)) _startupProfile = newName;
            RefreshProfiles(newName);
            UpdateStartupText();
            StatusText.Text = $"Renamed profile: {name} → {newName}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Could not rename profile: {ex.Message}";
        }
    }

    private void DuplicateButton_Click(object sender, RoutedEventArgs e)
    {
        var name = SelectedName;
        if (string.IsNullOrEmpty(name))
        {
            StatusText.Text = "Select a profile to duplicate.";
            return;
        }

        var requested = ProfileStore.NormalizeName(NameBox.Text);
        var targetName = requested.Length > 0 && !string.Equals(requested, name, StringComparison.OrdinalIgnoreCase)
            ? requested
            : ProfileStore.NormalizeName(name + " copy");
        if (targetName.Length == 0) targetName = ProfileStore.NormalizeName(name + " copy");
        try
        {
            ProfileStore.Duplicate(name, targetName);
            RefreshProfiles(targetName);
            NameBox.Text = targetName;
            StatusText.Text = $"Duplicated profile: {name} → {targetName}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Could not duplicate profile: {ex.Message}";
        }
    }

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(ProfileStore.ProfilesDirectory);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{ProfileStore.ProfilesDirectory}\"") { UseShellExecute = true });
            StatusText.Text = "Opened profiles folder";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Could not open profiles folder: {ex.Message}";
        }
    }

    private void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import device profile",
            Filter = "AetherSDR profile (*.json)|*.json|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var requested = ProfileStore.NormalizeName(NameBox.Text);
            var target = ProfileStore.Import(dialog.FileName, requested.Length > 0 ? requested : null);
            var importedName = ProfileStore.DisplayName(target);
            RefreshProfiles(importedName);
            NameBox.Text = importedName;
            StatusText.Text = $"Imported profile: {importedName}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Could not import profile: {ex.Message}";
        }
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        var name = SelectedName;
        if (string.IsNullOrEmpty(name))
        {
            StatusText.Text = "Select a profile to export.";
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Export device profile",
            Filter = "AetherSDR profile (*.json)|*.json|All files (*.*)|*.*",
            FileName = name + ProfileStore.ProfileExtension,
            AddExtension = true,
            DefaultExt = ".json",
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            ProfileStore.Export(name, dialog.FileName);
            StatusText.Text = $"Exported profile to {Path.GetFileName(dialog.FileName)}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Could not export profile: {ex.Message}";
        }
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        var name = SelectedName;
        if (string.IsNullOrEmpty(name))
        {
            StatusText.Text = "Select a profile to delete.";
            return;
        }

        if (!ConfirmDialog.Show(this, "Delete profile?", $"Delete profile {name}?", "Delete")) return;
        try
        {
            ProfileStore.Delete(ProfileStore.ResolvePath(name));
            if (string.Equals(_startupProfile, name, StringComparison.OrdinalIgnoreCase)) _startupProfile = string.Empty;
            RefreshProfiles();
            UpdateStartupText();
            StatusText.Text = $"Deleted profile: {name}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Could not delete profile: {ex.Message}";
        }
    }

    private void SetStartupButton_Click(object sender, RoutedEventArgs e)
    {
        var name = SelectedName;
        if (string.IsNullOrEmpty(name))
        {
            StatusText.Text = "Select a profile to use at startup.";
            return;
        }

        _startupProfile = name;
        UpdateStartupText();
        StatusText.Text = $"Startup profile set to {name}";
    }

    private void ClearStartupButton_Click(object sender, RoutedEventArgs e)
    {
        _startupProfile = string.Empty;
        UpdateStartupText();
        StatusText.Text = "Startup profile cleared";
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Result = new DeviceProfileDialogResult(null, _startupProfile, AutoSelectByBand, AutoSelectBySerial);
        DialogResult = true;
    }
}
