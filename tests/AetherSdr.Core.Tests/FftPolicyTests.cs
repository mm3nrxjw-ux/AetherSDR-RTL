using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class FftPolicyTests
{
    [Fact]
    public void DefaultsAndSupportedValues_MatchSelectorChoices()
    {
        Assert.Equal(4096, FftPolicy.DefaultSize);
        Assert.Equal(new[] { 1024, 2048, 4096, 8192, 16384 }, FftPolicy.SupportedSizes);
        Assert.Equal(new[] { FftWindow.Hann, FftWindow.BlackmanHarris, FftWindow.FlatTop, FftWindow.Hamming, FftWindow.Rectangular }, FftPolicy.SupportedWindows);
        Assert.Equal(new[] { 1, 2, 4, 8, 16 }, FftPolicy.SupportedAveraging);
        Assert.Equal(new[] { 0, 25, 50, 75 }, FftPolicy.SupportedOverlapPercents);
    }

    [Theory]
    [InlineData(1024, true)]
    [InlineData(4096, true)]
    [InlineData(16384, true)]
    [InlineData(512, false)]
    [InlineData(6000, false)]
    public void IsSupportedSize_ChecksAllowedPoints(int size, bool expected)
    {
        Assert.Equal(expected, FftPolicy.IsSupportedSize(size));
    }

    [Theory]
    [InlineData(1024, 1024)]
    [InlineData(6000, 4096)]
    [InlineData(2000, 2048)]
    [InlineData(30000, 16384)]
    [InlineData(0, 1024)]
    public void NormalizeSize_PicksNearestSupportedSize(int size, int expected)
    {
        Assert.Equal(expected, FftPolicy.NormalizeSize(size));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 2)]
    [InlineData(6, 4)]
    [InlineData(12, 8)]
    [InlineData(100, 16)]
    [InlineData(-5, 1)]
    public void NormalizeAveraging_PicksNearestSupportedCount(int averaging, int expected)
    {
        Assert.Equal(expected, FftPolicy.NormalizeAveraging(averaging));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 0)]
    [InlineData(30, 25)]
    [InlineData(60, 50)]
    [InlineData(90, 75)]
    [InlineData(-10, 0)]
    public void NormalizeOverlapPercent_PicksNearestSupportedPercent(int overlap, int expected)
    {
        Assert.Equal(expected, FftPolicy.NormalizeOverlapPercent(overlap));
    }

    [Theory]
    [InlineData(4096, 0, 4096)]
    [InlineData(4096, 25, 3072)]
    [InlineData(4096, 50, 2048)]
    [InlineData(4096, 75, 1024)]
    [InlineData(1024, 75, 256)]
    [InlineData(16384, 50, 8192)]
    public void HopSamples_UsesOverlapFraction(int size, int overlap, int expected)
    {
        Assert.Equal(expected, FftPolicy.HopSamples(size, overlap));
    }

    [Fact]
    public void AvailableFrameCount_RequiresOneFrameAndCapsAtAveraging()
    {
        Assert.Equal(0, FftPolicy.AvailableFrameCount(1023, 1024, 4, 50));
        Assert.Equal(1, FftPolicy.AvailableFrameCount(1024, 1024, 4, 50));
        Assert.Equal(2, FftPolicy.AvailableFrameCount(1536, 1024, 4, 50));
        Assert.Equal(4, FftPolicy.AvailableFrameCount(4096, 1024, 4, 50));
        Assert.Equal(4, FftPolicy.AvailableFrameCount(10000, 1024, 4, 50));
        Assert.Equal(2, FftPolicy.AvailableFrameCount(1792, 1024, 8, 25));
    }

    [Theory]
    [InlineData(FftWindow.Hann, "Hann")]
    [InlineData(FftWindow.BlackmanHarris, "Blackman-Harris")]
    [InlineData(FftWindow.FlatTop, "Flat-top")]
    [InlineData(FftWindow.Hamming, "Hamming")]
    [InlineData(FftWindow.Rectangular, "Rectangular")]
    public void Label_UsesDisplayNames(FftWindow window, string expected)
    {
        Assert.Equal(expected, FftPolicy.Label(window));
    }

    [Fact]
    public void FormatSummary_DescribesFftConfiguration()
    {
        Assert.Equal("4096-pt FFT · Hann window · 4-frame averaging · 50% overlap",
            FftPolicy.FormatSummary(4096, FftWindow.Hann, 4, 50));
        Assert.Equal("16384-pt FFT · Blackman-Harris window · 16-frame averaging · 75% overlap",
            FftPolicy.FormatSummary(16384, FftWindow.BlackmanHarris, 16, 75));
        Assert.Equal("1024-pt FFT · Rectangular window · No averaging · 0% overlap",
            FftPolicy.FormatSummary(1024, FftWindow.Rectangular, 1, 0));
    }

    [Fact]
    public void CreateWindow_ProducesExpectedShapes()
    {
        const int size = 1024;
        foreach (var window in FftPolicy.SupportedWindows)
        {
            var values = FftPolicy.CreateWindow(window, size);
            Assert.Equal(size, values.Length);
            double sum = 0;
            foreach (var value in values)
            {
                Assert.True(float.IsFinite(value));
                sum += value;
            }

            Assert.True(sum > 0);
            for (var n = 1; n < size; n++)
            {
                Assert.InRange(Math.Abs(values[n] - values[size - n]), 0f, 1e-5f);
            }
        }

        var hann = FftPolicy.CreateWindow(FftWindow.Hann, size);
        Assert.InRange(hann[0], -1e-6f, 1e-6f);
        Assert.InRange(hann[size / 2], 0.9999f, 1.0001f);

        var rectangular = FftPolicy.CreateWindow(FftWindow.Rectangular, size);
        Assert.All(rectangular, value => Assert.Equal(1f, value));

        var hamming = FftPolicy.CreateWindow(FftWindow.Hamming, size);
        Assert.InRange(hamming[0], 0.079f, 0.081f);
        Assert.InRange(hamming[size / 2], 0.9999f, 1.0001f);

        var blackmanHarris = FftPolicy.CreateWindow(FftWindow.BlackmanHarris, size);
        Assert.InRange(blackmanHarris[0], -1e-4f, 1e-4f);
        Assert.InRange(blackmanHarris[size / 2], 0.9999f, 1.0001f);

        var flatTop = FftPolicy.CreateWindow(FftWindow.FlatTop, size);
        Assert.InRange(flatTop[0], -1e-3f, 1e-3f);
        Assert.InRange(flatTop[size / 2], 0.9999f, 1.0001f);
    }

    [Fact]
    public void CreateWindow_RejectsInvalidSize()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FftPolicy.CreateWindow(FftWindow.Hann, 1000));
        Assert.Throws<ArgumentOutOfRangeException>(() => FftPolicy.CreateWindow(FftWindow.Hann, 8));
    }
}

public class SpectrumAnalyzerWindowTests
{
    private const double TwoPi = 2.0 * Math.PI;

    private static byte ToByte(double normalized) =>
        (byte)Math.Clamp((int)Math.Round(127.5 + normalized * 127.5), 0, 255);

    private static byte[] MakeTone(int size, int toneBin, double amplitude = 0.9)
    {
        var raw = new byte[size * 2];
        for (var n = 0; n < size; n++)
        {
            var phase = TwoPi * toneBin * n / size;
            raw[n * 2] = ToByte(amplitude * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(amplitude * Math.Sin(phase));
        }

        return raw;
    }

    [Theory]
    [InlineData(FftWindow.Hann)]
    [InlineData(FftWindow.BlackmanHarris)]
    [InlineData(FftWindow.FlatTop)]
    [InlineData(FftWindow.Hamming)]
    [InlineData(FftWindow.Rectangular)]
    public void Compute_WindowCalibrationKeepsFullScaleToneNearZeroDbfs(FftWindow window)
    {
        const int size = 1024;
        const int toneBin = 64;
        var raw = MakeTone(size, toneBin);
        var analyzer = new SpectrumAnalyzer(size, window);
        Assert.Equal(size, analyzer.Size);
        Assert.Equal(window, analyzer.Window);

        var spectrum = new float[size];
        analyzer.Compute(raw, spectrum);
        var expectedBin = size / 2 + toneBin;
        var peakBin = 0;
        for (var i = 1; i < size; i++)
        {
            if (spectrum[i] > spectrum[peakBin]) peakBin = i;
        }

        Assert.Equal(expectedBin, peakBin);
        Assert.InRange(spectrum[peakBin], -2.5f, 0.5f);
    }

    [Fact]
    public void ComputePower_MatchesComputeDbConversion()
    {
        const int size = 1024;
        var raw = MakeTone(size, 80);
        var analyzer = new SpectrumAnalyzer(size, FftWindow.Hamming);
        var power = new float[size];
        var db = new float[size];
        analyzer.ComputePower(raw, power);
        analyzer.Compute(raw, db);
        for (var i = 0; i < size; i++)
        {
            var expected = 10f * MathF.Log10(power[i] + 1e-20f);
            expected = Math.Clamp(expected, -140f, 12f);
            Assert.InRange(Math.Abs(expected - db[i]), 0f, 0.001f);
        }
    }

    [Fact]
    public void Compute_SupportsAllSelectedSizes()
    {
        foreach (var size in FftPolicy.SupportedSizes)
        {
            var raw = MakeTone(size, 32);
            var analyzer = new SpectrumAnalyzer(size, FftWindow.Hann);
            var spectrum = new float[size];
            analyzer.Compute(raw, spectrum);
            Assert.Equal(size / 2 + 32, Array.IndexOf(spectrum, spectrum.Max()));
            Assert.InRange(spectrum.Max(), -2.5f, 0.5f);
        }
    }

    [Fact]
    public void Compute_RejectsTooShortInputAndDestination()
    {
        var analyzer = new SpectrumAnalyzer(1024);
        var spectrum = new float[1024];
        Assert.Throws<ArgumentException>(() => analyzer.Compute(new byte[100], spectrum));
        Assert.Throws<ArgumentException>(() => analyzer.Compute(new byte[2048], new float[100]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpectrumAnalyzer(1000));
    }
}
