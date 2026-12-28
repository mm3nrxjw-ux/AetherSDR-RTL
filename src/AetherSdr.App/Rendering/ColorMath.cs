namespace AetherSdr.App.Rendering;

public static class ColorMath
{
    public static (byte R, byte G, byte B) HsvToRgb(double hue, double saturation, double value)
    {
        hue = ((hue % 360.0) + 360.0) % 360.0;
        saturation = Math.Clamp(saturation, 0.0, 1.0);
        value = Math.Clamp(value, 0.0, 1.0);

        var c = value * saturation;
        var x = c * (1.0 - Math.Abs((hue / 60.0) % 2.0 - 1.0));
        var m = value - c;
        double r, g, b;
        if (hue < 60) { r = c; g = x; b = 0; }
        else if (hue < 120) { r = x; g = c; b = 0; }
        else if (hue < 180) { r = 0; g = c; b = x; }
        else if (hue < 240) { r = 0; g = x; b = c; }
        else if (hue < 300) { r = x; g = 0; b = c; }
        else { r = c; g = 0; b = x; }

        return ((byte)Math.Round((r + m) * 255.0), (byte)Math.Round((g + m) * 255.0), (byte)Math.Round((b + m) * 255.0));
    }

    public static (double H, double S, double V) RgbToHsv(byte r, byte g, byte b)
    {
        var rf = r / 255.0;
        var gf = g / 255.0;
        var bf = b / 255.0;
        var max = Math.Max(rf, Math.Max(gf, bf));
        var min = Math.Min(rf, Math.Min(gf, bf));
        var delta = max - min;
        var hue = 0.0;
        if (delta > 0.000001)
        {
            if (max == rf) hue = 60.0 * (((gf - bf) / delta) % 6.0);
            else if (max == gf) hue = 60.0 * ((bf - rf) / delta + 2.0);
            else hue = 60.0 * ((rf - gf) / delta + 4.0);
        }

        if (hue < 0) hue += 360.0;
        var saturation = max <= 0.000001 ? 0.0 : delta / max;
        return (hue, saturation, max);
    }

    public static (byte R, byte G, byte B) ShiftHue(byte r, byte g, byte b, double degrees)
    {
        if (Math.Abs(degrees) < 0.001) return (r, g, b);
        var (h, s, v) = RgbToHsv(r, g, b);
        return HsvToRgb(h + degrees, s, v);
    }
}
