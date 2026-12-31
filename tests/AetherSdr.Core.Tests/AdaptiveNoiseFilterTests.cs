using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class AdaptiveNoiseFilterTests
{
    [Fact]
    public void Policy_NormalizesAndFormats()
    {
        Assert.Equal(50.0, AdaptiveFilterPolicy.DefaultStrength);
        Assert.Equal(0.0, AdaptiveFilterPolicy.NormalizeStrength(-5));
        Assert.Equal(100.0, AdaptiveFilterPolicy.NormalizeStrength(200));
        Assert.Equal(50.0, AdaptiveFilterPolicy.NormalizeStrength(double.NaN));
        Assert.Equal(AdaptiveFilterMode.Lms, AdaptiveFilterPolicy.NormalizeMode((AdaptiveFilterMode)99));
        Assert.Equal("LMS", AdaptiveFilterPolicy.Label(AdaptiveFilterMode.Lms));
        Assert.Equal("RLS", AdaptiveFilterPolicy.Label(AdaptiveFilterMode.Rls));
        Assert.Equal("Off", AdaptiveFilterPolicy.FormatSummary(false, AdaptiveFilterMode.Lms, 50));
        Assert.Equal("LMS · 50%", AdaptiveFilterPolicy.FormatSummary(true, AdaptiveFilterMode.Lms, 50));
        Assert.Equal("RLS · 80%", AdaptiveFilterPolicy.FormatSummary(true, AdaptiveFilterMode.Rls, 80));
        Assert.Equal("Adaptive noise filter off", AdaptiveFilterPolicy.FormatHint(false, AdaptiveFilterMode.Rls, 50));
        Assert.Equal("RLS adaptive filter · 80% strength", AdaptiveFilterPolicy.FormatHint(true, AdaptiveFilterMode.Rls, 80));
    }

    [Fact]
    public void Chain_DisabledOrZeroStrengthLeavesAudioUnchanged()
    {
        const int frames = 512;
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            left[i] = 0.25f * MathF.Sin(2f * MathF.PI * 440f * i / 48000f);
            right[i] = -left[i];
        }

        var expectedLeft = (float[])left.Clone();
        var expectedRight = (float[])right.Clone();
        var chain = new NoiseReductionChain();
        chain.Configure(false, 50, false, 50, false, 1000, false, 50, false, SpectralNoiseReductionMode.Wiener, 50, true, AdaptiveFilterMode.Lms, 0);
        chain.Process(left, right, frames);
        Assert.Equal(expectedLeft, left);
        Assert.Equal(expectedRight, right);
    }

    [Theory]
    [InlineData(AdaptiveFilterMode.Lms)]
    [InlineData(AdaptiveFilterMode.Rls)]
    public void Chain_CancelsPersistentToneInterference(AdaptiveFilterMode mode)
    {
        const int frames = 48000;
        var random = new Random(4321);
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            var tone = 0.4f * MathF.Sin(2f * MathF.PI * 1000f * i / 48000f);
            var noise = (float)(random.NextDouble() * 2.0 - 1.0) * 0.04f;
            left[i] = tone + noise;
            right[i] = tone - noise;
        }

        var inputTone = ToneAmplitude(left, 0, 4800, 1000.0);
        var chain = new NoiseReductionChain();
        chain.Configure(false, 50, false, 50, false, 1000, false, 50, false, SpectralNoiseReductionMode.Wiener, 50, true, mode, 60);
        chain.Process(left, right, frames);
        var outputToneLeft = ToneAmplitude(left, 38400, 4800, 1000.0);
        var outputToneRight = ToneAmplitude(right, 38400, 4800, 1000.0);
        Assert.True(outputToneLeft < inputTone * 0.5f, $"{mode} left tone {outputToneLeft} vs {inputTone}");
        Assert.True(outputToneRight < inputTone * 0.5f, $"{mode} right tone {outputToneRight} vs {inputTone}");
        Assert.All(left, sample => Assert.True(float.IsFinite(sample)));
        Assert.All(right, sample => Assert.True(float.IsFinite(sample)));
    }

    [Theory]
    [InlineData(AdaptiveFilterMode.Lms)]
    [InlineData(AdaptiveFilterMode.Rls)]
    public void Chain_DoesNotAmplifyWhiteNoise(AdaptiveFilterMode mode)
    {
        const int frames = 24000;
        var random = new Random(8765);
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            left[i] = (float)(random.NextDouble() * 2.0 - 1.0) * 0.1f;
            right[i] = (float)(random.NextDouble() * 2.0 - 1.0) * 0.1f;
        }

        var inputRms = Rms(left, 0, frames);
        var chain = new NoiseReductionChain();
        chain.Configure(false, 50, false, 50, false, 1000, false, 50, false, SpectralNoiseReductionMode.Wiener, 50, true, mode, 50);
        chain.Process(left, right, frames);
        var outputRms = Rms(left, 12000, 12000);
        Assert.True(outputRms < inputRms * 1.25f, $"{mode} noise RMS {outputRms} vs {inputRms}");
        Assert.All(left, sample => Assert.True(float.IsFinite(sample)));
    }

    [Fact]
    public void Chain_ReenableResetsFilterState()
    {
        const int frames = 1024;
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            left[i] = 0.2f * MathF.Sin(2f * MathF.PI * 1000f * i / 48000f);
            right[i] = left[i];
        }

        var chain = new NoiseReductionChain();
        chain.Configure(false, 50, false, 50, false, 1000, false, 50, false, SpectralNoiseReductionMode.Wiener, 50, true, AdaptiveFilterMode.Rls, 50);
        chain.Process(left, right, frames);
        chain.Reset();
        var resetLeft = new float[frames];
        var resetRight = new float[frames];
        resetLeft[0] = 0.5f;
        resetRight[0] = 0.5f;
        chain.Process(resetLeft, resetRight, frames);
        Assert.True(resetLeft[0] <= 0.5f);
        Assert.All(resetLeft, sample => Assert.True(float.IsFinite(sample)));
        Assert.All(resetRight, sample => Assert.True(float.IsFinite(sample)));
    }

    private static float Rms(float[] samples, int start, int count)
    {
        double sum = 0;
        for (var i = start; i < start + count; i++)
        {
            sum += samples[i] * samples[i];
        }

        return (float)Math.Sqrt(sum / count);
    }

    private static float ToneAmplitude(float[] samples, int start, int count, double frequencyHz)
    {
        double real = 0;
        double imag = 0;
        for (var i = 0; i < count; i++)
        {
            var angle = 2.0 * Math.PI * frequencyHz * (start + i) / 48000.0;
            real += samples[start + i] * Math.Cos(angle);
            imag += samples[start + i] * Math.Sin(angle);
        }

        return (float)(2.0 * Math.Sqrt(real * real + imag * imag) / count);
    }
}
