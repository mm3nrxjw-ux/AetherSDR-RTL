using System.Globalization;
using System.Windows;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.Core.Receivers;

namespace AetherSdr.App.Dialogs;

public partial class GainTableDialog : Window
{
    public List<int> Result { get; private set; } = new();

    public GainTableDialog(IReadOnlyList<int> builtInSteps, IReadOnlyList<int> currentCustomSteps)
    {
        InitializeComponent();
        StepsBox.Text = RtlGainTablePolicy.FormatForEditing(currentCustomSteps);
        BuiltInText.Text = builtInSteps.Count > 0
            ? $"Built-in tuner steps: {builtInSteps.Count} ({RtlGainTablePolicy.FormatDb(builtInSteps[0])} to {RtlGainTablePolicy.FormatDb(builtInSteps[^1])}). Leave empty to use these steps."
            : "Built-in tuner steps will be used when this list is empty.";
        Loaded += (_, _) =>
        {
            UiFontScale.ApplyToElement(this);
            StepsBox.Focus();
            StepsBox.CaretIndex = StepsBox.Text.Length;
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DwmInterop.ApplyTheme(this, ThemeManager.Current);
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (!RtlGainTablePolicy.TryParse(StepsBox.Text, out var steps, out var error))
        {
            SetStatus(error, error: true);
            StepsBox.Focus();
            return;
        }

        Result = steps.ToList();
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void UseBuiltInButton_Click(object sender, RoutedEventArgs e)
    {
        StepsBox.Text = string.Empty;
        SetStatus("Custom gain steps cleared. Select Apply to use the tuner's built-in steps.", error: false);
        StepsBox.Focus();
    }

    private void SetStatus(string text, bool error)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, error ? "RedBrush" : "MutedBrush");
    }

    public static List<int>? Show(Window? owner, IReadOnlyList<int> builtInSteps, IReadOnlyList<int> currentCustomSteps)
    {
        var dialog = new GainTableDialog(builtInSteps, currentCustomSteps);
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
