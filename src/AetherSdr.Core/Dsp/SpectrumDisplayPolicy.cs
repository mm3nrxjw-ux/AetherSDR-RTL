using System.Globalization;
using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Dsp;

public enum WaterfallPalettePreset
{
    Magma,
    Inferno,
    Plasma,
    Viridis,
    Ocean,
    Fire,
    Grayscale,
    Classic,
}

public enum SpectrumTraceMode
{
    Live,
    MaxHold,
    Average,
    MinMaxHold,
}

public enum SpectrumGridDensity
{
    Sparse,
    Standard,
    Dense,
}

public enum SpectrumFrequencyUnit
{
    Auto,
    MHz,
    kHz,
    Hz,
}

public enum SpectrumLabelFormat
{
    Standard,
    Compact,
    Detailed,
}

public static class SpectrumDisplayPolicy
{
    public const double MinRowsPerSecond = 5.0;
    public const double MaxRowsPerSecond = 60.0;
    public const double DefaultRowsPerSecond = 30.0;
    public const int MinHistoryRows = 60;
    public const int MaxHistoryRows = 600;
    public const int DefaultHistoryRows = 360;
    public const double MinGamma = 0.5;
    public const double MaxGamma = 2.0;
    public const double DefaultGamma = 1.0;
    public const double MinPeakDecayDbPerSecond = 0.0;
    public const double MaxPeakDecayDbPerSecond = 20.0;
    public const double DefaultPeakDecayDbPerSecond = 2.4;
    public const double DefaultAverageAlpha = 0.2;
    public const double MinSmoothing = 0.0;
    public const double MaxSmoothing = 100.0;
    public const double DefaultSmoothing = 0.0;
    public const double MinTraceThickness = 0.5;
    public const double MaxTraceThickness = 5.0;
    public const double DefaultTraceThickness = 1.6;
    public const float TraceFloorDb = -140.0f;

    public static double NormalizeRowsPerSecond(double rowsPerSecond) =>
        double.IsFinite(rowsPerSecond)
            ? Math.Clamp(rowsPerSecond, MinRowsPerSecond, MaxRowsPerSecond)
            : DefaultRowsPerSecond;

    public static int NormalizeHistoryRows(int rows) =>
        Math.Clamp(rows, MinHistoryRows, MaxHistoryRows);

    public static double NormalizeGamma(double gamma) =>
        double.IsFinite(gamma) ? Math.Clamp(gamma, MinGamma, MaxGamma) : DefaultGamma;

    public static string FormatElapsedTime(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0.0) return "0 s";
        if (seconds < 60.0) return string.Create(CultureInfo.InvariantCulture, $"{seconds:0} s");
        var whole = (int)Math.Round(seconds);
        if (whole < 3600) return string.Create(CultureInfo.InvariantCulture, $"{whole / 60}:{whole % 60:00}");
        return string.Create(CultureInfo.InvariantCulture, $"{whole / 3600}:{whole % 3600 / 60:00}:{whole % 60:00}");
    }

    public static string FormatWaterfallAge(double seconds) =>
        seconds <= 0.0 || !double.IsFinite(seconds) ? "0 s" : "-" + FormatElapsedTime(seconds);

    public static double WaterfallAgeSeconds(double fraction, int historyRows, double rowsPerSecond)
    {
        var rows = NormalizeHistoryRows(historyRows);
        var speed = NormalizeRowsPerSecond(rowsPerSecond);
        return Math.Clamp(fraction, 0.0, 1.0) * rows / speed;
    }

    public static double NormalizePeakDecay(double decayDbPerSecond) =>
        double.IsFinite(decayDbPerSecond)
            ? Math.Clamp(decayDbPerSecond, MinPeakDecayDbPerSecond, MaxPeakDecayDbPerSecond)
            : DefaultPeakDecayDbPerSecond;

    public static WaterfallPalettePreset NormalizePalette(WaterfallPalettePreset preset) =>
        Enum.IsDefined(typeof(WaterfallPalettePreset), preset) ? preset : WaterfallPalettePreset.Magma;

    public static SpectrumTraceMode NormalizeTraceMode(SpectrumTraceMode mode) =>
        Enum.IsDefined(typeof(SpectrumTraceMode), mode) ? mode : SpectrumTraceMode.Live;

    public static double NormalizeSmoothing(double smoothing) =>
        double.IsFinite(smoothing)
            ? Math.Clamp(smoothing, MinSmoothing, MaxSmoothing)
            : DefaultSmoothing;

    public static double NormalizeTraceThickness(double thickness) =>
        double.IsFinite(thickness)
            ? Math.Clamp(thickness, MinTraceThickness, MaxTraceThickness)
            : DefaultTraceThickness;

    public static SpectrumGridDensity NormalizeGridDensity(SpectrumGridDensity density) =>
        Enum.IsDefined(typeof(SpectrumGridDensity), density) ? density : SpectrumGridDensity.Standard;

    public static SpectrumFrequencyUnit NormalizeFrequencyUnit(SpectrumFrequencyUnit unit) =>
        Enum.IsDefined(typeof(SpectrumFrequencyUnit), unit) ? unit : SpectrumFrequencyUnit.Auto;

    public static SpectrumLabelFormat NormalizeLabelFormat(SpectrumLabelFormat format) =>
        Enum.IsDefined(typeof(SpectrumLabelFormat), format) ? format : SpectrumLabelFormat.Standard;

    public static int HorizontalDivisions(SpectrumGridDensity density) => NormalizeGridDensity(density) switch
    {
        SpectrumGridDensity.Sparse => 4,
        SpectrumGridDensity.Dense => 10,
        _ => 5,
    };

    public static int VerticalDivisions(SpectrumGridDensity density) => NormalizeGridDensity(density) switch
    {
        SpectrumGridDensity.Sparse => 4,
        SpectrumGridDensity.Dense => 12,
        _ => 6,
    };

    public static int FrequencyLabelStep(SpectrumGridDensity density) =>
        NormalizeGridDensity(density) == SpectrumGridDensity.Dense ? 2 : 1;

    public static double SmoothingAlpha(double smoothing)
    {
        var normalized = NormalizeSmoothing(smoothing);
        return normalized <= 0.0 ? 1.0 : 1.0 / (1.0 + normalized * 0.25);
    }

    public static string PaletteLabel(WaterfallPalettePreset preset) => NormalizePalette(preset) switch
    {
        WaterfallPalettePreset.Inferno => "Inferno",
        WaterfallPalettePreset.Plasma => "Plasma",
        WaterfallPalettePreset.Viridis => "Viridis",
        WaterfallPalettePreset.Ocean => "Ocean",
        WaterfallPalettePreset.Fire => "Fire",
        WaterfallPalettePreset.Grayscale => "Grayscale",
        WaterfallPalettePreset.Classic => "Classic",
        _ => "Magma",
    };

    public static string TraceModeLabel(SpectrumTraceMode mode) => NormalizeTraceMode(mode) switch
    {
        SpectrumTraceMode.MaxHold => "Max hold",
        SpectrumTraceMode.Average => "Average",
        SpectrumTraceMode.MinMaxHold => "Min/max hold",
        _ => "Live",
    };

    public static string GridDensityLabel(SpectrumGridDensity density) => NormalizeGridDensity(density) switch
    {
        SpectrumGridDensity.Sparse => "Sparse",
        SpectrumGridDensity.Dense => "Dense",
        _ => "Standard",
    };

    public static string FrequencyUnitLabel(SpectrumFrequencyUnit unit) => NormalizeFrequencyUnit(unit) switch
    {
        SpectrumFrequencyUnit.MHz => "MHz",
        SpectrumFrequencyUnit.kHz => "kHz",
        SpectrumFrequencyUnit.Hz => "Hz",
        _ => "Auto",
    };

    public static string LabelFormatLabel(SpectrumLabelFormat format) => NormalizeLabelFormat(format) switch
    {
        SpectrumLabelFormat.Compact => "Compact",
        SpectrumLabelFormat.Detailed => "Detailed",
        _ => "Standard",
    };

    public static SpectrumFrequencyUnit ResolveFrequencyUnit(double viewSpanHz, SpectrumFrequencyUnit unit)
    {
        unit = NormalizeFrequencyUnit(unit);
        if (unit != SpectrumFrequencyUnit.Auto) return unit;
        if (viewSpanHz >= 1_000_000.0) return SpectrumFrequencyUnit.MHz;
        if (viewSpanHz >= 1000.0) return SpectrumFrequencyUnit.kHz;
        return SpectrumFrequencyUnit.Hz;
    }

    public static string FormatFrequencyLabel(
        double frequencyHz,
        double viewSpanHz,
        SpectrumFrequencyUnit unit,
        SpectrumLabelFormat format)
    {
        unit = ResolveFrequencyUnit(viewSpanHz, unit);
        format = NormalizeLabelFormat(format);
        var scale = unit switch
        {
            SpectrumFrequencyUnit.MHz => 1_000_000.0,
            SpectrumFrequencyUnit.kHz => 1000.0,
            _ => 1.0,
        };
        var decimals = unit switch
        {
            SpectrumFrequencyUnit.MHz => viewSpanHz < 200_000.0 ? 4 : 3,
            SpectrumFrequencyUnit.kHz => viewSpanHz < 2000.0 ? 1 : 0,
            _ => 0,
        };
        if (format == SpectrumLabelFormat.Compact)
        {
            decimals = Math.Max(0, decimals - (unit == SpectrumFrequencyUnit.Hz ? 0 : 1));
        }
        else if (format == SpectrumLabelFormat.Detailed)
        {
            decimals += 1;
        }

        var text = (frequencyHz / scale).ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        if (format == SpectrumLabelFormat.Compact)
        {
            if (text.Contains('.')) text = text.TrimEnd('0').TrimEnd('.');
            return text;
        }

        return text + " " + FrequencyUnitLabel(unit);
    }

    public static string FormatDbAxisLabel(double db, bool sPoints, bool top, SpectrumLabelFormat format)
    {
        if (sPoints) return SignalScale.FormatSPoints(db);
        format = NormalizeLabelFormat(format);
        var number = db.ToString("0", CultureInfo.InvariantCulture);
        if (format == SpectrumLabelFormat.Compact) return number;
        if (format == SpectrumLabelFormat.Detailed || top) return number + " dBFS";
        return number;
    }

    public static string FormatRowsPerSecond(double rowsPerSecond) =>
        string.Create(CultureInfo.InvariantCulture, $"{NormalizeRowsPerSecond(rowsPerSecond):0} rows/s");

    public static string FormatHistoryRows(int rows) =>
        string.Create(CultureInfo.InvariantCulture, $"{NormalizeHistoryRows(rows)} rows");

    public static string FormatGamma(double gamma) =>
        string.Create(CultureInfo.InvariantCulture, $"{NormalizeGamma(gamma):0.00}");

    public static string FormatPeakDecay(double decayDbPerSecond) =>
        string.Create(CultureInfo.InvariantCulture, $"{NormalizePeakDecay(decayDbPerSecond):0.0} dB/s");

    public static string FormatSmoothing(double smoothing) =>
        string.Create(CultureInfo.InvariantCulture, $"{NormalizeSmoothing(smoothing):0}%");

    public static string FormatTraceThickness(double thickness) =>
        string.Create(CultureInfo.InvariantCulture, $"{NormalizeTraceThickness(thickness):0.0} px");

    public static string FormatNoiseFloorLineLabel(double noiseFloorDb) =>
        double.IsFinite(noiseFloorDb)
            ? string.Create(CultureInfo.InvariantCulture, $"NF {noiseFloorDb:0.0} dBFS")
            : "NF --";

    public static string FormatFrequencyOffset(double offsetHz)
    {
        if (!double.IsFinite(offsetHz)) return "0 Hz";
        var magnitude = Math.Abs(offsetHz);
        if (magnitude < 0.5) return "0 Hz";
        var sign = offsetHz > 0 ? "+" : "-";
        if (magnitude >= 1_000_000.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{sign}{magnitude / 1_000_000.0:0.000} MHz");
        }

        if (magnitude >= 1000.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{sign}{magnitude / 1000.0:0.000} kHz");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{sign}{magnitude:0} Hz");
    }

    public static string FormatCenterOffsetLabel(double offsetHz) =>
        $"LO Δ {FormatFrequencyOffset(offsetHz)}";

    public static string FormatGridSummary(
        SpectrumGridDensity density,
        SpectrumFrequencyUnit unit,
        SpectrumLabelFormat format) =>
        $"{GridDensityLabel(density)} ({VerticalDivisions(density)}x{HorizontalDivisions(density)} divisions) · {FrequencyUnitLabel(unit)} units · {LabelFormatLabel(format)} labels";

    public static string FormatWaterfallSummary(
        WaterfallPalettePreset preset,
        double gamma,
        double rowsPerSecond,
        int historyRows) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{PaletteLabel(preset)} palette · gamma {NormalizeGamma(gamma):0.00} · {NormalizeRowsPerSecond(rowsPerSecond):0} rows/s · {NormalizeHistoryRows(historyRows)} rows");

    public static string FormatTraceSummary(SpectrumTraceMode mode, double peakDecayDbPerSecond) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{TraceModeLabel(mode)} · peak decay {NormalizePeakDecay(peakDecayDbPerSecond):0.0} dB/s");
}

/// <summary>
/// Per-bin spectrum trace buffers for peak hold, max hold, and exponential averaging.
/// </summary>
public sealed class SpectrumTraceProcessor
{
    private readonly float[] _live = new float[FftPolicy.MaxSize];
    private readonly float[] _smoothed = new float[FftPolicy.MaxSize];
    private readonly float[] _peak = new float[FftPolicy.MaxSize];
    private readonly float[] _maxHold = new float[FftPolicy.MaxSize];
    private readonly float[] _minHold = new float[FftPolicy.MaxSize];
    private readonly float[] _average = new float[FftPolicy.MaxSize];
    private int _count;
    private bool _initialized;

    public int Count => _count;

    public ReadOnlySpan<float> Peak => _peak.AsSpan(0, _count);

    public ReadOnlySpan<float> MaxHold => _maxHold.AsSpan(0, _count);

    public ReadOnlySpan<float> MinHold => _minHold.AsSpan(0, _count);

    public ReadOnlySpan<float> Average => _average.AsSpan(0, _count);

    public ReadOnlySpan<float> ForMode(SpectrumTraceMode mode) =>
        SpectrumDisplayPolicy.NormalizeTraceMode(mode) switch
        {
            SpectrumTraceMode.MaxHold => _maxHold.AsSpan(0, _count),
            SpectrumTraceMode.Average => _average.AsSpan(0, _count),
            SpectrumTraceMode.MinMaxHold => _live.AsSpan(0, _count),
            _ => _live.AsSpan(0, _count),
        };

    public void Reset()
    {
        _count = 0;
        _initialized = false;
    }

    public void Update(
        ReadOnlySpan<float> spectrum,
        int count,
        double elapsedSeconds,
        double peakDecayDbPerSecond,
        double averageAlpha = SpectrumDisplayPolicy.DefaultAverageAlpha,
        double smoothing = SpectrumDisplayPolicy.DefaultSmoothing)
    {
        count = Math.Clamp(count, 0, Math.Min(spectrum.Length, _peak.Length));
        if (count <= 0)
        {
            Reset();
            return;
        }

        if (!_initialized || count != _count)
        {
            _count = count;
            for (var i = 0; i < count; i++)
            {
                var value = float.IsFinite(spectrum[i]) ? spectrum[i] : SpectrumDisplayPolicy.TraceFloorDb;
                _live[i] = value;
                _smoothed[i] = value;
                _peak[i] = value;
                _maxHold[i] = value;
                _minHold[i] = value;
                _average[i] = value;
            }

            _initialized = true;
            return;
        }

        var dt = double.IsFinite(elapsedSeconds) ? Math.Clamp(elapsedSeconds, 0.0, 0.5) : 0.0;
        var decay = (float)(SpectrumDisplayPolicy.NormalizePeakDecay(peakDecayDbPerSecond) * dt);
        var alpha = double.IsFinite(averageAlpha)
            ? (float)Math.Clamp(averageAlpha, 0.0, 1.0)
            : (float)SpectrumDisplayPolicy.DefaultAverageAlpha;
        var smoothingValue = SpectrumDisplayPolicy.NormalizeSmoothing(smoothing);
        var smoothingAlpha = (float)SpectrumDisplayPolicy.SmoothingAlpha(smoothingValue);
        for (var i = 0; i < count; i++)
        {
            var value = float.IsFinite(spectrum[i]) ? spectrum[i] : SpectrumDisplayPolicy.TraceFloorDb;
            if (smoothingValue > 0.0)
            {
                _smoothed[i] += (value - _smoothed[i]) * smoothingAlpha;
                _live[i] = _smoothed[i];
            }
            else
            {
                _smoothed[i] = value;
                _live[i] = value;
            }

            var decayed = _peak[i] - decay;
            _peak[i] = Math.Max(value, Math.Max(SpectrumDisplayPolicy.TraceFloorDb, decayed));
            if (value > _maxHold[i]) _maxHold[i] = value;
            if (value < _minHold[i]) _minHold[i] = value;
            _average[i] += (value - _average[i]) * alpha;
        }
    }
}
