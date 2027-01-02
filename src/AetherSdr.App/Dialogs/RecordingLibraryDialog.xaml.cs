using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Engine;

namespace AetherSdr.App.Dialogs;

public partial class RecordingLibraryDialog : Window
{
    private readonly string _directory;
    private readonly Action<string>? _playIq;
    private List<RecordingLibraryEntry> _all = new();
    private List<RecordingLibraryEntry> _filtered = new();
    private MediaPlayer? _player;
    private string? _playingPath;

    public RecordingLibraryDialog(string directory, Action<string>? playIq = null)
    {
        InitializeComponent();
        _directory = directory;
        _playIq = playIq;
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            Refresh();
        };
        Closed += (_, _) => StopAudio();
    }

    public static void Show(Window owner, string directory, Action<string>? playIq = null)
    {
        var dialog = new RecordingLibraryDialog(directory, playIq) { Owner = owner };
        dialog.ShowDialog();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private RecordingLibraryEntry? SelectedEntry => RecordingsList.SelectedItem as RecordingLibraryEntry;

    private void Refresh()
    {
        _all = RecordingLibrary.Scan(_directory);
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var selectedPath = SelectedEntry?.Path;
        _filtered = RecordingLibrary.Search(_all, SearchBox?.Text);
        RecordingsList.ItemsSource = null;
        RecordingsList.ItemsSource = _filtered;
        if (selectedPath != null)
        {
            var index = _filtered.FindIndex(entry => string.Equals(entry.Path, selectedPath, StringComparison.OrdinalIgnoreCase));
            if (index >= 0) RecordingsList.SelectedIndex = index;
        }

        if (StatusText != null)
        {
            StatusText.Text = _all.Count == 0
                ? $"No recordings found in {_directory}."
                : _filtered.Count == _all.Count
                    ? $"{_all.Count} recording{(_all.Count == 1 ? string.Empty : "s")} · {_directory}"
                    : $"{_filtered.Count} of {_all.Count} recordings match";
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        Refresh();
        StatusText.Text = $"Refreshed · {_all.Count} recording{(_all.Count == 1 ? string.Empty : "s")}";
    }

    private void PlayButton_Click(object sender, RoutedEventArgs e) => PlaySelected();

    private void RecordingsList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => PlaySelected();

    private void PlaySelected()
    {
        var entry = SelectedEntry;
        if (entry == null)
        {
            StatusText.Text = "Select a recording first.";
            return;
        }

        if (entry.Kind == RecordingKind.Iq)
        {
            StopAudio();
            if (_playIq == null)
            {
                StatusText.Text = "IQ playback is unavailable.";
                return;
            }

            try
            {
                _playIq(entry.Path);
                StatusText.Text = $"IQ playback started · {entry.FileName}";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Could not start IQ playback: {ex.Message}";
            }

            return;
        }

        try
        {
            StopAudio();
            _player = new MediaPlayer();
            _player.MediaFailed += (_, args) =>
            {
                StatusText.Text = $"Could not play audio: {args.ErrorException?.Message ?? "unsupported format"}";
            };
            _player.Open(new Uri(entry.Path));
            _player.Play();
            _playingPath = entry.Path;
            StatusText.Text = $"Playing {entry.FileName}";
        }
        catch (Exception ex)
        {
            StopAudio();
            StatusText.Text = $"Could not play audio: {ex.Message}";
        }
    }

    private void StopAudio()
    {
        var player = _player;
        _player = null;
        _playingPath = null;
        if (player == null) return;
        try
        {
            player.Stop();
            player.Close();
        }
        catch
        {
            // Ignore playback teardown errors.
        }
    }

    private void StopButton_Click(object sender, RoutedEventArgs e)
    {
        StopAudio();
        StatusText.Text = "Playback stopped";
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        var entry = SelectedEntry;
        if (entry == null)
        {
            StatusText.Text = "Select a recording to delete.";
            return;
        }

        if (!ConfirmDialog.Show(this, "Delete recording?", $"Delete {entry.FileName} and its metadata sidecar?", "Delete")) return;
        try
        {
            if (string.Equals(_playingPath, entry.Path, StringComparison.OrdinalIgnoreCase)) StopAudio();
            if (File.Exists(entry.Path)) File.Delete(entry.Path);
            var sidecar = entry.Path + ".json";
            if (File.Exists(sidecar)) File.Delete(sidecar);
            Refresh();
            StatusText.Text = $"Deleted {entry.FileName}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Could not delete recording: {ex.Message}";
        }
    }

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_directory}\"") { UseShellExecute = true });
            StatusText.Text = "Opened recordings folder";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Could not open recordings folder: {ex.Message}";
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        StopAudio();
        Close();
    }
}
