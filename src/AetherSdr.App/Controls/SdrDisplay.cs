using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AetherSdr.App.Rendering;
using AetherSdr.App.Themes;
using AetherSdr.Core.Dsp;
using AetherSdr.Core.Engine;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Controls;

/// <summary>
/// Combined RF spectrum and waterfall display with a draggable VFO marker.
/// </summary>
public sealed class SdrDisplay : FrameworkElement
{
    public const int FftSize = 4096;
    public const int MaxFftSize = 16384;
    private const int WaterfallWidth = 1024;
    private const int MaxWaterfallRows = SpectrumDisplayPolicy.MaxHistoryRows;
    private const double LeftMargin = 52;
    private const double RightMargin = 14;
    private const double TopMargin = 10;
    private const double BottomMargin = 26;
    private const double Gap = 10;
    private const double MaxDb = 0;
    private const double MaxFrequency = 1_766_000_000;
    public const double MinZoom = 1.0;
    public const double MaxZoom = 32.0;

    private Brush _backgroundBrush = Brushes.Black;
    private Brush _spectrumBackgroundBrush = Brushes.Black;
    private Brush _amberBrush = Brushes.Orange;
    private Brush _amberTextBrush = Brushes.Orange;
    private Brush _amberPillBrush = Brushes.Black;
    private Brush _mutedBrush = Brushes.Gray;
    private Brush _axisBrush = Brushes.Gray;
    private Brush _tooltipBrush = Brushes.Black;
    private Brush _tooltipTextBrush = Brushes.White;
    private Brush _stoppedOverlayBrush = Brushes.Black;
    private Brush _stoppedTitleBrush = Brushes.White;
    private Brush _stoppedSubtitleBrush = Brushes.Gray;
    private Pen _gridPen = new(Brushes.Transparent, 1);
    private Pen _verticalGridPen = new(Brushes.Transparent, 1);
    private Pen _centerPen = new(Brushes.Transparent, 1);
    private Pen _vfoPen = new(Brushes.Orange, 1.5);
    private Pen _vfoBandPen = new(Brushes.Transparent, 1);
    private Brush _vfoBandBrush = Brushes.Transparent;
    private Pen _waterfallBorderPen = new(Brushes.Transparent, 1);
    private Pen _hoverPen = new(Brushes.Transparent, 1);
    private Pen _tooltipBorderPen = new(Brushes.Transparent, 1);
    private Pen _pillBorderPen = new(Brushes.Transparent, 1);
    private Pen _markerAPen = new(Brushes.LimeGreen, 1.2);
    private Pen _markerBPen = new(Brushes.Cyan, 1.2);
    private Pen _bandwidthMarkerPen = new(Brushes.Orange, 1.0);
    private Brush _markerABrush = Brushes.LimeGreen;
    private Brush _markerBBrush = Brushes.Cyan;
    private static readonly Typeface UiTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface UiBoldTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface MonoTypeface = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    private readonly float[] _spectrum = new float[MaxFftSize];
    private readonly SpectrumTraceProcessor _traces = new();
    private int _fftSize = FftSize;
    private readonly float[] _waterfallDb = new float[WaterfallWidth * MaxWaterfallRows];
    private readonly byte[] _waterfallHistory = new byte[WaterfallWidth * MaxWaterfallRows * 4];
    private readonly WriteableBitmap _waterfallBitmap;
    private readonly ImageBrush _waterfallBrush;
    private byte[] _waterfallPalette = WaterfallPalette.Bgra;
    private Brush _spectrumFillBrush = Brushes.Transparent;
    private Pen _tracePen = new(Brushes.Transparent, 1.6);
    private Pen _peakPen = new(Brushes.Transparent, 1.0);
    private Pen _minHoldPen = new(Brushes.Transparent, 1.2);
    private Pen _noiseFloorLinePen = new(Brushes.Transparent, 1.0);
    private double _spectrumHue = 188.0;
    private double _spectrumContrast = 1.0;
    private double _spectrumBrightness;
    private double _spectrumFloorDb = -100.0;
    private double _waterfallHue;
    private double _waterfallContrast = 1.0;
    private double _waterfallBrightness;
    private double _waterfallFloorDb = -100.0;
    private WaterfallPalettePreset _waterfallPalettePreset = WaterfallPalettePreset.Magma;
    private double _waterfallGamma = SpectrumDisplayPolicy.DefaultGamma;
    private double _waterfallRowsPerSecond = SpectrumDisplayPolicy.DefaultRowsPerSecond;
    private int _waterfallHistoryRows = SpectrumDisplayPolicy.DefaultHistoryRows;
    private bool _waterfallTimeAxisEnabled = true;
    private string _waterfallCustomMap = string.Empty;
    private double? _markerAFrequency;
    private double? _markerBFrequency;
    private bool _bandwidthMarkersEnabled = true;
    private long _lastWaterfallPushTicks;
    private long _lastTraceTicks;
    private SpectrumTraceMode _traceMode = SpectrumTraceMode.Live;
    private double _peakDecayDbPerSecond = SpectrumDisplayPolicy.DefaultPeakDecayDbPerSecond;
    private double _spectrumSmoothing = SpectrumDisplayPolicy.DefaultSmoothing;
    private double _traceThickness = SpectrumDisplayPolicy.DefaultTraceThickness;
    private bool _noiseFloorLineEnabled;
    private double _noiseFloorLineDb = double.NaN;
    private FormattedText? _noiseFloorLabel;
    private string _noiseFloorLabelText = string.Empty;
    private FormattedText? _centerOffsetLabel;
    private string _centerOffsetLabelText = string.Empty;
    private SpectrumGridDensity _gridDensity = SpectrumGridDensity.Standard;
    private SpectrumFrequencyUnit _frequencyUnit = SpectrumFrequencyUnit.Auto;
    private SpectrumLabelFormat _labelFormat = SpectrumLabelFormat.Standard;
    private bool _sPointsScale;
    private bool _gpuRenderingEnabled = GpuRenderingPolicy.DefaultEnabled;
    private double[] _gridDbValues = { -100.0, -80.0, -60.0, -40.0, -20.0, 0.0 };
    private FormattedText[] _dbLabels = Array.Empty<FormattedText>();
    private FormattedText[] _frequencyLabels = Array.Empty<FormattedText>();
    private int[] _frequencyLabelIndices = Array.Empty<int>();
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
        RenderOptions.SetBitmapScalingMode(this, _gpuRenderingEnabled ? BitmapScalingMode.Linear : BitmapScalingMode.LowQuality);
        _waterfallBitmap = new WriteableBitmap(WaterfallWidth, MaxWaterfallRows, 96, 96, PixelFormats.Bgra32, null);
        _waterfallBrush = new ImageBrush(_waterfallBitmap)
        {
            Stretch = Stretch.Fill,
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
            Viewbox = new Rect(0, 0, 1, _waterfallHistoryRows / (double)MaxWaterfallRows),
        };
        ApplyTheme();
        ClearWaterfall();
    }

    public event Action? MarkersChanged;

    public double? MarkerAFrequency => _markerAFrequency;

    public double? MarkerBFrequency => _markerBFrequency;

    public bool BandwidthMarkersEnabled => _bandwidthMarkersEnabled;

    public void ApplyTheme()
    {
        _backgroundBrush = ThemeManager.GetBrush("DisplayBackgroundBrush");
        _spectrumBackgroundBrush = Freeze(new LinearGradientBrush(
            ThemeManager.GetColor("DisplaySpectrumTopColor"),
            ThemeManager.GetColor("DisplaySpectrumBottomColor"),
            new Point(0, 0),
            new Point(0, 1)));
        _amberBrush = ThemeManager.GetBrush("AmberBrush");
        _amberTextBrush = ThemeManager.GetBrush("DisplayAmberTextBrush");
        _amberPillBrush = ThemeManager.GetBrush("DisplayAmberPillBrush");
        _mutedBrush = ThemeManager.GetBrush("MutedBrush");
        _axisBrush = ThemeManager.GetBrush("DisplayAxisBrush");
        _tooltipBrush = ThemeManager.GetBrush("DisplayTooltipBackgroundBrush");
        _tooltipTextBrush = ThemeManager.GetBrush("DisplayTooltipTextBrush");
        _stoppedOverlayBrush = ThemeManager.GetBrush("DisplayStoppedOverlayBrush");
        _stoppedTitleBrush = ThemeManager.GetBrush("DisplayStoppedTitleBrush");
        _stoppedSubtitleBrush = ThemeManager.GetBrush("DisplayStoppedSubtitleBrush");
        _gridPen = Freeze(new Pen(ThemeManager.GetBrush("DisplayGridBrush"), 1));
        _verticalGridPen = Freeze(new Pen(ThemeManager.GetBrush("DisplayVerticalGridBrush"), 1));
        _centerPen = Freeze(new Pen(ThemeManager.GetBrush("DisplayCenterBrush"), 1) { DashStyle = DashStyles.Dash });
        _vfoPen = Freeze(new Pen(_amberBrush, 1.5));
        _vfoBandPen = Freeze(new Pen(ThemeManager.GetBrush("DisplayVfoBandBrush"), 1));
        _vfoBandBrush = ThemeManager.GetBrush("DisplayVfoBandBrush");
        _waterfallBorderPen = Freeze(new Pen(ThemeManager.GetBrush("DisplayWaterfallBorderBrush"), 1));
        _hoverPen = Freeze(new Pen(ThemeManager.GetBrush("DisplayHoverBrush"), 1) { DashStyle = DashStyles.Dash });
        _tooltipBorderPen = Freeze(new Pen(ThemeManager.GetBrush("DisplayTooltipBorderBrush"), 1));
        _pillBorderPen = Freeze(new Pen(ThemeManager.GetBrush("DisplayPillBorderBrush"), 1));
        _markerABrush = ThemeManager.GetBrush("GreenBrush");
        _markerBBrush = ThemeManager.GetBrush("AccentBrush");
        _markerAPen = Freeze(new Pen(_markerABrush, 1.2));
        _markerBPen = Freeze(new Pen(_markerBBrush, 1.2));
        _bandwidthMarkerPen = Freeze(new Pen(_amberBrush, 1.0) { DashStyle = DashStyles.Dash });
        _noiseFloorLinePen = Freeze(new Pen(_axisBrush, 1.0) { DashStyle = DashStyles.Dash });
        _noiseFloorLabel = null;
        _noiseFloorLabelText = string.Empty;
        _centerOffsetLabel = null;
        _centerOffsetLabelText = string.Empty;
        _stoppedTitle = null;
        _stoppedSubtitle = null;
        _hoverLabel = null;
        RebuildSpectrumBrushes();
        RebuildDbLabels();
        RebuildFrequencyLabels();
        RebuildVfoLabel();
        InvalidateVisual();
    }

    public event Action<double>? TuneRequested;

    public event Action<double>? RecenterRequested;

    public event Action<int>? StepRequested;

    public event Action? ZoomChanged;

    public bool GpuRenderingEnabled => _gpuRenderingEnabled;

    public void SetGpuRenderingEnabled(bool enabled)
    {
        if (_gpuRenderingEnabled == enabled) return;
        _gpuRenderingEnabled = enabled;
        RenderOptions.SetBitmapScalingMode(this, enabled ? BitmapScalingMode.Linear : BitmapScalingMode.LowQuality);
        InvalidateVisual();
    }

    public double MinFrequencyHz { get; set; } = 24_000_000;

    public double ZoomFactor => _zoom;

    public WheelBehavior MouseWheelMode { get; set; } = WheelBehavior.SelectedStep;

    protected override AutomationPeer OnCreateAutomationPeer() => new SdrDisplayAutomationPeer(this);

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

    public void SetWaterfallAppearance(
        double hue,
        double contrast,
        double brightness,
        WaterfallPalettePreset preset = WaterfallPalettePreset.Magma,
        double gamma = SpectrumDisplayPolicy.DefaultGamma,
        string? customColorMap = null)
    {
        hue = Math.Clamp(hue, 0.0, 360.0);
        contrast = Math.Clamp(contrast, 0.5, 2.0);
        brightness = Math.Clamp(brightness, -100.0, 100.0);
        preset = SpectrumDisplayPolicy.NormalizePalette(preset);
        gamma = SpectrumDisplayPolicy.NormalizeGamma(gamma);
        var normalizedMap = WaterfallColorMap.IsValid(customColorMap)
            ? WaterfallColorMap.Serialize(WaterfallColorMap.Parse(customColorMap))
            : string.Empty;
        if (Math.Abs(hue - _waterfallHue) < 0.01 &&
            Math.Abs(contrast - _waterfallContrast) < 0.001 &&
            Math.Abs(brightness - _waterfallBrightness) < 0.01 &&
            preset == _waterfallPalettePreset &&
            Math.Abs(gamma - _waterfallGamma) < 0.001 &&
            string.Equals(normalizedMap, _waterfallCustomMap, StringComparison.Ordinal))
        {
            return;
        }

        _waterfallHue = hue;
        _waterfallContrast = contrast;
        _waterfallBrightness = brightness;
        _waterfallPalettePreset = preset;
        _waterfallGamma = gamma;
        _waterfallCustomMap = normalizedMap;
        _waterfallPalette = _waterfallCustomMap.Length > 0
            ? WaterfallPalette.BuildCustom(
                _waterfallCustomMap,
                _waterfallHue,
                _waterfallContrast,
                _waterfallBrightness,
                _waterfallGamma)
            : WaterfallPalette.Build(
                _waterfallPalettePreset,
                _waterfallHue,
                _waterfallContrast,
                _waterfallBrightness,
                _waterfallGamma);
        RebuildWaterfallColors();
        WriteFullWaterfall();
        InvalidateVisual();
    }

    public void SetMarkers(double? markerAFrequencyHz, double? markerBFrequencyHz)
    {
        _markerAFrequency = markerAFrequencyHz.HasValue && markerAFrequencyHz.Value > 0 ? markerAFrequencyHz : null;
        _markerBFrequency = markerBFrequencyHz.HasValue && markerBFrequencyHz.Value > 0 ? markerBFrequencyHz : null;
        InvalidateVisual();
    }

    public void SetBandwidthMarkersEnabled(bool enabled)
    {
        if (_bandwidthMarkersEnabled == enabled) return;
        _bandwidthMarkersEnabled = enabled;
        InvalidateVisual();
    }

    public void SetWaterfallSpeed(double rowsPerSecond, int historyRows)
    {
        rowsPerSecond = SpectrumDisplayPolicy.NormalizeRowsPerSecond(rowsPerSecond);
        historyRows = SpectrumDisplayPolicy.NormalizeHistoryRows(historyRows);
        var speedChanged = Math.Abs(rowsPerSecond - _waterfallRowsPerSecond) >= 0.001;
        var rowsChanged = historyRows != _waterfallHistoryRows;
        if (!speedChanged && !rowsChanged) return;

        _waterfallRowsPerSecond = rowsPerSecond;
        if (rowsChanged)
        {
            var previousRows = _waterfallHistoryRows;
            _waterfallHistoryRows = historyRows;
            if (historyRows > previousRows)
            {
                var fillDb = SpectrumDisplayPolicy.TraceFloorDb;
                var floorB = _waterfallPalette[0];
                var floorG = _waterfallPalette[1];
                var floorR = _waterfallPalette[2];
                for (var row = previousRows; row < historyRows; row++)
                {
                    var dbOffset = row * WaterfallWidth;
                    Array.Fill(_waterfallDb, fillDb, dbOffset, WaterfallWidth);
                    var byteOffset = dbOffset * 4;
                    for (var col = 0; col < WaterfallWidth; col++)
                    {
                        var offset = byteOffset + col * 4;
                        _waterfallHistory[offset] = floorB;
                        _waterfallHistory[offset + 1] = floorG;
                        _waterfallHistory[offset + 2] = floorR;
                        _waterfallHistory[offset + 3] = 255;
                    }
                }
            }

            WriteFullWaterfall();
            UpdateWaterfallBrushViewbox();
            InvalidateVisual();
        }
    }

    public void SetWaterfallTimeAxis(bool enabled)
    {
        if (_waterfallTimeAxisEnabled == enabled) return;
        _waterfallTimeAxisEnabled = enabled;
        InvalidateVisual();
    }

    public void SetTraceSettings(SpectrumTraceMode mode, double peakDecayDbPerSecond)
    {
        mode = SpectrumDisplayPolicy.NormalizeTraceMode(mode);
        peakDecayDbPerSecond = SpectrumDisplayPolicy.NormalizePeakDecay(peakDecayDbPerSecond);
        if (mode == _traceMode &&
            Math.Abs(peakDecayDbPerSecond - _peakDecayDbPerSecond) < 0.001)
        {
            return;
        }

        _traceMode = mode;
        _peakDecayDbPerSecond = peakDecayDbPerSecond;
        InvalidateVisual();
    }

    public void ClearTraces()
    {
        _traces.Reset();
        _lastTraceTicks = 0;
        InvalidateVisual();
    }

    public void SetSpectrumSmoothing(double smoothing)
    {
        smoothing = SpectrumDisplayPolicy.NormalizeSmoothing(smoothing);
        if (Math.Abs(smoothing - _spectrumSmoothing) < 0.001) return;
        _spectrumSmoothing = smoothing;
        InvalidateVisual();
    }

    public void SetGridStyle(
        SpectrumGridDensity density,
        SpectrumFrequencyUnit frequencyUnit,
        SpectrumLabelFormat labelFormat)
    {
        density = SpectrumDisplayPolicy.NormalizeGridDensity(density);
        frequencyUnit = SpectrumDisplayPolicy.NormalizeFrequencyUnit(frequencyUnit);
        labelFormat = SpectrumDisplayPolicy.NormalizeLabelFormat(labelFormat);
        if (density == _gridDensity &&
            frequencyUnit == _frequencyUnit &&
            labelFormat == _labelFormat)
        {
            return;
        }

        _gridDensity = density;
        _frequencyUnit = frequencyUnit;
        _labelFormat = labelFormat;
        RebuildDbLabels();
        RebuildFrequencyLabels();
        InvalidateVisual();
    }

    public void SetTraceThickness(double thickness)
    {
        thickness = SpectrumDisplayPolicy.NormalizeTraceThickness(thickness);
        if (Math.Abs(thickness - _traceThickness) < 0.001) return;
        _traceThickness = thickness;
        RebuildSpectrumBrushes();
        InvalidateVisual();
    }

    public void SetNoiseFloorLine(bool enabled, double noiseFloorDb)
    {
        var normalizedDb = double.IsFinite(noiseFloorDb) ? noiseFloorDb : double.NaN;
        var sameDb = (double.IsNaN(normalizedDb) && double.IsNaN(_noiseFloorLineDb)) ||
                     Math.Abs(normalizedDb - _noiseFloorLineDb) < 0.001;
        if (enabled == _noiseFloorLineEnabled && sameDb) return;
        _noiseFloorLineEnabled = enabled;
        _noiseFloorLineDb = normalizedDb;
        if (!sameDb)
        {
            _noiseFloorLabel = null;
            _noiseFloorLabelText = string.Empty;
        }

        InvalidateVisual();
    }

    public void SetViewPreset(double centerFrequencyHz, double spanHz)
    {
        if (!double.IsFinite(centerFrequencyHz) || !double.IsFinite(spanHz) || spanHz <= 0.0) return;
        var zoom = Math.Clamp(_sampleRate / spanHz, MinZoom, MaxZoom);
        _zoom = zoom;
        _viewSpanHz = _sampleRate / zoom;
        _viewCenterFrequency = centerFrequencyHz;
        ClampViewCenter();
        RebuildFrequencyLabels();
        ClearWaterfall();
        ClearTraces();
        ZoomChanged?.Invoke();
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

    public void UpdateFrame(float[] spectrumDb, int? fftSize = null)
    {
        var requested = fftSize ?? spectrumDb.Length;
        var count = Math.Min(Math.Clamp(requested, 16, MaxFftSize), spectrumDb.Length);
        if (count <= 0) return;
        _fftSize = count;
        Array.Copy(spectrumDb, _spectrum, count);
        var now = Stopwatch.GetTimestamp();
        var elapsedSeconds = _lastTraceTicks == 0
            ? 0.0
            : (now - _lastTraceTicks) / (double)Stopwatch.Frequency;
        _lastTraceTicks = now;
        _traces.Update(_spectrum.AsSpan(0, count), count, elapsedSeconds, _peakDecayDbPerSecond, SpectrumDisplayPolicy.DefaultAverageAlpha, _spectrumSmoothing);
        PushWaterfallRow(now);
        InvalidateVisual();
    }

    public void ClearWaterfall()
    {
        Array.Fill(_waterfallDb, SpectrumDisplayPolicy.TraceFloorDb);
        RebuildWaterfallColors();
        WriteFullWaterfall();
        _lastWaterfallPushTicks = 0;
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
        dc.DrawRectangle(_backgroundBrush, null, new Rect(0, 0, width, height));

        var plotWidth = Math.Max(10, width - LeftMargin - RightMargin);
        var plotHeight = Math.Max(10, height - TopMargin - BottomMargin);
        var spectrumHeight = Math.Max(10, (plotHeight - Gap) * 0.57);
        var waterfallHeight = Math.Max(10, plotHeight - spectrumHeight - Gap);
        _plotRect = new Rect(LeftMargin, TopMargin, plotWidth, plotHeight);
        _spectrumRect = new Rect(LeftMargin, TopMargin, plotWidth, spectrumHeight);
        _waterfallRect = new Rect(LeftMargin, TopMargin + spectrumHeight + Gap, plotWidth, waterfallHeight);

        dc.DrawRectangle(_spectrumBackgroundBrush, null, _spectrumRect);

        DrawGrid(dc);
        DrawWaterfall(dc);
        DrawSpectrum(dc);
        DrawNoiseFloorLine(dc);
        DrawCenterOffsetMarker(dc);
        DrawVfoMarker(dc);
        DrawBandwidthMarkers(dc);
        DrawMarkers(dc);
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
            dc.DrawLine(_gridPen, new Point(_spectrumRect.Left, y), new Point(_spectrumRect.Right, y));
            var label = _dbLabels[i];
            dc.DrawText(label, new Point(_spectrumRect.Left - 8 - label.Width, y - label.Height / 2));
        }

        var verticalDivisions = SpectrumDisplayPolicy.VerticalDivisions(_gridDensity);
        for (var i = 0; i <= verticalDivisions; i++)
        {
            var x = _spectrumRect.Left + _spectrumRect.Width * i / verticalDivisions;
            dc.DrawLine(_verticalGridPen, new Point(x, _spectrumRect.Top), new Point(x, _spectrumRect.Bottom));
            dc.DrawLine(_verticalGridPen, new Point(x, _waterfallRect.Top), new Point(x, _waterfallRect.Bottom));
        }

        var centerX = XFromFrequency(_centerFrequency);
        if (centerX >= _spectrumRect.Left && centerX <= _spectrumRect.Right)
        {
            dc.DrawLine(_centerPen, new Point(centerX, _spectrumRect.Top), new Point(centerX, _spectrumRect.Bottom));
        }
    }

    private void DrawWaterfall(DrawingContext dc)
    {
        dc.PushClip(new RectangleGeometry(_waterfallRect));
        dc.DrawRectangle(_waterfallBrush, null, _waterfallRect);
        dc.Pop();
        dc.DrawRectangle(null, _waterfallBorderPen, _waterfallRect);
        if (_waterfallTimeAxisEnabled) DrawWaterfallTimeAxis(dc);
    }

    private void DrawWaterfallTimeAxis(DrawingContext dc)
    {
        const int divisions = 4;
        for (var i = 0; i <= divisions; i++)
        {
            var fraction = i / (double)divisions;
            var seconds = SpectrumDisplayPolicy.WaterfallAgeSeconds(fraction, _waterfallHistoryRows, _waterfallRowsPerSecond);
            var label = MakeText(SpectrumDisplayPolicy.FormatWaterfallAge(seconds), 9.5, _mutedBrush, UiTypeface);
            var centerY = _waterfallRect.Top + _waterfallRect.Height * fraction;
            var y = i == 0 ? centerY : i == divisions ? centerY - label.Height : centerY - label.Height / 2.0;
            dc.DrawText(label, new Point(_waterfallRect.Left - 8 - label.Width, y));
            if (i > 0 && i < divisions)
            {
                dc.DrawLine(_gridPen, new Point(_waterfallRect.Left - 4, centerY), new Point(_waterfallRect.Left, centerY));
            }
        }
    }

    private void DrawSpectrum(DrawingContext dc)
    {
        var plotWidth = Math.Max(1, (int)Math.Round(_spectrumRect.Width));
        var pointCount = Math.Min(plotWidth, 720);
        var points = new Point[pointCount];
        var peakPoints = new Point[pointCount];
        var maxHoldPoints = new Point[pointCount];
        var minHoldPoints = new Point[pointCount];
        var traceReady = _traces.Count >= _fftSize;
        var traceSource = traceReady
            ? _traces.ForMode(_traceMode)
            : _spectrum.AsSpan(0, _fftSize);
        var peakSource = traceReady
            ? _traces.Peak
            : _spectrum.AsSpan(0, _fftSize);
        var maxHoldSource = traceReady ? _traces.MaxHold : traceSource;
        var minHoldSource = traceReady ? _traces.MinHold : traceSource;
        var minMaxMode = _traceMode == SpectrumTraceMode.MinMaxHold;

        var viewLeft = _viewCenterFrequency - _viewSpanHz / 2.0;
        var visibleStart = Math.Clamp((viewLeft - _centerFrequency) / _sampleRate * _fftSize + _fftSize / 2.0, 0.0, _fftSize - 1.0);
        var visibleEnd = Math.Clamp((viewLeft + _viewSpanHz - _centerFrequency) / _sampleRate * _fftSize + _fftSize / 2.0, 0.0, _fftSize - 1.0);
        var binsVisible = Math.Max(1.0, visibleEnd - visibleStart);
        var interpolate = binsVisible < pointCount;

        for (var x = 0; x < pointCount; x++)
        {
            var max = SampleVisible(traceSource, x, pointCount, visibleStart, binsVisible, interpolate, _fftSize, true);
            var peakMax = SampleVisible(peakSource, x, pointCount, visibleStart, binsVisible, interpolate, _fftSize, true);
            var px = _spectrumRect.Left + (x + 0.5) * _spectrumRect.Width / pointCount;
            points[x] = new Point(px, MapDbToY(max));
            peakPoints[x] = new Point(px, MapDbToY(peakMax));
            if (minMaxMode)
            {
                var maxHold = SampleVisible(maxHoldSource, x, pointCount, visibleStart, binsVisible, interpolate, _fftSize, true);
                var minHold = SampleVisible(minHoldSource, x, pointCount, visibleStart, binsVisible, interpolate, _fftSize, false);
                maxHoldPoints[x] = new Point(px, MapDbToY(maxHold));
                minHoldPoints[x] = new Point(px, MapDbToY(minHold));
            }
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

        if (minMaxMode)
        {
            DrawPolyline(dc, maxHoldPoints, _tracePen);
            DrawPolyline(dc, minHoldPoints, _minHoldPen);
        }
        else
        {
            DrawPolyline(dc, peakPoints, _peakPen);
            DrawPolyline(dc, points, _tracePen);
        }
    }

    private static void DrawPolyline(DrawingContext dc, Point[] points, Pen pen)
    {
        if (points.Length == 0) return;
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(points[0], false, false);
            for (var x = 1; x < points.Length; x++)
            {
                ctx.LineTo(points[x], true, false);
            }
        }

        geometry.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }

    private static float SampleVisible(
        ReadOnlySpan<float> source,
        int x,
        int pointCount,
        double visibleStart,
        double binsVisible,
        bool interpolate,
        int fftSize,
        bool takeMax)
    {
        if (interpolate)
        {
            var b = visibleStart + (x + 0.5) / pointCount * binsVisible;
            var b0 = Math.Clamp((int)Math.Floor(b), 0, fftSize - 1);
            var b1 = Math.Min(fftSize - 1, b0 + 1);
            var frac = (float)(b - b0);
            return source[b0] + (source[b1] - source[b0]) * frac;
        }

        var binStart = (int)Math.Floor(visibleStart + x / (double)pointCount * binsVisible);
        var binEnd = (int)Math.Ceiling(visibleStart + (x + 1) / (double)pointCount * binsVisible);
        if (binEnd <= binStart) binEnd = binStart + 1;
        binStart = Math.Clamp(binStart, 0, fftSize - 1);
        binEnd = Math.Clamp(binEnd, binStart + 1, fftSize);
        var best = takeMax ? -140f : 140f;
        for (var b = binStart; b < binEnd; b++)
        {
            if (takeMax)
            {
                if (source[b] > best) best = source[b];
            }
            else
            {
                if (source[b] < best) best = source[b];
            }
        }

        return best;
    }

    private void DrawNoiseFloorLine(DrawingContext dc)
    {
        if (!_noiseFloorLineEnabled || !double.IsFinite(_noiseFloorLineDb)) return;
        if (_noiseFloorLineDb < _spectrumFloorDb || _noiseFloorLineDb > MaxDb) return;
        var y = MapDbToY(_noiseFloorLineDb);
        dc.DrawLine(_noiseFloorLinePen, new Point(_spectrumRect.Left, y), new Point(_spectrumRect.Right, y));
        var text = SpectrumDisplayPolicy.FormatNoiseFloorLineLabel(_noiseFloorLineDb);
        if (_noiseFloorLabel == null || !string.Equals(text, _noiseFloorLabelText, StringComparison.Ordinal))
        {
            _noiseFloorLabelText = text;
            _noiseFloorLabel = MakeText(text, 10, _tooltipTextBrush, MonoTypeface);
        }

        var label = _noiseFloorLabel;
        var pillWidth = label.Width + 12;
        var pillHeight = label.Height + 6;
        var pillX = _spectrumRect.Right - pillWidth - 6;
        var pillY = y - pillHeight - 6;
        if (pillY < _spectrumRect.Top + 4) pillY = y + 6;
        var rect = new Rect(pillX, pillY, pillWidth, pillHeight);
        dc.DrawRoundedRectangle(_tooltipBrush, _tooltipBorderPen, rect, 4, 4);
        dc.DrawText(label, new Point(pillX + 6, pillY + 3));
    }

    private void DrawCenterOffsetMarker(DrawingContext dc)
    {
        var centerX = XFromFrequency(_centerFrequency);
        if (centerX < _spectrumRect.Left || centerX > _spectrumRect.Right) return;
        var text = SpectrumDisplayPolicy.FormatCenterOffsetLabel(_vfoFrequency - _centerFrequency);
        if (_centerOffsetLabel == null || !string.Equals(text, _centerOffsetLabelText, StringComparison.Ordinal))
        {
            _centerOffsetLabelText = text;
            _centerOffsetLabel = MakeText(text, 10, _tooltipTextBrush, MonoTypeface);
        }

        var label = _centerOffsetLabel;
        var pillWidth = label.Width + 12;
        var pillHeight = label.Height + 6;
        var pillX = Math.Clamp(centerX - pillWidth / 2.0, _spectrumRect.Left + 4, _spectrumRect.Right - pillWidth - 4);
        var pillY = _spectrumRect.Bottom - pillHeight - 6;
        var rect = new Rect(pillX, pillY, pillWidth, pillHeight);
        dc.DrawRoundedRectangle(_tooltipBrush, _tooltipBorderPen, rect, 4, 4);
        dc.DrawText(label, new Point(pillX + 6, pillY + 3));
    }

    private void DrawVfoMarker(DrawingContext dc)
    {
        var x = Math.Clamp(XFromFrequency(_vfoFrequency), _spectrumRect.Left, _spectrumRect.Right);
        var bandWidth = Math.Max(2.0, _bandwidthHz / _viewSpanHz * _spectrumRect.Width);
        var bandLeft = Math.Clamp(x - bandWidth / 2.0, _spectrumRect.Left, _spectrumRect.Right);
        var bandRight = Math.Clamp(x + bandWidth / 2.0, _spectrumRect.Left, _spectrumRect.Right);

        dc.DrawRectangle(_vfoBandBrush, _vfoBandPen, new Rect(bandLeft, _spectrumRect.Top, Math.Max(1, bandRight - bandLeft), _spectrumRect.Height));
        dc.DrawRectangle(_vfoBandBrush, _vfoBandPen, new Rect(bandLeft, _waterfallRect.Top, Math.Max(1, bandRight - bandLeft), _waterfallRect.Height));
        dc.DrawLine(_vfoPen, new Point(x, _spectrumRect.Top), new Point(x, _waterfallRect.Bottom));

        var handle = new StreamGeometry();
        using (var ctx = handle.Open())
        {
            ctx.BeginFigure(new Point(x - 5, _spectrumRect.Top), true, true);
            ctx.LineTo(new Point(x + 5, _spectrumRect.Top), true, false);
            ctx.LineTo(new Point(x, _spectrumRect.Top + 7), true, false);
        }

        handle.Freeze();
        dc.DrawGeometry(_amberBrush, null, handle);

        if (_vfoLabel != null)
        {
            var pillWidth = _vfoLabel.Width + 14;
            var pillHeight = _vfoLabel.Height + 6;
            var pillX = Math.Clamp(x - pillWidth / 2.0, _spectrumRect.Left + 2, _spectrumRect.Right - pillWidth - 2);
            var pillY = _spectrumRect.Top + 8;
            var pillRect = new Rect(pillX, pillY, pillWidth, pillHeight);
            dc.DrawRoundedRectangle(_amberPillBrush, _pillBorderPen, pillRect, 6, 6);
            dc.DrawText(_vfoLabel, new Point(pillX + 7, pillY + 3));
        }
    }

    private void DrawBandwidthMarkers(DrawingContext dc)
    {
        if (!_bandwidthMarkersEnabled || _bandwidthHz <= 0) return;
        var edges = SpectrumMarkerPolicy.BandwidthEdges(_vfoFrequency, _bandwidthHz);
        var lowX = XFromFrequency(edges.LowHz);
        var highX = XFromFrequency(edges.HighHz);
        if (lowX >= _spectrumRect.Left && lowX <= _spectrumRect.Right)
        {
            dc.DrawLine(_bandwidthMarkerPen, new Point(lowX, _spectrumRect.Top), new Point(lowX, _waterfallRect.Bottom));
        }

        if (highX >= _spectrumRect.Left && highX <= _spectrumRect.Right)
        {
            dc.DrawLine(_bandwidthMarkerPen, new Point(highX, _spectrumRect.Top), new Point(highX, _waterfallRect.Bottom));
        }

        var text = "BW " + SpectrumMarkerPolicy.FormatBandwidth(_bandwidthHz);
        var label = MakeText(text, 9.5, _tooltipTextBrush, MonoTypeface);
        var pillWidth = label.Width + 10;
        var pillHeight = label.Height + 5;
        var centerX = XFromFrequency(_vfoFrequency);
        var pillX = Math.Clamp(centerX - pillWidth / 2.0, _spectrumRect.Left + 4, _spectrumRect.Right - pillWidth - 4);
        var pillY = _spectrumRect.Bottom - pillHeight - 6;
        var rect = new Rect(pillX, pillY, pillWidth, pillHeight);
        dc.DrawRoundedRectangle(_tooltipBrush, _tooltipBorderPen, rect, 4, 4);
        dc.DrawText(label, new Point(pillX + 5, pillY + 2.5));
    }

    private void DrawMarkers(DrawingContext dc)
    {
        DrawSingleMarker(dc, _markerAFrequency, "A", _markerAPen, 0);
        DrawSingleMarker(dc, _markerBFrequency, "B", _markerBPen, 1);
        if (_markerAFrequency.HasValue && _markerBFrequency.HasValue)
        {
            var xA = XFromFrequency(_markerAFrequency.Value);
            var xB = XFromFrequency(_markerBFrequency.Value);
            if (xA >= _spectrumRect.Left && xA <= _spectrumRect.Right &&
                xB >= _spectrumRect.Left && xB <= _spectrumRect.Right)
            {
                var text = SpectrumMarkerPolicy.FormatDelta(_markerAFrequency.Value, _markerBFrequency.Value);
                var label = MakeText(text, 10, _tooltipTextBrush, MonoTypeface);
                var pillWidth = label.Width + 12;
                var pillHeight = label.Height + 6;
                var midX = (xA + xB) / 2.0;
                var pillX = Math.Clamp(midX - pillWidth / 2.0, _spectrumRect.Left + 4, _spectrumRect.Right - pillWidth - 4);
                var pillY = _waterfallRect.Bottom - pillHeight - 4;
                var rect = new Rect(pillX, pillY, pillWidth, pillHeight);
                dc.DrawRoundedRectangle(_tooltipBrush, _tooltipBorderPen, rect, 4, 4);
                dc.DrawText(label, new Point(pillX + 6, pillY + 3));
            }
        }
    }

    private void DrawSingleMarker(DrawingContext dc, double? frequencyHz, string name, Pen pen, int slot)
    {
        if (!frequencyHz.HasValue) return;
        var x = XFromFrequency(frequencyHz.Value);
        if (x < _spectrumRect.Left || x > _spectrumRect.Right) return;
        dc.DrawLine(pen, new Point(x, _spectrumRect.Top), new Point(x, _waterfallRect.Bottom));
        var text = name + " " + SpectrumMarkerPolicy.FormatFrequency(frequencyHz.Value);
        var label = MakeText(text, 9.5, _tooltipTextBrush, MonoTypeface);
        var pillWidth = label.Width + 10;
        var pillHeight = label.Height + 5;
        var pillX = Math.Clamp(x - pillWidth / 2.0, _spectrumRect.Left + 4, _spectrumRect.Right - pillWidth - 4);
        var pillY = _waterfallRect.Top + 4 + slot * (pillHeight + 3);
        var rect = new Rect(pillX, pillY, pillWidth, pillHeight);
        dc.DrawRoundedRectangle(_tooltipBrush, _tooltipBorderPen, rect, 4, 4);
        dc.DrawText(label, new Point(pillX + 5, pillY + 2.5));
    }

    private void DrawHover(DrawingContext dc)
    {
        if (!_hoverActive || _hoverLabel == null) return;
        if (_hoverX < _plotRect.Left || _hoverX > _plotRect.Right) return;

        dc.DrawLine(_hoverPen, new Point(_hoverX, _spectrumRect.Top), new Point(_hoverX, _waterfallRect.Bottom));
        if (_hoverY >= _spectrumRect.Top && _hoverY <= _spectrumRect.Bottom)
        {
            dc.DrawLine(_hoverPen, new Point(_spectrumRect.Left, _hoverY), new Point(_spectrumRect.Right, _hoverY));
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
        dc.DrawRoundedRectangle(_tooltipBrush, _tooltipBorderPen, rect, 6, 6);
        dc.DrawText(_hoverLabel, new Point(boxX + 7, boxY + 4));
    }

    private void DrawFrequencyAxis(DrawingContext dc)
    {
        if (_frequencyLabels.Length == 0 || _frequencyLabels.Length != _frequencyLabelIndices.Length) return;
        var divisions = SpectrumDisplayPolicy.VerticalDivisions(_gridDensity);
        var y = _plotRect.Bottom + 7;
        for (var i = 0; i < _frequencyLabels.Length; i++)
        {
            var label = _frequencyLabels[i];
            var index = _frequencyLabelIndices[i];
            var x = _spectrumRect.Left + _spectrumRect.Width * index / divisions;
            double textX;
            if (index == 0) textX = x;
            else if (index == divisions) textX = x - label.Width;
            else textX = x - label.Width / 2.0;
            dc.DrawText(label, new Point(textX, y));
        }
    }

    private void DrawStoppedOverlay(DrawingContext dc)
    {
        dc.DrawRectangle(_stoppedOverlayBrush, null, _plotRect);
        _stoppedTitle ??= MakeText("RECEIVER STOPPED", 18, _stoppedTitleBrush, UiBoldTypeface);
        _stoppedSubtitle ??= MakeText("Press Start Receiver to resume", 11.5, _stoppedSubtitleBrush, UiTypeface);
        var centerX = _plotRect.Left + _plotRect.Width / 2.0;
        var centerY = _plotRect.Top + _plotRect.Height / 2.0;
        dc.DrawText(_stoppedTitle, new Point(centerX - _stoppedTitle.Width / 2.0, centerY - _stoppedTitle.Height - 4));
        dc.DrawText(_stoppedSubtitle, new Point(centerX - _stoppedSubtitle.Width / 2.0, centerY + 6));
    }

    private void PushWaterfallRow(long now)
    {
        if (_lastWaterfallPushTicks != 0)
        {
            var minInterval = Stopwatch.Frequency / _waterfallRowsPerSecond;
            if (now - _lastWaterfallPushTicks < minInterval) return;
        }

        _lastWaterfallPushTicks = now;
        var rowBytes = WaterfallWidth * 4;
        var activeSamples = WaterfallWidth * _waterfallHistoryRows;
        if (activeSamples > WaterfallWidth)
        {
            Array.Copy(_waterfallDb, 0, _waterfallDb, WaterfallWidth, activeSamples - WaterfallWidth);
            Array.Copy(_waterfallHistory, 0, _waterfallHistory, rowBytes, activeSamples * 4 - rowBytes);
        }

        var viewLeft = _viewCenterFrequency - _viewSpanHz / 2.0;
        var visibleStart = Math.Clamp((viewLeft - _centerFrequency) / _sampleRate * _fftSize + _fftSize / 2.0, 0.0, _fftSize - 1.0);
        var visibleEnd = Math.Clamp((viewLeft + _viewSpanHz - _centerFrequency) / _sampleRate * _fftSize + _fftSize / 2.0, 0.0, _fftSize - 1.0);
        var binsVisible = Math.Max(1.0, visibleEnd - visibleStart);

        for (var col = 0; col < WaterfallWidth; col++)
        {
            var binStart = (int)Math.Floor(visibleStart + col / (double)WaterfallWidth * binsVisible);
            var binEnd = (int)Math.Ceiling(visibleStart + (col + 1) / (double)WaterfallWidth * binsVisible);
            if (binEnd <= binStart) binEnd = binStart + 1;
            binStart = Math.Clamp(binStart, 0, _fftSize - 1);
            binEnd = Math.Clamp(binEnd, binStart + 1, _fftSize);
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
        if (ThemeManager.Current == AppTheme.Light)
        {
            value = Math.Clamp(value * 0.55, 0.15, 0.55);
            saturation = Math.Clamp(0.85 * contrast, 0.20, 1.0);
        }
        var trace = ColorMath.HsvToRgb(hue, saturation, value);
        var peak = ColorMath.HsvToRgb(hue + 20.0, Math.Clamp(saturation * 0.65, 0.05, 1.0), Math.Clamp(value, 0.2, 1.0));
        var minHold = ColorMath.HsvToRgb(hue + 180.0, Math.Clamp(saturation * 0.55, 0.1, 1.0), Math.Clamp(value, 0.3, 1.0));
        var fillTopAlpha = (byte)Math.Clamp(78.0 * contrast * (0.55 + 0.45 * value), 8.0, 200.0);
        var fillBottomAlpha = (byte)Math.Clamp(4.0 * contrast, 1.0, 24.0);

        _spectrumFillBrush = Freeze(new LinearGradientBrush(
            Color.FromArgb(fillTopAlpha, trace.R, trace.G, trace.B),
            Color.FromArgb(fillBottomAlpha, trace.R, trace.G, trace.B),
            new Point(0, 0), new Point(0, 1)));
        _tracePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(trace.R, trace.G, trace.B)), _traceThickness) { LineJoin = PenLineJoin.Round });
        _peakPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(150, peak.R, peak.G, peak.B)), 1.0) { LineJoin = PenLineJoin.Round });
        _minHoldPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(190, minHold.R, minHold.G, minHold.B)), _traceThickness) { LineJoin = PenLineJoin.Round });
        InvalidateVisual();
    }

    private void WriteFullWaterfall()
    {
        try
        {
            _waterfallBitmap.WritePixels(
                new Int32Rect(0, 0, WaterfallWidth, _waterfallHistoryRows),
                _waterfallHistory,
                WaterfallWidth * 4,
                0);
        }
        catch (COMException)
        {
            // A render pass can briefly hold the bitmap; skip this frame and retry on the next tick.
        }
    }

    private void UpdateWaterfallBrushViewbox()
    {
        _waterfallBrush.Viewbox = new Rect(0, 0, 1, _waterfallHistoryRows / (double)MaxWaterfallRows);
    }

    private double MapDbToY(double db)
    {
        var normalized = (db - _spectrumFloorDb) / (MaxDb - _spectrumFloorDb);
        return _spectrumRect.Bottom - Math.Clamp(normalized, 0.0, 1.0) * _spectrumRect.Height;
    }

    private void RebuildDbLabels()
    {
        var divisions = SpectrumDisplayPolicy.HorizontalDivisions(_gridDensity);
        var count = divisions + 1;
        var labels = new FormattedText[count];
        var values = new double[count];
        for (var i = 0; i < count; i++)
        {
            var db = _spectrumFloorDb + (MaxDb - _spectrumFloorDb) * i / divisions;
            values[i] = db;
            var text = SpectrumDisplayPolicy.FormatDbAxisLabel(db, _sPointsScale, i == count - 1, _labelFormat);
            labels[i] = MakeText(text, 10, _mutedBrush, UiTypeface);
        }

        _gridDbValues = values;
        _dbLabels = labels;
    }

    private void RebuildFrequencyLabels()
    {
        var divisions = SpectrumDisplayPolicy.VerticalDivisions(_gridDensity);
        var step = SpectrumDisplayPolicy.FrequencyLabelStep(_gridDensity);
        var labels = new List<FormattedText>();
        var indices = new List<int>();
        for (var i = 0; i <= divisions; i += step)
        {
            var offset = (i / (double)divisions - 0.5) * _viewSpanHz;
            var frequencyHz = _viewCenterFrequency + offset;
            var text = SpectrumDisplayPolicy.FormatFrequencyLabel(
                frequencyHz,
                _viewSpanHz,
                _frequencyUnit,
                _labelFormat);
            labels.Add(MakeText(text, 10.5, _axisBrush, UiTypeface));
            indices.Add(i);
        }

        _frequencyLabels = labels.ToArray();
        _frequencyLabelIndices = indices.ToArray();
    }

    private void RebuildVfoLabel()
    {
        _vfoLabel = MakeText($"{_vfoFrequency / 1e6:F3} MHz", 11.5, _amberTextBrush, MonoTypeface);
    }

    public void RefreshFontScale()
    {
        _stoppedTitle = null;
        _stoppedSubtitle = null;
        _hoverLabel = null;
        _noiseFloorLabel = null;
        _noiseFloorLabelText = string.Empty;
        _centerOffsetLabel = null;
        _centerOffsetLabelText = string.Empty;
        RebuildDbLabels();
        RebuildFrequencyLabels();
        RebuildVfoLabel();
        InvalidateVisual();
    }

    private FormattedText MakeText(string text, double size, Brush brush, Typeface typeface)
    {
        return new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            typeface,
            size * UiFontScale.Scale,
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
        var bin = (int)Math.Round((frequency - _centerFrequency) / _sampleRate * _fftSize + _fftSize / 2.0);
        bin = Math.Clamp(bin, 0, _fftSize - 1);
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
        _hoverLabel = MakeText(text, 11, _tooltipTextBrush, UiTypeface);
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        var position = e.GetPosition(this);
        if (!_plotRect.Contains(position)) return;
        var frequency = FrequencyFromX(position.X);
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) _markerBFrequency = frequency;
        else _markerAFrequency = frequency;
        MarkersChanged?.Invoke();
        InvalidateVisual();
        e.Handled = true;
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
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (MouseWheelMode == WheelBehavior.Zoom)
        {
            if (ctrl)
            {
                StepRequested?.Invoke(e.Delta > 0 ? 1 : -1);
            }
            else
            {
                var anchor = FrequencyFromX(e.GetPosition(this).X);
                SetZoom(e.Delta > 0 ? _zoom * 2.0 : _zoom / 2.0, anchor, centerAnchor: false);
            }

            e.Handled = true;
            return;
        }

        if (ctrl)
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

    private sealed class SdrDisplayAutomationPeer : FrameworkElementAutomationPeer
    {
        public SdrDisplayAutomationPeer(SdrDisplay owner) : base(owner)
        {
        }

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;

        protected override bool IsContentElementCore() => true;

        protected override bool IsControlElementCore() => true;

        protected override string GetNameCore() =>
            AutomationProperties.GetName(Owner) is { Length: > 0 } name ? name : "Spectrum and waterfall display";

        protected override string GetHelpTextCore() =>
            AutomationProperties.GetHelpText(Owner) is { Length: > 0 } help
                ? help
                : "Live RF spectrum and waterfall. Click or drag to tune, scroll to step or zoom, double-click to recenter.";
    }
}
