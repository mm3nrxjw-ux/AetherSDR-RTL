using System.Globalization;

namespace AetherSdr.Core.Dsp;

public enum FftWindow
{
    Hann,
    BlackmanHarris,
    FlatTop,
    Hamming,
    Rectangular,
}

public static class FftPolicy
{
    public const int MinSize = 1024;
    public const int DefaultSize = 4096;
    public const int MaxSize = 16384;
    public const int DefaultAveraging = 4;
    public const int DefaultOverlapPercent = 50;
    public const int MinAveraging = 1;
    public const int MaxAveraging = 16;

    public static readonly int[] SupportedSizes = { 1024, 2048, 4096, 8192, 16384 };
    public static readonly FftWindow[] SupportedWindows =
    {
        FftWindow.Hann,
        FftWindow.BlackmanHarris,
        FftWindow.FlatTop,
        FftWindow.Hamming,
        FftWindow.Rectangular,
    };
    public static readonly int[] SupportedAveraging = { 1, 2, 4, 8, 16 };
    public static readonly int[] SupportedOverlapPercents = { 0, 25, 50, 75 };

    public static bool IsSupportedSize(int size) =>
        size is 1024 or 2048 or 4096 or 8192 or 16384;

    public static int NormalizeSize(int size)
    {
        if (IsSupportedSize(size)) return size;
        var best = DefaultSize;
        var bestDistance = int.MaxValue;
        foreach (var candidate in SupportedSizes)
        {
            var distance = Math.Abs(candidate - size);
            if (distance < bestDistance)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        return best;
    }

    public static FftWindow NormalizeWindow(FftWindow window) =>
        Enum.IsDefined(typeof(FftWindow), window) ? window : FftWindow.Hann;

    public static int NormalizeAveraging(int averaging)
    {
        if (SupportedAveraging.Contains(averaging)) return averaging;
        var best = DefaultAveraging;
        var bestDistance = int.MaxValue;
        foreach (var candidate in SupportedAveraging)
        {
            var distance = Math.Abs(candidate - averaging);
            if (distance < bestDistance)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        return best;
    }

    public static int NormalizeOverlapPercent(int overlapPercent)
    {
        if (SupportedOverlapPercents.Contains(overlapPercent)) return overlapPercent;
        var best = DefaultOverlapPercent;
        var bestDistance = int.MaxValue;
        foreach (var candidate in SupportedOverlapPercents)
        {
            var distance = Math.Abs(candidate - overlapPercent);
            if (distance < bestDistance)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        return best;
    }

    public static int HopSamples(int size, int overlapPercent)
    {
        size = NormalizeSize(size);
        overlapPercent = NormalizeOverlapPercent(overlapPercent);
        var hop = (int)Math.Round(size * (100 - overlapPercent) / 100.0, MidpointRounding.AwayFromZero);
        return Math.Max(1, hop);
    }

    public static int AvailableFrameCount(int historySamples, int size, int averaging, int overlapPercent)
    {
        size = NormalizeSize(size);
        averaging = NormalizeAveraging(averaging);
        if (historySamples < size) return 0;
        var hop = HopSamples(size, overlapPercent);
        var maxFrames = 1 + (historySamples - size) / hop;
        return Math.Clamp(Math.Min(averaging, maxFrames), 1, averaging);
    }

    public static string Label(FftWindow window) => NormalizeWindow(window) switch
    {
        FftWindow.BlackmanHarris => "Blackman-Harris",
        FftWindow.FlatTop => "Flat-top",
        FftWindow.Hamming => "Hamming",
        FftWindow.Rectangular => "Rectangular",
        _ => "Hann",
    };

    public static string FormatAveraging(int averaging)
    {
        averaging = NormalizeAveraging(averaging);
        return averaging <= 1 ? "No averaging" : string.Create(CultureInfo.InvariantCulture, $"{averaging}-frame averaging");
    }

    public static string FormatOverlap(int overlapPercent)
    {
        overlapPercent = NormalizeOverlapPercent(overlapPercent);
        return string.Create(CultureInfo.InvariantCulture, $"{overlapPercent}% overlap");
    }

    public static string FormatSummary(int size, FftWindow window, int averaging, int overlapPercent)
    {
        size = NormalizeSize(size);
        window = NormalizeWindow(window);
        averaging = NormalizeAveraging(averaging);
        overlapPercent = NormalizeOverlapPercent(overlapPercent);
        return string.Create(CultureInfo.InvariantCulture,
            $"{size}-pt FFT · {Label(window)} window · {FormatAveraging(averaging)} · {FormatOverlap(overlapPercent)}");
    }

    public static double EquivalentNoiseBandwidthFactor(FftWindow window)
    {
        window = NormalizeWindow(window);
        if (window == FftWindow.Rectangular) return 1.0;
        var w = CreateWindow(window, 1024);
        double sum = 0.0;
        double sumSquares = 0.0;
        for (var i = 0; i < w.Length; i++)
        {
            sum += w[i];
            sumSquares += (double)w[i] * w[i];
        }

        return sum <= 0.0 ? 1.0 : w.Length * sumSquares / (sum * sum);
    }

    public static double ResolutionBandwidthHz(double sampleRate, int size, FftWindow window)
    {
        if (!double.IsFinite(sampleRate) || sampleRate <= 0.0) return 0.0;
        return sampleRate / NormalizeSize(size) * EquivalentNoiseBandwidthFactor(window);
    }

    public static string FormatRbw(double hz)
    {
        if (!double.IsFinite(hz) || hz <= 0.0) return "0 Hz";
        return hz >= 1000.0
            ? string.Create(CultureInfo.InvariantCulture, $"{hz / 1000.0:0.00} kHz")
            : string.Create(CultureInfo.InvariantCulture, $"{hz:0.0} Hz");
    }

    public static float[] CreateWindow(FftWindow window, int size)
    {
        if (size < 16 || (size & (size - 1)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(size), "FFT size must be a power of two >= 16.");
        }

        window = NormalizeWindow(window);
        var result = new float[size];
        for (var n = 0; n < size; n++)
        {
            if (window == FftWindow.Hann)
            {
                result[n] = 0.5f - 0.5f * MathF.Cos(2f * MathF.PI * n / size);
                continue;
            }

            if (window == FftWindow.Rectangular)
            {
                result[n] = 1f;
                continue;
            }

            var phase = 2.0 * Math.PI * n / size;
            result[n] = window switch
            {
                FftWindow.Hamming => (float)(0.54 - 0.46 * Math.Cos(phase)),
                FftWindow.BlackmanHarris => (float)(0.35875 - 0.48829 * Math.Cos(phase) + 0.14128 * Math.Cos(2 * phase) - 0.01168 * Math.Cos(3 * phase)),
                FftWindow.FlatTop => (float)(0.21557895 - 0.41663158 * Math.Cos(phase) + 0.277263158 * Math.Cos(2 * phase) - 0.083578947 * Math.Cos(3 * phase) + 0.006947368 * Math.Cos(4 * phase)),
                _ => 0f,
            };
        }

        return result;
    }
}
