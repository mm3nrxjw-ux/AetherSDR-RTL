using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Dialogs;

public partial class MemoryBanksDialog : Window
{
    private readonly List<MemoryBank> _working;
    private int _selectedBankIndex = -1;
    private int _selectedChannelIndex = -1;
    private bool _refreshing;

    public List<MemoryBank> Result { get; private set; } = new();

    public MemoryBanksDialog(IReadOnlyList<MemoryBank> current)
    {
        InitializeComponent();
        _working = MemoryBankStore.Normalize(current.Select(bank => new MemoryBank
        {
            Name = bank.Name,
            Channels = bank.Channels.Select(channel => new MemoryChannel
            {
                Name = channel.Name,
                FrequencyHz = channel.FrequencyHz,
            }).ToList(),
        }));
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            RefreshBanks(_working.Count > 0 ? 0 : -1);
            if (_working.Count == 0) BankNameBox.Focus();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void RefreshBanks(int selectIndex)
    {
        _refreshing = true;
        try
        {
            BankCombo.ItemsSource = _working.Select(bank => bank.Name).ToList();
            if (_working.Count == 0)
            {
                _selectedBankIndex = -1;
                BankCombo.SelectedIndex = -1;
                DeleteBankButton.IsEnabled = false;
            }
            else
            {
                _selectedBankIndex = Math.Clamp(selectIndex, 0, _working.Count - 1);
                BankCombo.SelectedIndex = _selectedBankIndex;
                DeleteBankButton.IsEnabled = true;
            }
        }
        finally
        {
            _refreshing = false;
        }

        if (_selectedBankIndex >= 0 && _selectedBankIndex < _working.Count)
        {
            var bank = _working[_selectedBankIndex];
            BankNameBox.Text = bank.Name;
            SaveBankButton.Content = "Update bank";
            RefreshChannels(bank.Channels.Count > 0 ? 0 : -1);
        }
        else
        {
            BankNameBox.Text = string.Empty;
            SaveBankButton.Content = "Add bank";
            DeleteBankButton.IsEnabled = false;
            RefreshChannels(-1);
        }
    }

    private void RefreshChannels(int selectIndex)
    {
        _refreshing = true;
        try
        {
            var bank = _selectedBankIndex >= 0 && _selectedBankIndex < _working.Count ? _working[_selectedBankIndex] : null;
            if (bank == null || bank.Channels.Count == 0)
            {
                _selectedChannelIndex = -1;
                ChannelCombo.ItemsSource = null;
                ChannelCombo.SelectedIndex = -1;
                DeleteChannelButton.IsEnabled = false;
            }
            else
            {
                ChannelCombo.ItemsSource = bank.Channels.Select(FormatChannel).ToList();
                _selectedChannelIndex = Math.Clamp(selectIndex, 0, bank.Channels.Count - 1);
                ChannelCombo.SelectedIndex = _selectedChannelIndex;
                DeleteChannelButton.IsEnabled = true;
            }
        }
        finally
        {
            _refreshing = false;
        }

        var selectedBank = _selectedBankIndex >= 0 && _selectedBankIndex < _working.Count ? _working[_selectedBankIndex] : null;
        if (selectedBank != null && _selectedChannelIndex >= 0 && _selectedChannelIndex < selectedBank.Channels.Count)
        {
            var channel = selectedBank.Channels[_selectedChannelIndex];
            ChannelNameBox.Text = channel.Name;
            ChannelFrequencyBox.Text = FrequencyParser.FormatMHz(channel.FrequencyHz);
            SaveChannelButton.Content = "Update channel";
        }
        else
        {
            ChannelNameBox.Text = string.Empty;
            ChannelFrequencyBox.Text = string.Empty;
            SaveChannelButton.Content = "Add channel";
            DeleteChannelButton.IsEnabled = false;
        }
    }

    private static string FormatChannel(MemoryChannel channel) =>
        $"{channel.Name} · {FrequencyParser.FormatMHz(channel.FrequencyHz)} MHz";

    private void BankCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_refreshing) return;
        if (BankCombo.SelectedIndex < 0 || BankCombo.SelectedIndex >= _working.Count)
        {
            _selectedBankIndex = -1;
            BankNameBox.Text = string.Empty;
            SaveBankButton.Content = "Add bank";
            DeleteBankButton.IsEnabled = false;
            RefreshChannels(-1);
            return;
        }

        _selectedBankIndex = BankCombo.SelectedIndex;
        var bank = _working[_selectedBankIndex];
        BankNameBox.Text = bank.Name;
        SaveBankButton.Content = "Update bank";
        DeleteBankButton.IsEnabled = true;
        RefreshChannels(bank.Channels.Count > 0 ? 0 : -1);
        SetStatus("Select Update bank or Update channel to save edits.", error: false);
    }

    private void ChannelCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_refreshing) return;
        var bank = _selectedBankIndex >= 0 && _selectedBankIndex < _working.Count ? _working[_selectedBankIndex] : null;
        if (bank == null || ChannelCombo.SelectedIndex < 0 || ChannelCombo.SelectedIndex >= bank.Channels.Count)
        {
            _selectedChannelIndex = -1;
            ChannelNameBox.Text = string.Empty;
            ChannelFrequencyBox.Text = string.Empty;
            SaveChannelButton.Content = "Add channel";
            DeleteChannelButton.IsEnabled = false;
            return;
        }

        _selectedChannelIndex = ChannelCombo.SelectedIndex;
        var channel = bank.Channels[_selectedChannelIndex];
        ChannelNameBox.Text = channel.Name;
        ChannelFrequencyBox.Text = FrequencyParser.FormatMHz(channel.FrequencyHz);
        SaveChannelButton.Content = "Update channel";
        DeleteChannelButton.IsEnabled = true;
    }

    private void NewBankButton_Click(object sender, RoutedEventArgs e)
    {
        _selectedBankIndex = -1;
        _refreshing = true;
        BankCombo.SelectedIndex = -1;
        _refreshing = false;
        BankNameBox.Text = string.Empty;
        SaveBankButton.Content = "Add bank";
        DeleteBankButton.IsEnabled = false;
        RefreshChannels(-1);
        SetStatus("Enter a bank name, then select Add bank.", error: false);
        BankNameBox.Focus();
    }

    private void SaveBankButton_Click(object sender, RoutedEventArgs e)
    {
        var name = MemoryBankStore.NormalizeName(BankNameBox.Text);
        if (name.Length == 0)
        {
            SetStatus("Enter a bank name.", error: true);
            BankNameBox.Focus();
            return;
        }

        var duplicateIndex = _working.FindIndex(candidate =>
            string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
        if (duplicateIndex >= 0 && duplicateIndex != _selectedBankIndex)
        {
            SetStatus($"A bank named '{name}' already exists.", error: true);
            return;
        }

        if (_selectedBankIndex >= 0 && _selectedBankIndex < _working.Count)
        {
            _working[_selectedBankIndex].Name = name;
            RefreshBanks(_selectedBankIndex);
            SetStatus($"Updated bank '{name}'. Select Apply to save.", error: false);
        }
        else
        {
            _working.Add(new MemoryBank { Name = name });
            RefreshBanks(_working.Count - 1);
            SetStatus($"Added bank '{name}'. Select Apply to save.", error: false);
        }
    }

    private void DeleteBankButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedBankIndex < 0 || _selectedBankIndex >= _working.Count) return;
        var name = _working[_selectedBankIndex].Name;
        _working.RemoveAt(_selectedBankIndex);
        RefreshBanks(_working.Count == 0 ? -1 : Math.Min(_selectedBankIndex, _working.Count - 1));
        SetStatus($"Deleted bank '{name}'. Select Apply to save.", error: false);
    }

    private void ImportCsvButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import CSV channel list",
            Filter = "CSV files (*.csv)|*.csv|Text files (*.txt)|*.txt|All files (*.*)|*.*",
            DefaultExt = ".csv",
            CheckFileExists = true,
            Multiselect = false,
        };
        try
        {
            if (dialog.ShowDialog(this) != true) return;
        }
        catch (Exception ex)
        {
            SetStatus($"Could not open CSV file picker: {ex.Message}", error: true);
            return;
        }

        string csv;
        try
        {
            csv = File.ReadAllText(dialog.FileName);
        }
        catch (Exception ex)
        {
            SetStatus($"Could not read CSV file: {ex.Message}", error: true);
            return;
        }

        var selectedBankName = _selectedBankIndex >= 0 && _selectedBankIndex < _working.Count
            ? _working[_selectedBankIndex].Name
            : null;
        var fallbackBankName = Path.GetFileNameWithoutExtension(dialog.FileName);
        var result = FrequencyCsvImporter.Import(csv, _working, selectedBankName, fallbackBankName);
        if (!result.Success)
        {
            SetStatus(result.Error ?? "No valid channels found in the CSV.", error: true);
            return;
        }

        _working.Clear();
        _working.AddRange(result.Banks);
        var selectIndex = 0;
        if (result.BankNames.Count > 0)
        {
            var match = _working.FindIndex(bank =>
                string.Equals(bank.Name, result.BankNames[0], StringComparison.OrdinalIgnoreCase));
            if (match >= 0) selectIndex = match;
        }

        RefreshBanks(selectIndex);
        var bankText = result.BankNames.Count == 1 ? $"'{result.BankNames[0]}'" : $"{result.BankNames.Count} banks";
        var status = $"Imported {result.ImportedChannels} channel{(result.ImportedChannels == 1 ? string.Empty : "s")} into {bankText}";
        if (result.AddedChannels > 0 && result.UpdatedChannels > 0)
        {
            status += $" ({result.AddedChannels} new, {result.UpdatedChannels} updated)";
        }

        if (result.SkippedRows > 0)
        {
            status += $". Skipped {result.SkippedRows} invalid row{(result.SkippedRows == 1 ? string.Empty : "s")}.";
        }
        else
        {
            status += ".";
        }

        SetStatus(status + " Select Apply to save.", error: false);
    }

    private void ExportCsvButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export CSV channel list",
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            FileName = "memory-banks.csv",
            DefaultExt = ".csv",
            AddExtension = true,
        };
        try
        {
            if (dialog.ShowDialog(this) != true) return;
        }
        catch (Exception ex)
        {
            SetStatus($"Could not open CSV save dialog: {ex.Message}", error: true);
            return;
        }

        try
        {
            File.WriteAllText(dialog.FileName, MemoryBankStore.ExportCsv(_working));
            var channels = _working.Sum(bank => bank.Channels.Count);
            SetStatus($"Exported {channels} channel{(channels == 1 ? string.Empty : "s")} to {Path.GetFileName(dialog.FileName)}.", error: false);
        }
        catch (Exception ex)
        {
            SetStatus($"Could not export CSV file: {ex.Message}", error: true);
        }
    }

    private void NewChannelButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedBankIndex < 0 || _selectedBankIndex >= _working.Count)
        {
            SetStatus("Add or select a bank before adding channels.", error: true);
            return;
        }

        _selectedChannelIndex = -1;
        _refreshing = true;
        ChannelCombo.SelectedIndex = -1;
        _refreshing = false;
        ChannelNameBox.Text = string.Empty;
        ChannelFrequencyBox.Text = string.Empty;
        SaveChannelButton.Content = "Add channel";
        DeleteChannelButton.IsEnabled = false;
        SetStatus("Enter a channel name and frequency, then select Add channel.", error: false);
        ChannelNameBox.Focus();
    }

    private void SaveChannelButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedBankIndex < 0 || _selectedBankIndex >= _working.Count)
        {
            SetStatus("Add or select a bank before saving channels.", error: true);
            return;
        }

        var bank = _working[_selectedBankIndex];
        var name = MemoryBankStore.NormalizeName(ChannelNameBox.Text);
        if (name.Length == 0)
        {
            SetStatus("Enter a channel name.", error: true);
            ChannelNameBox.Focus();
            return;
        }

        if (!FrequencyParser.TryParseHz(ChannelFrequencyBox.Text, out var frequencyHz))
        {
            SetStatus("Enter a valid frequency, e.g. 27.555 or 27.555 MHz.", error: true);
            ChannelFrequencyBox.Focus();
            return;
        }

        if (frequencyHz < MemoryBankStore.MinFrequencyHz || frequencyHz > MemoryBankStore.MaxFrequencyHz)
        {
            SetStatus("Frequencies must be between 0.5 and 1766 MHz.", error: true);
            ChannelFrequencyBox.Focus();
            return;
        }

        var duplicateIndex = bank.Channels.FindIndex(candidate =>
            string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
        if (duplicateIndex >= 0 && duplicateIndex != _selectedChannelIndex)
        {
            SetStatus($"A channel named '{name}' already exists in this bank.", error: true);
            return;
        }

        if (_selectedChannelIndex >= 0 && _selectedChannelIndex < bank.Channels.Count)
        {
            bank.Channels[_selectedChannelIndex] = new MemoryChannel { Name = name, FrequencyHz = frequencyHz };
            RefreshChannels(_selectedChannelIndex);
            SetStatus($"Updated channel '{name}'. Select Apply to save.", error: false);
        }
        else
        {
            bank.Channels.Add(new MemoryChannel { Name = name, FrequencyHz = frequencyHz });
            RefreshChannels(bank.Channels.Count - 1);
            SetStatus($"Added channel '{name}'. Select Apply to save.", error: false);
        }
    }

    private void DeleteChannelButton_Click(object sender, RoutedEventArgs e)
    {
        var bank = _selectedBankIndex >= 0 && _selectedBankIndex < _working.Count ? _working[_selectedBankIndex] : null;
        if (bank == null || _selectedChannelIndex < 0 || _selectedChannelIndex >= bank.Channels.Count) return;
        var name = bank.Channels[_selectedChannelIndex].Name;
        bank.Channels.RemoveAt(_selectedChannelIndex);
        RefreshChannels(bank.Channels.Count == 0 ? -1 : Math.Min(_selectedChannelIndex, bank.Channels.Count - 1));
        SetStatus($"Deleted channel '{name}'. Select Apply to save.", error: false);
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        Result = MemoryBankStore.Normalize(_working);
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void SetStatus(string text, bool error)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, error ? "RedBrush" : "MutedBrush");
    }

    public static List<MemoryBank>? Show(Window? owner, IReadOnlyList<MemoryBank> current)
    {
        var dialog = new MemoryBanksDialog(current);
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
