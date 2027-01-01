using System.Globalization;
using System.Text;

namespace AetherSdr.Core.Dsp;

public sealed record WaterfallColorStop(double Position, byte R, byte G, byte B);

public static class WaterfallColorMap
{
    public const int MinStops = 2;
    public const int MaxStops = 6;

    public static readonly WaterfallColorStop[] DefaultStops =
    {
        new(0.00, 4, 6, 18),
        new(0.20, 14, 10, 48),
        new(0.40, 44, 14, 92),
        new(0.60, 110, 20, 116),
        new(0.80, 218, 62, 74),
        new(1.00, 255, 246, 196),
    };

    public static List<WaterfallColorStop> Normalize(IEnumerable<WaterfallColorStop>? stops)
    {
        var list = (stops ?? Array.Empty<WaterfallColorStop>())
            .Where(stop => stop != null && double.IsFinite(stop.Position))
            .Select(stop => new WaterfallColorStop(
                Math.Clamp(stop.Position, 0.0, 1.0),
                stop.R,
                stop.G,
                stop.B))
            .OrderBy(stop => stop.Position)
            .ToList();
        if (list.Count < MinStops) list = DefaultStops.Take(MaxStops).ToList();
        if (list.Count > MaxStops) list = list.Take(MaxStops).ToList();
        var first = list[0];
        if (Math.Abs(first.Position) > 0.0001) list[0] = first with { Position = 0.0 };
        var last = list[^1];
        if (Math.Abs(last.Position - 1.0) > 0.0001) list[^1] = last with { Position = 1.0 };
        for (var i = 1; i < list.Count; i++)
        {
            if (list[i].Position <= list[i - 1].Position)
            {
                var span = 1.0 - list[i - 1].Position;
                var remaining = list.Count - i;
                list[i] = list[i] with { Position = Math.Min(1.0, list[i - 1].Position + span / Math.Max(1, remaining)) };
            }
        }

        return list;
    }

    public static string Serialize(IEnumerable<WaterfallColorStop>? stops)
    {
        var normalized = Normalize(stops);
        var sb = new StringBuilder();
        for (var i = 0; i < normalized.Count; i++)
        {
            if (i > 0) sb.Append(';');
            var stop = normalized[i];
            sb.Append(stop.Position.ToString("0.####", CultureInfo.InvariantCulture));
            sb.Append(':');
            sb.Append('#');
            sb.Append(stop.R.ToString("X2", CultureInfo.InvariantCulture));
            sb.Append(stop.G.ToString("X2", CultureInfo.InvariantCulture));
            sb.Append(stop.B.ToString("X2", CultureInfo.InvariantCulture));
        }

        return sb.ToString();
    }

    public static bool TryParse(string? text, out List<WaterfallColorStop> stops)
    {
        stops = new List<WaterfallColorStop>();
        if (string.IsNullOrWhiteSpace(text)) return false;
        var parts = text.Split(new[] { ';', '|', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var part in parts)
        {
            var separator = part.IndexOf(':');
            if (separator <= 0) return false;
            var positionText = part[..separator].Trim();
            var colorText = part[(separator + 1)..].Trim();
            if (!double.TryParse(positionText, NumberStyles.Float, CultureInfo.InvariantCulture, out var position) ||
                !double.IsFinite(position))
            {
                return false;
            }

            if (colorText.StartsWith('#')) colorText = colorText[1..];
            if (colorText.Length != 6) return false;
            if (!byte.TryParse(colorText[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) ||
                !byte.TryParse(colorText.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) ||
                !byte.TryParse(colorText.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
            {
                return false;
            }

            stops.Add(new WaterfallColorStop(Math.Clamp(position, 0.0, 1.0), r, g, b));
        }

        if (stops.Count < MinStops) return false;
        stops = Normalize(stops);
        return true;
    }

    public static List<WaterfallColorStop> Parse(string? text) =>
        TryParse(text, out var stops) ? stops : DefaultStops.Take(MaxStops).ToList();

    public static bool IsValid(string? text) => TryParse(text, out _);

    public static byte[] BuildBgra(
        IReadOnlyList<WaterfallColorStop>? stops,
        double hueShiftDegrees = 0.0,
        double contrast = 1.0,
        double brightness = 0.0,
        double gamma = 1.0)
    {
        var normalized = Normalize(stops);
        contrast = Math.Clamp(contrast, 0.5, 2.0);
        brightness = Math.Clamp(brightness, -1.0, 1.0) * 0.5;
        gamma = double.IsFinite(gamma) ? Math.Clamp(gamma, 0.5, 2.0) : 1.0;
        var palette = new byte[256 * 4];
        for (var i = 0; i < 256; i++)
        {
            var t = i / 255.0;
            var adjusted = Math.Clamp((t - 0.5) * contrast + 0.5 + brightness, 0.0, 1.0);
            if (Math.Abs(gamma - 1.0) > 0.0001) adjusted = Math.Pow(adjusted, 1.0 / gamma);
            var segment = 0;
            while (segment < normalized.Count - 2 && adjusted > normalized[segment + 1].Position) segment++;
            var a = normalized[segment];
            var b = normalized[segment + 1];
            var span = b.Position - a.Position;
            var f = span > 0.000001 ? (adjusted - a.Position) / span : 0.0;
            f = Math.Clamp(f, 0.0, 1.0);
            var r = (byte)Math.Round(a.R + (b.R - a.R) * f);
            var g = (byte)Math.Round(a.G + (b.G - a.G) * f);
            var bl = (byte)Math.Round(a.B + (b.B - a.B) * f);
            if (Math.Abs(hueShiftDegrees) > 0.001)
            {
                (r, g, bl) = ShiftHue(r, g, bl, hueShiftDegrees);
            }

            palette[i * 4 + 0] = bl;
            palette[i * 4 + 1] = g;
            palette[i * 4 + 2] = r;
            palette[i * 4 + 3] = 255;
        }

        return palette;
    }

    private static (byte R, byte G, byte B) ShiftHue(byte r, byte g, byte b, double degrees)
    {
        var rn = r / 255.0;
        var gn = g / 255.0;
        var bn = b / 255.0;
        var max = Math.Max(rn, Math.Max(gn, bn));
        var min = Math.Min(rn, Math.Min(gn, bn));
        var delta = max - min;
        var hue = 0.0;
        if (delta > 0.000001)
        {
            if (Math.Abs(max - rn) < 0.000001) hue = 60.0 * (((gn - bn) / delta) % 6.0);
            else if (Math.Abs(max - gn) < 0.000001) hue = 60.0 * (((bn - rn) / delta) + 2.0);
            else hue = 60.0 * (((rn - gn) / delta) + 4.0);
        }

        if (hue < 0) hue += 360.0;
        hue = (hue + degrees) % 360.0;
        if (hue < 0) hue += 360.0;
        var saturation = max <= 0.000001 ? 0.0 : delta / max;
        var value = max;
        var c = value * saturation;
        var x = c * (1.0 - Math.Abs((hue / 60.0) % 2.0 - 1.0));
        var m = value - c;
        double r1, g1, b1;
        if (hue < 60) { r1 = c; g1 = x; b1 = 0; }
        else if (hue < 120) { r1 = x; g1 = c; b1 = 0; }
        else if (hue < 180) { r1 = 0; g1 = c; b1 = x; }
        else if (hue < 240) { r1 = 0; g1 = x; b1 = c; }
        else if (hue < 300) { r1 = x; g1 = 0; b1 = c; }
        else { r1 = c; g1 = 0; b1 = x; }
        return (
            (byte)Math.Round(Math.Clamp((r1 + m) * 255.0, 0, 255)),
            (byte)Math.Round(Math.Clamp((g1 + m) * 255.0, 0, 255)),
            (byte)Math.Round(Math.Clamp((b1 + m) * 255.0, 0, 255)));
    }
}
