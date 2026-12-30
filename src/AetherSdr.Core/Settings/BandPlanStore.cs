using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Settings;

public sealed record BandPreset(
    string Name,
    string RangeLabel,
    double StartHz,
    double EndHz,
    double DefaultHz,
    double StepHz,
    DemodMode Mode,
    double BandwidthHz);

public static class BandPlanStore
{
    public const int MaxNameLength = 40;
    public const double MinFrequencyHz = 500_000;
    public const double MaxFrequencyHz = 1_766_000_000;
    public const double MinStepHz = 100;
    public const double MaxStepHz = 5_000_000;
    public const double DefaultStepHz = 25_000;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };

    public static List<BandPreset> CreateDefaults() => new()
    {
        new BandPreset("FM Broadcast", "87.5 – 108 MHz", 87_500_000, 108_000_000, 99_500_000, 100_000, DemodMode.WFM, 200_000),
        new BandPreset("Airband", "118 – 137 MHz", 118_000_000, 137_000_000, 121_500_000, 25_000, DemodMode.AM, 10_000),
        new BandPreset("Weather", "162.4 – 162.55 MHz", 162_400_000, 162_550_000, 162_550_000, 25_000, DemodMode.NFM, 12_500),
        new BandPreset("Marine VHF", "156 – 162 MHz", 156_000_000, 162_000_000, 156_800_000, 25_000, DemodMode.NFM, 12_500),
        new BandPreset("2m Ham", "144 – 148 MHz", 144_000_000, 148_000_000, 145_500_000, 12_500, DemodMode.NFM, 12_500),
        new BandPreset("70cm Ham", "430 – 440 MHz", 430_000_000, 440_000_000, 433_920_000, 25_000, DemodMode.NFM, 12_500),
        new BandPreset("PMR446", "446.0 – 446.2 MHz", 446_000_000, 446_200_000, 446_006_250, 12_500, DemodMode.NFM, 12_500),
        new BandPreset("ISM 433", "433.05 – 434.79 MHz", 433_050_000, 434_790_000, 433_920_000, 25_000, DemodMode.AM, 10_000),
        new BandPreset("10m Ham", "28.000 – 29.700 MHz", 28_000_000, 29_700_000, 28_400_000, 5_000, DemodMode.USB, 2_400),
        new BandPreset("12m Ham", "24.890 – 24.990 MHz", 24_890_000, 24_990_000, 24_940_000, 5_000, DemodMode.USB, 2_400),
        new BandPreset("11m CB", "25.000 – 28.000 MHz", 25_000_000, 28_000_000, 27_185_000, 10_000, DemodMode.AM, 10_000),
    };

    public static string Serialize(IEnumerable<BandPreset> bands)
    {
        var normalized = Normalize(bands);
        if (normalized.Count == 0 || IsDefault(normalized)) return string.Empty;
        return JsonSerializer.Serialize(normalized, SerializerOptions);
    }

    public static List<BandPreset> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return CreateDefaults();
        try
        {
            var parsed = JsonSerializer.Deserialize<List<BandPreset>>(text, SerializerOptions);
            if (parsed == null) return CreateDefaults();
            var normalized = Normalize(parsed);
            return normalized.Count == 0 ? CreateDefaults() : normalized;
        }
        catch
        {
            return CreateDefaults();
        }
    }

    public static List<BandPreset> Normalize(IEnumerable<BandPreset> bands)
    {
        var normalized = new List<BandPreset>();
        foreach (var band in bands)
        {
            var name = NormalizeName(band.Name);
            if (name.Length == 0) continue;
            if (!double.IsFinite(band.StartHz) || !double.IsFinite(band.EndHz)) continue;
            if (band.StartHz <= 0 || band.EndHz <= 0) continue;
            var start = Math.Clamp(Math.Min(band.StartHz, band.EndHz), MinFrequencyHz, MaxFrequencyHz);
            var end = Math.Clamp(Math.Max(band.StartHz, band.EndHz), MinFrequencyHz, MaxFrequencyHz);
            if (end <= start) continue;
            var step = NormalizeStepHz(band.StepHz);
            var defaultHz = double.IsFinite(band.DefaultHz)
                ? Math.Clamp(band.DefaultHz, start, end)
                : (start + end) / 2.0;
            var bandwidth = NormalizeBandwidthHz(band.Mode, band.BandwidthHz);
            var rangeLabel = string.IsNullOrWhiteSpace(band.RangeLabel)
                ? FormatRangeLabel(start, end)
                : band.RangeLabel.Trim();
            var copy = new BandPreset(name, rangeLabel, start, end, defaultHz, step, band.Mode, bandwidth);
            var existingIndex = normalized.FindIndex(candidate =>
                string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existingIndex >= 0) normalized[existingIndex] = copy;
            else normalized.Add(copy);
        }

        return normalized;
    }

    public static bool IsDefault(IReadOnlyList<BandPreset> bands)
    {
        var defaults = CreateDefaults();
        if (bands.Count != defaults.Count) return false;
        for (var i = 0; i < defaults.Count; i++)
        {
            var left = bands[i];
            var right = defaults[i];
            if (!string.Equals(left.Name, right.Name, StringComparison.Ordinal) ||
                Math.Abs(left.StartHz - right.StartHz) > 0.5 ||
                Math.Abs(left.EndHz - right.EndHz) > 0.5 ||
                Math.Abs(left.DefaultHz - right.DefaultHz) > 0.5 ||
                Math.Abs(left.StepHz - right.StepHz) > 0.5 ||
                left.Mode != right.Mode ||
                Math.Abs(left.BandwidthHz - right.BandwidthHz) > 0.5)
            {
                return false;
            }
        }

        return true;
    }

    public static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var collapsed = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return collapsed.Length <= MaxNameLength ? collapsed : collapsed[..MaxNameLength].Trim();
    }

    public static double NormalizeStepHz(double stepHz) =>
        double.IsFinite(stepHz) && stepHz > 0
            ? Math.Clamp(stepHz, MinStepHz, MaxStepHz)
            : DefaultStepHz;

    public static double DefaultBandwidthHz(DemodMode mode) => mode switch
    {
        DemodMode.WFM => 200_000,
        DemodMode.NFM => 12_500,
        DemodMode.AM => 10_000,
        DemodMode.CW => CwPolicy.DefaultBandwidthHz,
        _ => 2_400,
    };

    public static double NormalizeBandwidthHz(DemodMode mode, double bandwidthHz)
    {
        var (minHz, maxHz, defaultHz) = mode switch
        {
            DemodMode.WFM => (100_000.0, 250_000.0, 200_000.0),
            DemodMode.NFM => (5_000.0, 25_000.0, 12_500.0),
            DemodMode.AM => (4_000.0, 20_000.0, 10_000.0),
            DemodMode.CW => (CwPolicy.MinBandwidthHz, CwPolicy.MaxBandwidthHz, CwPolicy.DefaultBandwidthHz),
            _ => (1_000.0, 6_000.0, 2_400.0),
        };
        return double.IsFinite(bandwidthHz) && bandwidthHz > 0
            ? Math.Clamp(bandwidthHz, minHz, maxHz)
            : defaultHz;
    }

    public static string FormatRangeLabel(double startHz, double endHz) =>
        $"{FrequencyParser.FormatMHz(startHz)} – {FrequencyParser.FormatMHz(endHz)} MHz";

    public static string FormatStepHz(double stepHz)
    {
        if (stepHz >= 1_000_000) return $"{stepHz / 1e6:0.###} MHz";
        if (stepHz >= 1_000) return $"{stepHz / 1e3:0.###} kHz";
        return $"{stepHz:0.###} Hz";
    }
}
