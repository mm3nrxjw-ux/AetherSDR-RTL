using System.Text.Encodings.Web;
using System.Text.Json;

namespace AetherSdr.Core.Settings;

public sealed class PanelLayoutPreset
{
    public string Name { get; set; } = string.Empty;
    public bool ShowFrequencyPanel { get; set; } = true;
    public bool ShowDemodulationPanel { get; set; } = true;
    public bool ShowNoiseReductionPanel { get; set; } = true;
    public bool ShowCompressorPanel { get; set; } = true;
    public bool ShowAudioPanel { get; set; } = true;
    public bool ShowHardwarePanel { get; set; } = true;
    public bool ShowBandPresetsPanel { get; set; } = true;
    public bool ShowBandScannerPanel { get; set; } = true;
    public bool ShowDisplayControlsPanel { get; set; } = true;
    public double LeftPanelWidth { get; set; } = PanelLayoutPresetStore.DefaultLeftPanelWidth;
    public double RightPanelWidth { get; set; } = PanelLayoutPresetStore.DefaultRightPanelWidth;
    public string DetachedPanels { get; set; } = string.Empty;
    public string DetachedPanelLayouts { get; set; } = string.Empty;
}

public static class PanelLayoutPresetStore
{
    public const double DefaultLeftPanelWidth = 320;
    public const double DefaultRightPanelWidth = 312;
    public const double MinPanelWidth = 220;
    public const double MaxPanelWidth = 520;
    public const int MaxNameLength = 40;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(IEnumerable<PanelLayoutPreset> presets)
    {
        var normalized = new List<PanelLayoutPreset>();
        foreach (var preset in presets)
        {
            var name = NormalizeName(preset.Name);
            if (name.Length == 0) continue;
            var existingIndex = normalized.FindIndex(candidate =>
                string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
            var copy = CloneNormalized(preset, name);
            if (existingIndex >= 0) normalized[existingIndex] = copy;
            else normalized.Add(copy);
        }

        return normalized.Count == 0 ? string.Empty : JsonSerializer.Serialize(normalized, SerializerOptions);
    }

    public static List<PanelLayoutPreset> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new List<PanelLayoutPreset>();
        try
        {
            var parsed = JsonSerializer.Deserialize<List<PanelLayoutPreset>>(text, SerializerOptions);
            if (parsed == null) return new List<PanelLayoutPreset>();
            var normalized = new List<PanelLayoutPreset>();
            foreach (var preset in parsed)
            {
                var name = NormalizeName(preset.Name);
                if (name.Length == 0) continue;
                var existingIndex = normalized.FindIndex(candidate =>
                    string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
                var copy = CloneNormalized(preset, name);
                if (existingIndex >= 0) normalized[existingIndex] = copy;
                else normalized.Add(copy);
            }

            return normalized;
        }
        catch
        {
            return new List<PanelLayoutPreset>();
        }
    }

    public static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var collapsed = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return collapsed.Length <= MaxNameLength ? collapsed : collapsed[..MaxNameLength].Trim();
    }

    public static double NormalizeWidth(double width, double fallback) =>
        double.IsFinite(width) ? Math.Clamp(width, MinPanelWidth, MaxPanelWidth) : fallback;

    private static PanelLayoutPreset CloneNormalized(PanelLayoutPreset preset, string name) => new()
    {
        Name = name,
        ShowFrequencyPanel = preset.ShowFrequencyPanel,
        ShowDemodulationPanel = preset.ShowDemodulationPanel,
        ShowNoiseReductionPanel = preset.ShowNoiseReductionPanel,
        ShowCompressorPanel = preset.ShowCompressorPanel,
        ShowAudioPanel = preset.ShowAudioPanel,
        ShowHardwarePanel = preset.ShowHardwarePanel,
        ShowBandPresetsPanel = preset.ShowBandPresetsPanel,
        ShowBandScannerPanel = preset.ShowBandScannerPanel,
        ShowDisplayControlsPanel = preset.ShowDisplayControlsPanel,
        LeftPanelWidth = NormalizeWidth(preset.LeftPanelWidth, DefaultLeftPanelWidth),
        RightPanelWidth = NormalizeWidth(preset.RightPanelWidth, DefaultRightPanelWidth),
        DetachedPanels = preset.DetachedPanels ?? string.Empty,
        DetachedPanelLayouts = preset.DetachedPanelLayouts ?? string.Empty,
    };
}
