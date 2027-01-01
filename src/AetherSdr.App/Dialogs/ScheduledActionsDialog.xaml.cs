using System.Windows;
using System.Windows.Controls;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Dialogs;

public partial class ScheduledActionsDialog : Window
{
    private readonly List<ScheduledAction> _actions;

    public List<ScheduledAction> Result { get; private set; } = new();

    public ScheduledActionsDialog(IEnumerable<ScheduledAction> current)
    {
        InitializeComponent();
        _actions = current.ToList();
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            RefreshList();
        };
    }

    public static List<ScheduledAction>? Show(Window owner, IEnumerable<ScheduledAction> current)
    {
        var dialog = new ScheduledActionsDialog(current) { Owner = owner };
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

    private void TypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ParameterBox != null) ParameterBox.IsEnabled = SelectedType == ScheduledActionType.TuneFrequency;
    }

    private void RefreshList()
    {
        ActionsList.ItemsSource = _actions.Select(ScheduledActionPolicy.FormatDescription).ToList();
        StatusText.Text = _actions.Count == 0
            ? "No scheduled actions yet."
            : $"{_actions.Count} scheduled action{(_actions.Count == 1 ? string.Empty : "s")} · runs daily while AetherSDR is open.";
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ScheduledActionPolicy.TryValidate(TimeBox.Text, SelectedType, ParameterBox.Text, out var action, out var error))
        {
            StatusText.Text = error;
            return;
        }

        if (_actions.Any(existing => existing.Time == action.Time && existing.Type == action.Type &&
                                     string.Equals(existing.Parameter, action.Parameter, StringComparison.OrdinalIgnoreCase)))
        {
            StatusText.Text = "That action is already scheduled.";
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

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (ActionsList.SelectedIndex < 0 || ActionsList.SelectedIndex >= _actions.Count)
        {
            StatusText.Text = "Select an action to delete.";
            return;
        }

        var removed = _actions[ActionsList.SelectedIndex];
        _actions.RemoveAt(ActionsList.SelectedIndex);
        RefreshList();
        StatusText.Text = $"Deleted: {ScheduledActionPolicy.FormatDescription(removed)}";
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
