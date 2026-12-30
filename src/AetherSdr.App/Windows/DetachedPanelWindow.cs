using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using AetherSdr.App.Themes;

namespace AetherSdr.App.Windows;

public sealed class DetachedPanelWindow : Window
{
    private bool _allowClose;
    private readonly FrameworkElement _contentHost;

    public string PanelId { get; }

    public bool SuppressLayoutCapture { get; set; }

    public event EventHandler? RedockRequested;

    public DetachedPanelWindow(
        string panelId,
        string title,
        FrameworkElement content,
        bool scrollContent,
        double width,
        double height,
        double minWidth,
        double minHeight,
        ImageSource? icon)
    {
        PanelId = panelId;
        Title = $"AetherSDR — {title}";
        Width = width;
        Height = height;
        MinWidth = minWidth;
        MinHeight = minHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowInTaskbar = true;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
        Icon = icon;
        SetResourceReference(BackgroundProperty, "BgBrush");
        AutomationProperties.SetAutomationId(this, $"DetachedWindow_{panelId}");
        AutomationProperties.SetName(this, $"AetherSDR — {title}");

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(12, 8, 12, 8),
        };
        header.SetResourceReference(Border.BackgroundProperty, "TopBarBrush");
        header.SetResourceReference(Border.BorderBrushProperty, "TopBarBorderBrush");

        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        };
        titleBlock.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        AutomationProperties.SetAutomationId(titleBlock, "DetachedPanelTitle");

        var dockButton = new Button
        {
            Content = "Dock",
            Height = 26,
            Padding = new Thickness(10, 0, 10, 0),
            FontSize = 11,
            Margin = new Thickness(10, 0, 0, 0),
            ToolTip = "Dock this panel back into the main window",
        };
        if (Application.Current?.TryFindResource("SecondaryButton") is Style buttonStyle)
        {
            dockButton.Style = buttonStyle;
        }

        AutomationProperties.SetName(dockButton, $"Dock {title} panel");
        AutomationProperties.SetAutomationId(dockButton, "DetachedDockButton");
        dockButton.Click += (_, _) => RedockRequested?.Invoke(this, EventArgs.Empty);

        Grid.SetColumn(titleBlock, 0);
        Grid.SetColumn(dockButton, 1);
        headerGrid.Children.Add(titleBlock);
        headerGrid.Children.Add(dockButton);
        header.Child = headerGrid;
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        FrameworkElement host;
        if (scrollContent)
        {
            host = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false,
                Padding = new Thickness(12, 12, 12, 2),
                Content = content,
            };
        }
        else
        {
            host = new Border { Child = content };
        }

        _contentHost = host;
        Grid.SetRow(host, 1);
        root.Children.Add(host);
        Content = root;

        Loaded += (_, _) => UiFontScale.ApplyToElement(this);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            RedockRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        base.OnClosing(e);
    }

    public void ReleaseContent()
    {
        if (_contentHost is ScrollViewer scroll) scroll.Content = null;
        else if (_contentHost is Border border) border.Child = null;
        Content = null;
    }

    public void CloseForRedock()
    {
        _allowClose = true;
        try
        {
            Hide();
        }
        catch
        {
            // The window may already be closing.
        }

        Dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                Close();
            }
            catch
            {
                // Best-effort cleanup.
            }
        }), System.Windows.Threading.DispatcherPriority.Normal);
    }

    public void CloseForShutdown()
    {
        _allowClose = true;
        Close();
    }
}
