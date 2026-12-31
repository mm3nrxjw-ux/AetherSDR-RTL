using System.Globalization;
using System.Text.Json;

namespace AetherSdr.Core.Settings;

public sealed record PanadapterZoomPreset(string Name, double CenterFrequencyHz, double SpanHz, double Zoom)
{
    public string DetailText =>
        string.Create(CultureInfo.InvariantCulture,
            $"{Name} · {CenterFrequencyHz / 1e6:0.000} MHz · {SpanHz / 1000.0:0.#} kHz");
}

public static class PanadapterZoomPresetStore
{
    public const int MaxPresets = 20;
    public const double MinZoom = 1.0;
    public const double MaxZoom = 32.0;
    public const double MinSpanHz = 1000.0;
    public const double MaxSpanHz = 20_000_000.0;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    public static List<PanadapterZoomPreset> Parse(string? text)
    {
        var result = new List<PanadapterZoomPreset>();
        if (string.IsNullOrWhiteSpace(text)) return result;
        try
        {
            var items = JsonSerializer.Deserialize<List<PanadapterZoomPreset>>(text, JsonOptions);
            if (items == null) return result;
            foreach (var item in items)
            {
                var normalized = Normalize(item);
                if (normalized == null) continue;
                result.RemoveAll(existing => string.Equals(existing.Name, normalized.Name, StringComparison.OrdinalIgnoreCase));
                result.Add(normalized);
                if (result.Count >= MaxPresets) break;
            }
        }
        catch (JsonException)
        {
            return new List<PanadapterZoomPreset>();
        }
        catch (NotSupportedException)
        {
            return new List<PanadapterZoomPreset>();
        }

        return result;
    }

    public static string Serialize(IEnumerable<PanadapterZoomPreset>? presets)
    {
        if (presets == null) return string.Empty;
        var list = new List<PanadapterZoomPreset>();
        foreach (var preset in presets)
        {
            var normalized = Normalize(preset);
            if (normalized == null) continue;
            list.RemoveAll(existing => string.Equals(existing.Name, normalized.Name, StringComparison.OrdinalIgnoreCase));
            list.Add(normalized);
            if (list.Count >= MaxPresets) break;
        }

        return list.Count == 0 ? string.Empty : JsonSerializer.Serialize(list, JsonOptions);
    }

    public static PanadapterZoomPreset? Normalize(PanadapterZoomPreset? preset)
    {
        if (preset == null) return null;
        var name = (preset.Name ?? string.Empty).Trim();
        if (name.Length == 0) return null;
        if (name.Length > 40) name = name[..40];
        if (!double.IsFinite(preset.CenterFrequencyHz) || preset.CenterFrequencyHz < 0.0) return null;
        if (!double.IsFinite(preset.SpanHz) || preset.SpanHz <= 0.0) return null;
        var span = Math.Clamp(preset.SpanHz, MinSpanHz, MaxSpanHz);
        var zoom = double.IsFinite(preset.Zoom) ? Math.Clamp(preset.Zoom, MinZoom, MaxZoom) : MinZoom;
        return new PanadapterZoomPreset(name, preset.CenterFrequencyHz, span, zoom);
    }

    public static string NextName(IEnumerable<PanadapterZoomPreset>? presets)
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (presets != null)
        {
            foreach (var preset in presets)
            {
                if (preset != null) existing.Add(preset.Name);
            }
        }

        for (var i = 1; i <= MaxPresets + 1; i++)
        {
            var candidate = string.Create(CultureInfo.InvariantCulture, $"Preset {i}");
            if (!existing.Contains(candidate)) return candidate;
        }

        return "Preset";
    }
}
