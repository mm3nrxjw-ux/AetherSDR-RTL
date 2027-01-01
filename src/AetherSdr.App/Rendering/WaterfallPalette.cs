using AetherSdr.Core.Dsp;

namespace AetherSdr.App.Rendering;

/// <summary>256-entry BGRA waterfall palettes with hue shift, contrast, brightness, and gamma.</summary>
public static class WaterfallPalette
{
    private static readonly (double T, byte R, byte G, byte B)[] MagmaStops =
    {
        (0.00, 4, 6, 18),
        (0.18, 10, 10, 40),
        (0.36, 28, 12, 78),
        (0.52, 68, 16, 108),
        (0.66, 130, 24, 118),
        (0.76, 198, 48, 86),
        (0.85, 240, 96, 40),
        (0.93, 255, 166, 32),
        (1.00, 255, 246, 196),
    };

    private static readonly (double T, byte R, byte G, byte B)[] InfernoStops =
    {
        (0.00, 0, 0, 4),
        (0.15, 22, 8, 40),
        (0.30, 72, 10, 82),
        (0.45, 140, 20, 72),
        (0.60, 210, 50, 40),
        (0.75, 250, 110, 20),
        (0.88, 255, 190, 40),
        (1.00, 255, 250, 200),
    };

    private static readonly (double T, byte R, byte G, byte B)[] PlasmaStops =
    {
        (0.00, 13, 8, 135),
        (0.18, 75, 3, 161),
        (0.36, 125, 3, 168),
        (0.54, 168, 34, 150),
        (0.70, 203, 70, 120),
        (0.84, 237, 121, 83),
        (0.94, 246, 180, 50),
        (1.00, 252, 246, 180),
    };

    private static readonly (double T, byte R, byte G, byte B)[] ViridisStops =
    {
        (0.00, 68, 1, 84),
        (0.20, 72, 40, 120),
        (0.40, 33, 105, 140),
        (0.60, 33, 145, 120),
        (0.80, 94, 201, 98),
        (1.00, 253, 231, 37),
    };

    private static readonly (double T, byte R, byte G, byte B)[] OceanStops =
    {
        (0.00, 2, 4, 20),
        (0.20, 4, 20, 60),
        (0.40, 4, 55, 110),
        (0.60, 8, 110, 160),
        (0.80, 60, 190, 210),
        (1.00, 220, 250, 255),
    };

    private static readonly (double T, byte R, byte G, byte B)[] FireStops =
    {
        (0.00, 0, 0, 0),
        (0.20, 40, 0, 0),
        (0.40, 120, 8, 0),
        (0.60, 210, 40, 0),
        (0.80, 255, 130, 10),
        (0.92, 255, 210, 60),
        (1.00, 255, 255, 230),
    };

    private static readonly (double T, byte R, byte G, byte B)[] GrayscaleStops =
    {
        (0.00, 0, 0, 0),
        (1.00, 255, 255, 255),
    };

    private static readonly (double T, byte R, byte G, byte B)[] ClassicStops =
    {
        (0.00, 0, 0, 0),
        (0.15, 0, 0, 160),
        (0.30, 0, 120, 255),
        (0.45, 0, 220, 120),
        (0.60, 220, 230, 0),
        (0.78, 255, 120, 0),
        (1.00, 255, 255, 255),
    };

    public static readonly byte[] Bgra = Build(0.0, 1.0, 0.0);

    public static byte[] Build(double hueShiftDegrees, double contrast, double brightness) =>
        Build(WaterfallPalettePreset.Magma, hueShiftDegrees, contrast, brightness, SpectrumDisplayPolicy.DefaultGamma);

    public static byte[] BuildCustom(
        string colorMap,
        double hueShiftDegrees,
        double contrast,
        double brightness,
        double gamma)
    {
        var stops = WaterfallColorMap.Parse(colorMap);
        return WaterfallColorMap.BuildBgra(stops, hueShiftDegrees, contrast, brightness, gamma);
    }

    public static byte[] Build(
        WaterfallPalettePreset preset,
        double hueShiftDegrees,
        double contrast,
        double brightness,
        double gamma)
    {
        var stops = StopsFor(SpectrumDisplayPolicy.NormalizePalette(preset));
        contrast = Math.Clamp(contrast, 0.5, 2.0);
        brightness = Math.Clamp(brightness, -1.0, 1.0) * 0.5;
        gamma = SpectrumDisplayPolicy.NormalizeGamma(gamma);
        var palette = new byte[256 * 4];
        for (var i = 0; i < 256; i++)
        {
            var t = i / 255.0;
            var adjusted = Math.Clamp((t - 0.5) * contrast + 0.5 + brightness, 0.0, 1.0);
            if (Math.Abs(gamma - 1.0) > 0.0001)
            {
                adjusted = Math.Pow(adjusted, 1.0 / gamma);
            }

            var segment = 0;
            while (segment < stops.Length - 2 && adjusted > stops[segment + 1].T) segment++;
            var a = stops[segment];
            var b = stops[segment + 1];
            var span = b.T - a.T;
            var f = span > 0.000001 ? (adjusted - a.T) / span : 0.0;
            f = Math.Clamp(f, 0.0, 1.0);
            var r = (byte)Math.Round(a.R + (b.R - a.R) * f);
            var g = (byte)Math.Round(a.G + (b.G - a.G) * f);
            var bl = (byte)Math.Round(a.B + (b.B - a.B) * f);
            if (Math.Abs(hueShiftDegrees) > 0.001)
            {
                (r, g, bl) = ColorMath.ShiftHue(r, g, bl, hueShiftDegrees);
            }

            palette[i * 4 + 0] = bl;
            palette[i * 4 + 1] = g;
            palette[i * 4 + 2] = r;
            palette[i * 4 + 3] = 255;
        }

        return palette;
    }

    private static (double T, byte R, byte G, byte B)[] StopsFor(WaterfallPalettePreset preset) => preset switch
    {
        WaterfallPalettePreset.Inferno => InfernoStops,
        WaterfallPalettePreset.Plasma => PlasmaStops,
        WaterfallPalettePreset.Viridis => ViridisStops,
        WaterfallPalettePreset.Ocean => OceanStops,
        WaterfallPalettePreset.Fire => FireStops,
        WaterfallPalettePreset.Grayscale => GrayscaleStops,
        WaterfallPalettePreset.Classic => ClassicStops,
        _ => MagmaStops,
    };
}
