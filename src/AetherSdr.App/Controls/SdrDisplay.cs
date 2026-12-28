using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AetherSdr.App.Rendering;
using AetherSdr.Core.Engine;

namespace AetherSdr.App.Controls;

/// <summary>
/// Combined RF spectrum and waterfall display with a draggable VFO marker.
/// </summary>
public sealed class SdrDisplay : FrameworkElement
{
    public const int FftSize = 4096;
    private const int WaterfallWidth = 1024;
    private const int WaterfallHeight = 360;
    private const double LeftMargin = 52;
    private const double RightMargin = 14;
    private const double TopMargin = 10;
    private const double BottomMargin = 26;
    private const double Gap = 10;
    private const double MaxDb = 0;
    private const double MaxFrequency = 1_766_000_000;
    public const double MinZoom = 1.0;
    public const double MaxZoom = 32.0;

    private static readonly Brush BackgroundBrush = Freeze(new SolidColorBrush(Color.FromRgb(10, 16, 25)));
    private static readonly Brush SpectrumBackgroundBrush = Freeze(new LinearGradientBrush(
        Color.FromRgb(14, 23, 37), Color.FromRgb(9, 15, 24), new Point(0, 0), new Point(0, 1)));
    private static readonly Brush AmberBrush = Freeze(new SolidColorBrush(Color.FromRgb(255, 180, 84)));
    private static readonly Brush AmberTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(255, 217, 168)));
    private static readonly Brush AmberPillBrush = Freeze(new SolidColorBrush(Color.FromRgb(26, 20, 8)));
    private static readonly Brush MutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(94, 109, 133)));
    private static readonly Brush AxisBrush = Freeze(new SolidColorBrush(Color.FromRgb(132, 148, 173)));
    private static readonly Brush TooltipBrush = Freeze(new SolidColorBrush(Color.FromRgb(14, 22, 36)));
    private static readonly Brush TooltipTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(232, 239, 249)));
    private static readonly Brush StoppedOverlayBrush = Freeze(new SolidColorBrush(Color.FromArgb(165, 6, 10, 16)));
    private static readonly Brush StoppedTitleBrush = Freeze(new SolidColorBrush(Color.FromRgb(232, 239, 249)));
    private static readonly Brush StoppedSubtitleBrush = Freeze(new SolidColorBrush(Color.FromRgb(132, 148, 173)));
    private static readonly Pen GridPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(16, 255, 255, 255)), 1));
    private static readonly Pen VerticalGridPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(12, 255, 255, 255)), 1));
    private static readonly Pen CenterPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(34, 255, 255, 255)), 1) { DashStyle = DashStyles.Dash });
    private static readonly Pen VfoPen = Freeze(new Pen(AmberBrush, 1.5));
    private static readonly Pen VfoBandPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(70, 255, 180, 84)), 1));
    private static readonly Brush VfoBandBrush = Freeze(new SolidColorBrush(Color.FromArgb(20, 255, 180, 84)));
    private static readonly Pen WaterfallBorderPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)), 1));
    private static readonly Pen HoverPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 1) { DashStyle = DashStyles.Dash });
    private static readonly Pen TooltipBorderPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(42, 58, 82)), 1));
    private static readonly Pen PillBorderPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(150, 255, 180, 84)), 1));
    private static readonly Typeface UiTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface UiBoldTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface MonoTypeface = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    private readonly float[] _spectrum = new float[FftSize];
    private readonly float[] _peak = new float[FftSize];
    private readonly float[] _waterfallDb = new float[WaterfallWidth * WaterfallHeight];
    private readonly byte[] _waterfallHistory = new byte[WaterfallWidth * WaterfallHeight * 4];
    private readonly WriteableBitmap _waterfallBitmap;
    private byte[] _waterfallPalette = WaterfallPalette.Bgra;
    private Brush _spectrumFillBrush = Brushes.Transparent;
    private Pen _tracePen = new(Brushes.Transparent, 1.6);
    private Pen _peakPen = new(Brushes.Transparent, 1.0);
    private double _spectrumHue = 188.0;
    private double _spectrumContrast = 1.0;
    private double _spectrumBrightness;
    private double _spectrumFloorDb = -100.0;
    private double _waterfallHue;
    private double _waterfallContrast = 1.0;
    private double _waterfallBrightness;
    private double _waterfallFloorDb = -100.0;
    private bool _sPointsScale;
    private double[] _gridDbValues = { -100.0, -80.0, -60.0, -40.0, -20.0, 0.0 };
    private FormattedText[] _dbLabels = Array.Empty<FormattedText>();
    private FormattedText[] _frequencyLabels = Array.Empty<FormattedText>();
    private FormattedText? _vfoLabel;
    private FormattedText? _hoverLabel;
    private FormattedText? _stoppedTitle;
    private FormattedText? _stoppedSubtitle;

    private double _centerFrequency = 100_000_000;
    private double _vfoFrequency = 100_000_000;
    private double _sampleRate = 2_048_000;
    private double _viewCenterFrequency = 100_000_000;
    private double _viewSpanHz = 2_048_000;
    private double _zoom = 1.0;
    private double _bandwidthHz = 200_000;
    private bool _isLive;
    private double _pixelsPerDip = 1.0;
    private Rect _plotRect;
    private Rect _spectrumRect;
    private Rect _waterfallRect;
    private bool _dragging;
    private bool _hoverActive;
    private double _hoverX;
    private double _hoverY;

    public SdrDisplay()
    {
        ClipToBounds = true;
        Focusable = true;
        Cursor = Cursors.Cross;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear);
        _waterfallBitmap = new WriteableBitmap(WaterfallWidth, WaterfallHeight, 96, 96, PixelFormats.Bgra32, null);
        RebuildSpectrumBrushes();
        RebuildDbLabels();
        RebuildFrequencyLabels();
        RebuildVfoLabel();
        ClearWaterfall();
    }

    public event Action<double>? TuneRequested;

    public event Action<double>? RecenterRequested;

    public event Action<int>? StepRequested;

    public event Action? ZoomChanged;

    public double MinFrequencyHz { get; set; } = 24_000_000;

    public double ZoomFactor => _zoom;

    public double ViewSpanHz => _viewSpanHz;

    public double ViewCenterFrequency => _viewCenterFrequency;

    public double CenterFrequency
    {
        get => _centerFrequency;
        set
        {
            if (Math.Abs(value - _centerFrequency) < 0.5) return;
            _centerFrequency = value;
            _viewCenterFrequency = value;
            ClampViewCenter();
            EnsureVfoVisible();
            RebuildFrequencyLabels();
            ClearWaterfall();
        }
    }

    public double VfoFrequency
    {
        get => _vfoFrequency;
        set
        {
            if (Math.Abs(value - _vfoFrequency) < 0.5) return;
            _vfoFrequency = value;
            if (EnsureVfoVisible())
            {
                RebuildFrequencyLabels();
                ClearWaterfall();
            }
            RebuildVfoLabel();
            InvalidateVisual();
        }
    }

    public double SampleRate
    {
        get => _sampleRate;
        set
        {
            if (Math.Abs(value - _sampleRate) < 0.5) return;
            _sampleRate = value;
            _viewSpanHz = _sampleRate / _zoom;
            ClampViewCenter();
            EnsureVfoVisible();
            RebuildFrequencyLabels();
            ClearWaterfall();
        }
    }

    public double BandwidthHz
    {
        get => _bandwidthHz;
        set
        {
            if (Math.Abs(value - _bandwidthHz) < 0.5) return;
            _bandwidthHz = value;
            InvalidateVisual();
        }
    }

    public bool IsLive
    {
        get => _isLive;
        set
        {
            if (value == _isLive) return;
            _isLive = value;
            InvalidateVisual();
        }
    }

    public void SetSpectrumAppearance(double hue, double contrast, double brightness)
    {
        hue = Math.Clamp(hue, 0.0, 360.0);
        contrast = Math.Clamp(contrast, 0.5, 2.0);
        brightness = Math.Clamp(brightness, -100.0, 100.0);
        if (Math.Abs(hue - _spectrumHue) < 0.01 &&
            Math.Abs(contrast - _spectrumContrast) < 0.001 &&
            Math.Abs(brightness - _spectrumBrightness) < 0.01)
        {
            return;
        }

        _spectrumHue = hue;
        _spectrumContrast = contrast;
        _spectrumBrightness = brightness;
        RebuildSpectrumBrushes();
    }

    public void SetWaterfallAppearance(double hue, double contrast, double brightness)
    {
        hue = Math.Clamp(hue, 0.0, 360.0);
        contrast = Math.Clamp(contrast, 0.5, 2.0);
        brightness = Math.Clamp(brightness, -100.0, 100.0);
        if (Math.Abs(hue - _waterfallHue) < 0.01 &&
            Math.Abs(contrast - _waterfallContrast) < 0.001 &&
            Math.Abs(brightness - _waterfallBrightness) < 0.01)
        {
            return;
        }

        _waterfallHue = hue;
        _waterfallContrast = contrast;
        _waterfallBrightness = brightness;
        _waterfallPalette = WaterfallPalette.Build(_waterfallHue, _waterfallContrast, _waterfallBrightness);
        RebuildWaterfallColors();
        WriteFullWaterfall();
        InvalidateVisual();
    }

    public void SetSpectrumSensitivity(double floorDb)
    {
        floorDb = Math.Clamp(floorDb, -100.0, -1.0);
        if (Math.Abs(floorDb - _spectrumFloorDb) < 0.01) return;
        _spectrumFloorDb = floorDb;
        RebuildDbLabels();
        InvalidateVisual();
    }

    public void SetWaterfallSensitivity(double floorDb)
    {
        floorDb = Math.Clamp(floorDb, -100.0, -1.0);
        if (Math.Abs(floorDb - _waterfallFloorDb) < 0.01) return;
        _waterfallFloorDb = floorDb;
        RebuildWaterfallColors();
        WriteFullWaterfall();
        InvalidateVisual();
    }

    public void SetSignalScale(bool sPoints)
    {
        if (sPoints == _sPointsScale) return;
        _sPointsScale = sPoints;
        RebuildDbLabels();
        if (_hoverActive)
        {
            UpdateHover(new Point(_hoverX, _hoverY));
        }

        InvalidateVisual();
    }

    public void ZoomIn()
    {
        SetZoom(_zoom * 2.0, _vfoFrequency, centerAnchor: true);
    }

    public void ZoomOut()
    {
        SetZoom(_zoom / 2.0, _vfoFrequency, centerAnchor: true);
    }

    public void ResetZoom()
    {
        SetZoom(MinZoom, _centerFrequency, centerAnchor: true);
    }

    public void SetZoom(double zoom, double anchorFrequency, bool centerAnchor)
    {
        var targetZoom = Math.Clamp(zoom, MinZoom, MaxZoom);
        if (Math.Abs(targetZoom - _zoom) < 0.0001) return;

        var newSpan = _sampleRate / targetZoom;
        var anchorNorm = centerAnchor
            ? 0.5
            : Math.Clamp((anchorFrequency - _viewCenterFrequency) / _viewSpanHz + 0.5, 0.0, 1.0);
        var newCenter = anchorFrequency - (anchorNorm - 0.5) * newSpan;

        _zoom = targetZoom;
        _viewSpanHz = newSpan;
        _viewCenterFrequency = newCenter;
        ClampViewCenter();
        EnsureVfoVisible();
        RebuildFrequencyLabels();
        ClearWaterfall();
        ZoomChanged?.Invoke();
    }

    private void ClampViewCenter()
    {
        if (_viewSpanHz >= _sampleRate - 0.5)
        {
            _viewCenterFrequency = _centerFrequency;
            return;
        }

        var halfSpan = _viewSpanHz / 2.0;
        var minCenter = _centerFrequency - _sampleRate / 2.0 + halfSpan;
        var maxCenter = _centerFrequency + _sampleRate / 2.0 - halfSpan;
        _viewCenterFrequency = Math.Clamp(_viewCenterFrequency, minCenter, maxCenter);
    }

    private bool EnsureVfoVisible()
    {
        if (_zoom <= 1.0001) return false;
        var halfSpan = _viewSpanHz / 2.0;
        var left = _viewCenterFrequency - halfSpan;
        var right = _viewCenterFrequency + halfSpan;
        var margin = _viewSpanHz * 0.05;
        if (_vfoFrequency >= left + margin && _vfoFrequency <= right - margin) return false;

        _viewCenterFrequency = _vfoFrequency;
        ClampViewCenter();
        return true;
    }

    public void UpdateFrame(float[] spectrumDb, float[] peakDb)
    {
        var count = Math.Min(FftSize, spectrumDb.Length);
        Array.Copy(spectrumDb, _spectrum, count);
        if (peakDb.Length >= count)
        {
            Array.Copy(peakDb, _peak, count);
        }

        PushWaterfallRow();
        InvalidateVisual();
    }

    public void ClearWaterfall()
    {
        Array.Fill(_waterfallDb, -140f);
        RebuildWaterfallColors();
        WriteFullWaterfall();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width < 120 || height < 120) return;

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (Math.Abs(dpi - _pixelsPerDip) > 0.001)
        {
            _pixelsPerDip = dpi;
            RebuildDbLabels();
            RebuildFrequencyLabels();
            RebuildVfoLabel();
            _stoppedTitle = null;
            _stoppedSubtitle = null;
        }

        dc.PushClip(new RectangleGeometry(new Rect(0, 0, width, height), 12, 12));
        dc.DrawRectangle(BackgroundBrush, null, new Rect(0, 0, width, height));

        var plotWidth = Math.Max(10, width - LeftMargin - RightMargin);
        var plotHeight = Math.Max(10, height - TopMargin - BottomMargin);
        var spectrumHeight = Math.Max(10, (plotHeight - Gap) * 0.57);
        var waterfallHeight = Math.Max(10, plotHeight - spectrumHeight - Gap);
        _plotRect = new Rect(LeftMargin, TopMargin, plotWidth, plotHeight);
        _spectrumRect = new Rect(LeftMargin, TopMargin, plotWidth, spectrumHeight);
        _waterfallRect = new Rect(LeftMargin, TopMargin + spectrumHeight + Gap, plotWidth, waterfallHeight);

        dc.DrawRectangle(SpectrumBackgroundBrush, null, _spectrumRect);

        DrawGrid(dc);
        DrawWaterfall(dc);
        DrawSpectrum(dc);
        DrawVfoMarker(dc);
        DrawHover(dc);
        DrawFrequencyAxis(dc);

        if (!_isLive)
        {
            DrawStoppedOverlay(dc);
        }

        dc.Pop();
    }

    private void DrawGrid(DrawingContext dc)
    {
        for (var i = 0; i < _gridDbValues.Length; i++)
        {
            var y = MapDbToY(_gridDbValues[i]);
            dc.DrawLine(GridPen, new Point(_spectrumRect.Left, y), new Point(_spectrumRect.Right, y));
            var label = _dbLabels[i];
            dc.DrawText(label, new Point(_spectrumRect.Left - 8 - label.Width, y - label.Height / 2));
        }

        for (var i = 0; i < 7; i++)
        {
            var x = _spectrumRect.Left + _spectrumRect.Width * i / 6.0;
            dc.DrawLine(VerticalGridPen, new Point(x, _spectrumRect.Top), new Point(x, _spectrumRect.Bottom));
            dc.DrawLine(VerticalGridPen, new Point(x, _waterfallRect.Top), new Point(x, _waterfallRect.Bottom));
        }

        var centerX = XFromFrequency(_centerFrequency);
        if (centerX >= _spectrumRect.Left && centerX <= _spectrumRect.Right)
        {
            dc.DrawLine(CenterPen, new Point(centerX, _spectrumRect.Top), new Point(centerX, _spectrumRect.Bottom));
        }
    }

    private void DrawWaterfall(DrawingContext dc)
    {
        dc.PushClip(new RectangleGeometry(_waterfallRect));
        dc.DrawImage(_waterfallBitmap, _waterfallRect);
        dc.Pop();
        dc.DrawRectangle(null, WaterfallBorderPen, _waterfallRect);
    }

    private void DrawSpectrum(DrawingContext dc)
    {
        var plotWidth = Math.Max(1, (int)Math.Round(_spectrumRect.Width));
        var pointCount = Math.Min(plotWidth, 720);
        var points = new Point[pointCount];
        var peakPoints = new Point[pointCount];

        var viewLeft = _viewCenterFrequency - _viewSpanHz / 2.0;
        var visibleStart = Math.Clamp((viewLeft - _centerFrequency) / _sampleRate * FftSize + FftSize / 2.0, 0.0, FftSize - 1.0);
        var visibleEnd = Math.Clamp((viewLeft + _viewSpanHz - _centerFrequency) / _sampleRate * FftSize + FftSize / 2.0, 0.0, FftSize - 1.0);
        var binsVisible = Math.Max(1.0, visibleEnd - visibleStart);
        var interpolate = binsVisible < pointCount;

        for (var x = 0; x < pointCount; x++)
        {
            float max;
            float peakMax;
            if (interpolate)
            {
                var b = visibleStart + (x + 0.5) / pointCount * binsVisible;
                var b0 = Math.Clamp((int)Math.Floor(b), 0, FftSize - 1);
                var b1 = Math.Min(FftSize - 1, b0 + 1);
                var frac = (float)(b - b0);
                max = _spectrum[b0] + (_spectrum[b1] - _spectrum[b0]) * frac;
                peakMax = _peak[b0] + (_peak[b1] - _peak[b0]) * frac;
            }
            else
            {
                var binStart = (int)Math.Floor(visibleStart + x / (double)pointCount * binsVisible);
                var binEnd = (int)Math.Ceiling(visibleStart + (x + 1) / (double)pointCount * binsVisible);
                if (binEnd <= binStart) binEnd = binStart + 1;
                binStart = Math.Clamp(binStart, 0, FftSize - 1);
                binEnd = Math.Clamp(binEnd, binStart + 1, FftSize);
                max = -140f;
                peakMax = -140f;
                for (var b = binStart; b < binEnd; b++)
                {
                    if (_spectrum[b] > max) max = _spectrum[b];
                    if (_peak[b] > peakMax) peakMax = _peak[b];
                }
            }

            var px = _spectrumRect.Left + (x + 0.5) * _spectrumRect.Width / pointCount;
            points[x] = new Point(px, MapDbToY(max));
            peakPoints[x] = new Point(px, MapDbToY(peakMax));
        }

        var fill = new StreamGeometry();
        using (var ctx = fill.Open())
        {
            ctx.BeginFigure(new Point(_spectrumRect.Left, _spectrumRect.Bottom), true, true);
            for (var x = 0; x < pointCount; x++)
            {
                ctx.LineTo(points[x], true, false);
            }

            ctx.LineTo(new Point(_spectrumRect.Right, _spectrumRect.Bottom), true, false);
        }

        fill.Freeze();
        dc.DrawGeometry(_spectrumFillBrush, null, fill);

        var peakLine = new StreamGeometry();
        using (var ctx = peakLine.Open())
        {
            ctx.BeginFigure(peakPoints[0], false, false);
            for (var x = 1; x < pointCount; x++)
            {
                ctx.LineTo(peakPoints[x], true, false);
            }
        }

        peakLine.Freeze();
        dc.DrawGeometry(null, _peakPen, peakLine);

        var trace = new StreamGeometry();
        using (var ctx = trace.Open())
        {
            ctx.BeginFigure(points[0], false, false);
            for (var x = 1; x < pointCount; x++)
            {
                ctx.LineTo(points[x], true, false);
            }
        }

        trace.Freeze();
        dc.DrawGeometry(null, _tracePen, trace);
    }

    private void DrawVfoMarker(DrawingContext dc)
    {
        var x = Math.Clamp(XFromFrequency(_vfoFrequency), _spectrumRect.Left, _spectrumRect.Right);
        var bandWidth = Math.Max(2.0, _bandwidthHz / _viewSpanHz * _spectrumRect.Width);
        var bandLeft = Math.Clamp(x - bandWidth / 2.0, _spectrumRect.Left, _spectrumRect.Right);
        var bandRight = Math.Clamp(x + bandWidth / 2.0, _spectrumRect.Left, _spectrumRect.Right);

        dc.DrawRectangle(VfoBandBrush, VfoBandPen, new Rect(bandLeft, _spectrumRect.Top, Math.Max(1, bandRight - bandLeft), _spectrumRect.Height));
        dc.DrawRectangle(VfoBandBrush, VfoBandPen, new Rect(bandLeft, _waterfallRect.Top, Math.Max(1, bandRight - bandLeft), _waterfallRect.Height));
        dc.DrawLine(VfoPen, new Point(x, _spectrumRect.Top), new Point(x, _waterfallRect.Bottom));

        var handle = new StreamGeometry();
        using (var ctx = handle.Open())
        {
            ctx.BeginFigure(new Point(x - 5, _spectrumRect.Top), true, true);
            ctx.LineTo(new Point(x + 5, _spectrumRect.Top), true, false);
            ctx.LineTo(new Point(x, _spectrumRect.Top + 7), true, false);
        }

        handle.Freeze();
        dc.DrawGeometry(AmberBrush, null, handle);

        if (_vfoLabel != null)
        {
            var pillWidth = _vfoLabel.Width + 14;
            var pillHeight = _vfoLabel.Height + 6;
            var pillX = Math.Clamp(x - pillWidth / 2.0, _spectrumRect.Left + 2, _spectrumRect.Right - pillWidth - 2);
            var pillY = _spectrumRect.Top + 8;
            var pillRect = new Rect(pillX, pillY, pillWidth, pillHeight);
            dc.DrawRoundedRectangle(AmberPillBrush, PillBorderPen, pillRect, 6, 6);
            dc.DrawText(_vfoLabel, new Point(pillX + 7, pillY + 3));
        }
    }

    private void DrawHover(DrawingContext dc)
    {
        if (!_hoverActive || _hoverLabel == null) return;
        if (_hoverX < _plotRect.Left || _hoverX > _plotRect.Right) return;

        dc.DrawLine(HoverPen, new Point(_hoverX, _spectrumRect.Top), new Point(_hoverX, _waterfallRect.Bottom));
        if (_hoverY >= _spectrumRect.Top && _hoverY <= _spectrumRect.Bottom)
        {
            dc.DrawLine(HoverPen, new Point(_spectrumRect.Left, _hoverY), new Point(_spectrumRect.Right, _hoverY));
        }

        var boxWidth = _hoverLabel.Width + 14;
        var boxHeight = _hoverLabel.Height + 8;
        var boxX = _hoverX + 12;
        if (boxX + boxWidth > ActualWidth - 8) boxX = _hoverX - boxWidth - 12;
        boxX = Math.Clamp(boxX, 8, Math.Max(8, ActualWidth - boxWidth - 8));
        var boxY = _hoverY - boxHeight - 10;
        if (boxY < 8) boxY = _hoverY + 14;
        boxY = Math.Clamp(boxY, 8, Math.Max(8, ActualHeight - boxHeight - 8));

        var rect = new Rect(boxX, boxY, boxWidth, boxHeight);
        dc.DrawRoundedRectangle(TooltipBrush, TooltipBorderPen, rect, 6, 6);
        dc.DrawText(_hoverLabel, new Point(boxX + 7, boxY + 4));
    }

    private void DrawFrequencyAxis(DrawingContext dc)
    {
        if (_frequencyLabels.Length != 7) return;
        var y = _plotRect.Bottom + 7;
        for (var i = 0; i < 7; i++)
        {
            var label = _frequencyLabels[i];
            var x = _spectrumRect.Left + _spectrumRect.Width * i / 6.0;
            double textX;
            if (i == 0) textX = x;
            else if (i == 6) textX = x - label.Width;
            else textX = x - label.Width / 2.0;
            dc.DrawText(label, new Point(textX, y));
        }
    }

    private void DrawStoppedOverlay(DrawingContext dc)
    {
        dc.DrawRectangle(StoppedOverlayBrush, null, _plotRect);
        _stoppedTitle ??= MakeText("RECEIVER STOPPED", 18, StoppedTitleBrush, UiBoldTypeface);
        _stoppedSubtitle ??= MakeText("Press Start Receiver to resume", 11.5, StoppedSubtitleBrush, UiTypeface);
        var centerX = _plotRect.Left + _plotRect.Width / 2.0;
        var centerY = _plotRect.Top + _plotRect.Height / 2.0;
        dc.DrawText(_stoppedTitle, new Point(centerX - _stoppedTitle.Width / 2.0, centerY - _stoppedTitle.Height - 4));
        dc.DrawText(_stoppedSubtitle, new Point(centerX - _stoppedSubtitle.Width / 2.0, centerY + 6));
    }

    private void PushWaterfallRow()
    {
        var rowBytes = WaterfallWidth * 4;
        Array.Copy(_waterfallDb, 0, _waterfallDb, WaterfallWidth, _waterfallDb.Length - WaterfallWidth);
        Array.Copy(_waterfallHistory, 0, _waterfallHistory, rowBytes, _waterfallHistory.Length - rowBytes);

        var viewLeft = _viewCenterFrequency - _viewSpanHz / 2.0;
        var visibleStart = Math.Clamp((viewLeft - _centerFrequency) / _sampleRate * FftSize + FftSize / 2.0, 0.0, FftSize - 1.0);
        var visibleEnd = Math.Clamp((viewLeft + _viewSpanHz - _centerFrequency) / _sampleRate * FftSize + FftSize / 2.0, 0.0, FftSize - 1.0);
        var binsVisible = Math.Max(1.0, visibleEnd - visibleStart);

        for (var col = 0; col < WaterfallWidth; col++)
        {
            var binStart = (int)Math.Floor(visibleStart + col / (double)WaterfallWidth * binsVisible);
            var binEnd = (int)Math.Ceiling(visibleStart + (col + 1) / (double)WaterfallWidth * binsVisible);
            if (binEnd <= binStart) binEnd = binStart + 1;
            binStart = Math.Clamp(binStart, 0, FftSize - 1);
            binEnd = Math.Clamp(binEnd, binStart + 1, FftSize);
            var max = -140f;
            for (var b = binStart; b < binEnd; b++)
            {
                if (_spectrum[b] > max) max = _spectrum[b];
            }

            _waterfallDb[col] = max;
            var normalized = Math.Clamp((max - (float)_waterfallFloorDb) / (float)(MaxDb - _waterfallFloorDb), 0f, 1f);
            var intensity = (byte)Math.Clamp((int)(normalized * 255f), 0, 255);
            var paletteIndex = intensity * 4;
            var offset = col * 4;
            _waterfallHistory[offset] = _waterfallPalette[paletteIndex];
            _waterfallHistory[offset + 1] = _waterfallPalette[paletteIndex + 1];
            _waterfallHistory[offset + 2] = _waterfallPalette[paletteIndex + 2];
            _waterfallHistory[offset + 3] = 255;
        }

        WriteFullWaterfall();
    }

    private void RebuildWaterfallColors()
    {
        var range = (float)(MaxDb - _waterfallFloorDb);
        for (var i = 0; i < _waterfallDb.Length; i++)
        {
            var normalized = Math.Clamp((_waterfallDb[i] - (float)_waterfallFloorDb) / range, 0f, 1f);
            var intensity = (byte)Math.Clamp((int)(normalized * 255f), 0, 255);
            var paletteIndex = intensity * 4;
            var offset = i * 4;
            _waterfallHistory[offset] = _waterfallPalette[paletteIndex];
            _waterfallHistory[offset + 1] = _waterfallPalette[paletteIndex + 1];
            _waterfallHistory[offset + 2] = _waterfallPalette[paletteIndex + 2];
            _waterfallHistory[offset + 3] = 255;
        }
    }

    private void RebuildSpectrumBrushes()
    {
        var hue = _spectrumHue;
        var contrast = _spectrumContrast;
        var brightness = _spectrumBrightness / 100.0;
        var value = Math.Clamp(1.0 + brightness * 0.8, 0.15, 1.0);
        var saturation = Math.Clamp(0.70 * contrast, 0.10, 1.0);
        var trace = ColorMath.HsvToRgb(hue, saturation, value);
        var peak = ColorMath.HsvToRgb(hue + 20.0, Math.Clamp(saturation * 0.65, 0.05, 1.0), Math.Clamp(value, 0.2, 1.0));
        var fillTopAlpha = (byte)Math.Clamp(78.0 * contrast * (0.55 + 0.45 * value), 8.0, 200.0);
        var fillBottomAlpha = (byte)Math.Clamp(4.0 * contrast, 1.0, 24.0);

        _spectrumFillBrush = Freeze(new LinearGradientBrush(
            Color.FromArgb(fillTopAlpha, trace.R, trace.G, trace.B),
            Color.FromArgb(fillBottomAlpha, trace.R, trace.G, trace.B),
            new Point(0, 0), new Point(0, 1)));
        _tracePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(trace.R, trace.G, trace.B)), 1.6) { LineJoin = PenLineJoin.Round });
        _peakPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(150, peak.R, peak.G, peak.B)), 1.0) { LineJoin = PenLineJoin.Round });
        InvalidateVisual();
    }

    private void WriteFullWaterfall()
    {
        try
        {
            _waterfallBitmap.WritePixels(
                new Int32Rect(0, 0, WaterfallWidth, WaterfallHeight),
                _waterfallHistory,
                WaterfallWidth * 4,
                0);
        }
        catch (COMException)
        {
            // A render pass can briefly hold the bitmap; skip this frame and retry on the next tick.
        }
    }

    private double MapDbToY(double db)
    {
        var normalized = (db - _spectrumFloorDb) / (MaxDb - _spectrumFloorDb);
        return _spectrumRect.Bottom - Math.Clamp(normalized, 0.0, 1.0) * _spectrumRect.Height;
    }

    private void RebuildDbLabels()
    {
        var labels = new FormattedText[6];
        var values = new double[6];
        for (var i = 0; i < 6; i++)
        {
            var db = _spectrumFloorDb + (MaxDb - _spectrumFloorDb) * i / 5.0;
            values[i] = db;
            var text = _sPointsScale
                ? SignalScale.FormatSPoints(db)
                : i == 5 ? "0 dBFS" : $"{db:0}";
            labels[i] = MakeText(text, 10, MutedBrush, UiTypeface);
        }

        _gridDbValues = values;
        _dbLabels = labels;
    }

    private void RebuildFrequencyLabels()
    {
        var labels = new FormattedText[7];
        var decimals = _viewSpanHz < 200_000 ? 4 : 3;
        for (var i = 0; i < 7; i++)
        {
            var offset = (i / 6.0 - 0.5) * _viewSpanHz;
            var frequencyMHz = (_viewCenterFrequency + offset) / 1e6;
            labels[i] = MakeText(frequencyMHz.ToString($"F{decimals}", CultureInfo.InvariantCulture), 10.5, AxisBrush, UiTypeface);
        }

        _frequencyLabels = labels;
    }

    private void RebuildVfoLabel()
    {
        _vfoLabel = MakeText($"{_vfoFrequency / 1e6:F3} MHz", 11.5, AmberTextBrush, MonoTypeface);
    }

    private FormattedText MakeText(string text, double size, Brush brush, Typeface typeface)
    {
        return new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            typeface,
            size,
            brush,
            _pixelsPerDip);
    }

    private double FrequencyFromX(double x)
    {
        if (_plotRect.Width <= 0) return _viewCenterFrequency;
        var normalized = Math.Clamp((x - _spectrumRect.Left) / _spectrumRect.Width, 0.0, 1.0);
        var frequency = _viewCenterFrequency + (normalized - 0.5) * _viewSpanHz;
        return Math.Clamp(frequency, MinFrequencyHz, MaxFrequency);
    }

    private double XFromFrequency(double frequency)
    {
        if (_spectrumRect.Width <= 0) return _spectrumRect.Left;
        var normalized = (frequency - _viewCenterFrequency) / _viewSpanHz + 0.5;
        return _spectrumRect.Left + normalized * _spectrumRect.Width;
    }

    private double DbFromX(double x)
    {
        var normalized = Math.Clamp((x - _spectrumRect.Left) / _spectrumRect.Width, 0.0, 0.999999);
        var frequency = _viewCenterFrequency + (normalized - 0.5) * _viewSpanHz;
        var bin = (int)Math.Round((frequency - _centerFrequency) / _sampleRate * FftSize + FftSize / 2.0);
        bin = Math.Clamp(bin, 0, FftSize - 1);
        return _spectrum[bin];
    }

    private void UpdateHover(Point position)
    {
        _hoverX = position.X;
        _hoverY = position.Y;
        _hoverActive = _plotRect.Contains(position);
        if (!_hoverActive)
        {
            _hoverLabel = null;
            return;
        }

        var frequency = FrequencyFromX(position.X);
        var inSpectrum = position.Y >= _spectrumRect.Top && position.Y <= _spectrumRect.Bottom;
        var db = DbFromX(position.X);
        var levelText = _sPointsScale ? SignalScale.FormatSPoints(db) : $"{db:F1} dBFS";
        var text = inSpectrum
            ? $"{frequency / 1e6:F3} MHz   {levelText}"
            : $"{frequency / 1e6:F3} MHz";
        _hoverLabel = MakeText(text, 11, TooltipTextBrush, UiTypeface);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (!_isLive) return;
        Focus();
        var position = e.GetPosition(this);
        if (!_plotRect.Contains(position)) return;
        var frequency = FrequencyFromX(position.X);
        if (e.ClickCount == 2)
        {
            RecenterRequested?.Invoke(frequency);
            e.Handled = true;
            return;
        }

        _dragging = true;
        CaptureMouse();
        TuneRequested?.Invoke(frequency);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var position = e.GetPosition(this);
        UpdateHover(position);
        if (_dragging && _isLive && e.LeftButton == MouseButtonState.Pressed)
        {
            TuneRequested?.Invoke(FrequencyFromX(position.X));
        }

        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_dragging)
        {
            _dragging = false;
            ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (!_dragging)
        {
            _hoverActive = false;
            _hoverLabel = null;
            InvalidateVisual();
        }
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!_isLive) return;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            var anchor = FrequencyFromX(e.GetPosition(this).X);
            SetZoom(e.Delta > 0 ? _zoom * 2.0 : _zoom / 2.0, anchor, centerAnchor: false);
            e.Handled = true;
            return;
        }

        StepRequested?.Invoke(e.Delta > 0 ? 1 : -1);
        e.Handled = true;
    }

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
