using System.Windows;
using System.Windows.Media;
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
    private static readonly Brush LitLow = Freeze(new SolidColorBrush(Color.FromRgb(74, 222, 128)));
    private static readonly Brush LitMid = Freeze(new SolidColorBrush(Color.FromRgb(255, 180, 84)));
    private static readonly Brush LitHigh = Freeze(new SolidColorBrush(Color.FromRgb(248, 113, 113)));
    private static readonly Brush Unlit = Freeze(new SolidColorBrush(Color.FromRgb(30, 42, 61)));

    private double _dbfs = -120;
    private SignalMeterScale _scale = SignalMeterScale.Dbfs;

    public SignalMeter()
    {
        Height = 10;
        MinWidth = 80;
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
            ? SignalScale.NormalizeSPoints(_dbfs)
            : SignalScale.NormalizeDbfs(_dbfs);
        var lit = (int)Math.Round(normalized * segmentCount);
        if (_scale == SignalMeterScale.SPoints)
        {
            if (_dbfs > SignalScale.S1Dbfs && lit == 0) lit = 1;
        }
        else if (_dbfs > -99.5 && lit == 0)
        {
            lit = 1;
        }

        for (var i = 0; i < segmentCount; i++)
        {
            var brush = i < lit
                ? (_scale == SignalMeterScale.SPoints
                    ? (i >= 22 ? LitHigh : i >= 8 ? LitMid : LitLow)
                    : (i >= 21 ? LitHigh : i >= 15 ? LitMid : LitLow))
                : Unlit;
            var x = i * (segmentWidth + gap);
            dc.DrawRoundedRectangle(brush, null, new Rect(x, 0, segmentWidth, height), 2, 2);
        }
    }

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
