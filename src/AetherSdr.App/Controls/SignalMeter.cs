using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using AetherSdr.App.Themes;
using AetherSdr.Core.Engine;

namespace AetherSdr.App.Controls;

public enum SignalMeterScale
{
    Dbfs,
    SPoints,
}

/// <summary>Segmented LED-style signal strength meter driven by channel power in dBFS.</summary>
public sealed class SignalMeter : FrameworkElement
{
    private const int DbfsSegmentCount = 24;
    private const int SPointSegmentCount = 28;
    private Brush _litLow = Brushes.Green;
    private Brush _litMid = Brushes.Orange;
    private Brush _litHigh = Brushes.Red;
    private Brush _unlit = Brushes.Gray;

    private double _dbfs = -120;
    private double _s9Dbfs = SignalScale.S9Dbfs;
    private SignalMeterScale _scale = SignalMeterScale.Dbfs;

    public SignalMeter()
    {
        Height = 10;
        MinWidth = 80;
        ApplyTheme();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new SignalMeterAutomationPeer(this);

    public void ApplyTheme()
    {
        _litLow = ThemeManager.GetBrush("SignalLowBrush");
        _litMid = ThemeManager.GetBrush("SignalMidBrush");
        _litHigh = ThemeManager.GetBrush("SignalHighBrush");
        _unlit = ThemeManager.GetBrush("SignalUnlitBrush");
        InvalidateVisual();
    }

    public void SetDbfs(double dbfs)
    {
        if (Math.Abs(dbfs - _dbfs) < 0.15) return;
        _dbfs = dbfs;
        InvalidateVisual();
    }

    public void SetScale(SignalMeterScale scale)
    {
        if (scale == _scale) return;
        _scale = scale;
        InvalidateVisual();
    }

    public void SetS9Reference(double s9Dbfs)
    {
        if (!double.IsFinite(s9Dbfs)) s9Dbfs = SignalScale.S9Dbfs;
        if (Math.Abs(s9Dbfs - _s9Dbfs) < 0.01) return;
        _s9Dbfs = s9Dbfs;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0) return;

        var segmentCount = _scale == SignalMeterScale.SPoints ? SPointSegmentCount : DbfsSegmentCount;
        var gap = 2.0;
        var segmentWidth = (width - gap * (segmentCount - 1)) / segmentCount;
        if (segmentWidth <= 0) return;

        var normalized = _scale == SignalMeterScale.SPoints
            ? SignalScale.NormalizeSPoints(_dbfs, _s9Dbfs)
            : SignalScale.NormalizeDbfs(_dbfs);
        var lit = (int)Math.Round(normalized * segmentCount);
        if (_scale == SignalMeterScale.SPoints)
        {
            if (_dbfs > SignalScale.S1DbfsFor(_s9Dbfs) && lit == 0) lit = 1;
        }
        else if (_dbfs > -99.5 && lit == 0)
        {
            lit = 1;
        }

        for (var i = 0; i < segmentCount; i++)
        {
            var brush = i < lit
                ? (_scale == SignalMeterScale.SPoints
                    ? (i >= 22 ? _litHigh : i >= 8 ? _litMid : _litLow)
                    : (i >= 21 ? _litHigh : i >= 15 ? _litMid : _litLow))
                : _unlit;
            var x = i * (segmentWidth + gap);
            dc.DrawRoundedRectangle(brush, null, new Rect(x, 0, segmentWidth, height), 2, 2);
        }
    }

    private sealed class SignalMeterAutomationPeer : FrameworkElementAutomationPeer
    {
        public SignalMeterAutomationPeer(SignalMeter owner) : base(owner)
        {
        }

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;

        protected override bool IsContentElementCore() => true;

        protected override bool IsControlElementCore() => true;

        protected override string GetNameCore() =>
            AutomationProperties.GetName(Owner) is { Length: > 0 } name ? name : "Signal meter";

        protected override string GetHelpTextCore() =>
            AutomationProperties.GetHelpText(Owner) is { Length: > 0 } help
                ? help
                : "Segmented signal strength meter for the current channel.";
    }
}
