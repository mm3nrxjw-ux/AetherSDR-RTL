using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Dialogs;

public partial class ScheduledActionsDialog : Window
{
    private readonly List<ScheduledAction> _actions;
    private readonly Action<ScheduledAction>? _runNow;
    private int _editingIndex = -1;

    public List<ScheduledAction> Result { get; private set; } = new();

    public ScheduledActionsDialog(IEnumerable<ScheduledAction> current, Action<ScheduledAction>? runNow = null)
    {
        InitializeComponent();
        _actions = current.ToList();
        _runNow = runNow;
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            RefreshList();
        };
    }

    public static List<ScheduledAction>? Show(Window owner, IEnumerable<ScheduledAction> current, Action<ScheduledAction>? runNow = null)
    {
        var dialog = new ScheduledActionsDialog(current, runNow) { Owner = owner };
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private ScheduledActionType SelectedType
    {
        get
        {
            if (TypeCombo.SelectedItem is ComboBoxItem { Tag: string tag } &&
                Enum.TryParse<ScheduledActionType>(tag, out var type))
            {
                return type;
            }

            return ScheduledActionType.StartReceiver;
        }
    }

    private ScheduledDayMode SelectedDayMode
    {
        get
        {
            if (DayModeCombo.SelectedItem is ComboBoxItem { Tag: string tag } &&
                Enum.TryParse<ScheduledDayMode>(tag, out var mode))
            {
                return mode;
            }

            return ScheduledDayMode.EveryDay;
        }
    }

    private void TypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ParameterBox != null) ParameterBox.IsEnabled = SelectedType == ScheduledActionType.TuneFrequency;
    }

    private void RefreshList(int selectIndex = -1)
    {
        ActionsList.ItemsSource = null;
        ActionsList.ItemsSource = _actions.Select(ScheduledActionPolicy.FormatDescription).ToList();
        if (selectIndex >= 0 && selectIndex < _actions.Count) ActionsList.SelectedIndex = selectIndex;
        StatusText.Text = _actions.Count == 0
            ? "No scheduled actions yet."
            : $"{_actions.Count} scheduled action{(_actions.Count == 1 ? string.Empty : "s")} · runs while AetherSDR is open.";
    }

    private void LoadForEdit(int index)
    {
        var action = _actions[index];
        _editingIndex = index;
        TimeBox.Text = action.Time;
        for (var i = 0; i < TypeCombo.Items.Count; i++)
        {
            if (TypeCombo.Items[i] is ComboBoxItem { Tag: string tag } &&
                Enum.TryParse<ScheduledActionType>(tag, out var type) && type == action.Type)
            {
                TypeCombo.SelectedIndex = i;
                break;
            }
        }

        ParameterBox.Text = action.Parameter;
        for (var i = 0; i < DayModeCombo.Items.Count; i++)
        {
            if (DayModeCombo.Items[i] is ComboBoxItem { Tag: string tag } &&
                Enum.TryParse<ScheduledDayMode>(tag, out var mode) && mode == action.DayMode)
            {
                DayModeCombo.SelectedIndex = i;
                break;
            }
        }

        CatchUpBox.Text = action.CatchUpMinutes.ToString(CultureInfo.InvariantCulture);
        EnabledCheck.IsChecked = action.Enabled;
        AddButton.Content = "Update action";
        StatusText.Text = $"Editing: {ScheduledActionPolicy.FormatDescription(action)}";
    }

    private void ResetEditState()
    {
        _editingIndex = -1;
        AddButton.Content = "Add action";
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(CatchUpBox.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var catchUp) ||
            catchUp < 0 || catchUp > ScheduledActionPolicy.MaxCatchUpMinutes)
        {
            StatusText.Text = $"Catch-up minutes must be a whole number from 0 to {ScheduledActionPolicy.MaxCatchUpMinutes}.";
            return;
        }

        if (!ScheduledActionPolicy.TryValidate(
                TimeBox.Text,
                SelectedType,
                ParameterBox.Text,
                EnabledCheck.IsChecked == true,
                SelectedDayMode,
                catchUp,
                out var action,
                out var error))
        {
            StatusText.Text = error;
            return;
        }

        var duplicate = _actions
            .Select((existing, index) => (existing, index))
            .Any(item =>
                item.index != _editingIndex &&
                item.existing.Time == action.Time && item.existing.Type == action.Type &&
                string.Equals(item.existing.Parameter, action.Parameter, StringComparison.OrdinalIgnoreCase));
        if (duplicate)
        {
            StatusText.Text = "That action is already scheduled.";
            return;
        }

        if (_editingIndex >= 0 && _editingIndex < _actions.Count)
        {
            _actions[_editingIndex] = action;
            ResetEditState();
            _actions.Sort((a, b) => string.CompareOrdinal(a.Time, b.Time));
            RefreshList();
            StatusText.Text = $"Updated: {ScheduledActionPolicy.FormatDescription(action)}";
            return;
        }

        if (_actions.Count >= ScheduledActionPolicy.MaxActions)
        {
            StatusText.Text = $"Maximum of {ScheduledActionPolicy.MaxActions} scheduled actions reached.";
            return;
        }

        _actions.Add(action);
        _actions.Sort((a, b) => string.CompareOrdinal(a.Time, b.Time));
        RefreshList();
        StatusText.Text = $"Added: {ScheduledActionPolicy.FormatDescription(action)}";
    }

    private void EditButton_Click(object sender, RoutedEventArgs e)
    {
        if (ActionsList.SelectedIndex < 0 || ActionsList.SelectedIndex >= _actions.Count)
        {
            StatusText.Text = "Select an action to edit.";
            return;
        }

        LoadForEdit(ActionsList.SelectedIndex);
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (ActionsList.SelectedIndex < 0 || ActionsList.SelectedIndex >= _actions.Count)
        {
            StatusText.Text = "Select an action to delete.";
            return;
        }

        var removed = _actions[ActionsList.SelectedIndex];
        _actions.RemoveAt(ActionsList.SelectedIndex);
        ResetEditState();
        RefreshList();
        StatusText.Text = $"Deleted: {ScheduledActionPolicy.FormatDescription(removed)}";
    }

    private void ToggleEnabledButton_Click(object sender, RoutedEventArgs e)
    {
        if (ActionsList.SelectedIndex < 0 || ActionsList.SelectedIndex >= _actions.Count)
        {
            StatusText.Text = "Select an action to enable or disable.";
            return;
        }

        var index = ActionsList.SelectedIndex;
        var updated = _actions[index] with { Enabled = !_actions[index].Enabled };
        _actions[index] = updated;
        RefreshList(index);
        StatusText.Text = $"{(updated.Enabled ? "Enabled" : "Disabled")}: {ScheduledActionPolicy.FormatDescription(updated)}";
    }

    private void RunNowButton_Click(object sender, RoutedEventArgs e)
    {
        if (ActionsList.SelectedIndex < 0 || ActionsList.SelectedIndex >= _actions.Count)
        {
            StatusText.Text = "Select an action to run now.";
            return;
        }

        var action = _actions[ActionsList.SelectedIndex];
        if (_runNow == null)
        {
            StatusText.Text = "Run now is unavailable.";
            return;
        }

        try
        {
            _runNow(action);
            StatusText.Text = $"Ran now: {ScheduledActionPolicy.FormatDescription(action)}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Run now failed: {ex.Message}";
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        Result = _actions.ToList();
        DialogResult = true;
    }
}
