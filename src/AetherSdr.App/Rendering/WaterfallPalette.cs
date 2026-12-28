namespace AetherSdr.App.Rendering;

/// <summary>Magma-like 256-entry BGRA palette for the waterfall.</summary>
public static class WaterfallPalette
{
    public static readonly byte[] Bgra = Build(0.0, 1.0, 0.0);

    public static byte[] Build(double hueShiftDegrees, double contrast, double brightness)
    {
        var stops = new (double T, byte R, byte G, byte B)[]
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

        contrast = Math.Clamp(contrast, 0.5, 2.0);
        brightness = Math.Clamp(brightness, -1.0, 1.0) * 0.5;
        var palette = new byte[256 * 4];
        for (var i = 0; i < 256; i++)
        {
            var t = i / 255.0;
            var adjusted = Math.Clamp((t - 0.5) * contrast + 0.5 + brightness, 0.0, 1.0);
            var segment = 0;
            while (segment < stops.Length - 2 && adjusted > stops[segment + 1].T) segment++;
            var a = stops[segment];
            var b = stops[segment + 1];
            var f = (adjusted - a.T) / (b.T - a.T);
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
}
