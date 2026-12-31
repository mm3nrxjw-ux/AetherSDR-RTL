using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class SpectralNoiseReductionTests
{
    [Fact]
    public void Policy_NormalizesAndFormats()
    {
        Assert.Equal(50.0, SpectralNoiseReductionPolicy.DefaultStrength);
        Assert.Equal(0.0, SpectralNoiseReductionPolicy.NormalizeStrength(-10));
        Assert.Equal(100.0, SpectralNoiseReductionPolicy.NormalizeStrength(150));
        Assert.Equal(50.0, SpectralNoiseReductionPolicy.NormalizeStrength(double.NaN));
        Assert.Equal(SpectralNoiseReductionMode.Wiener, SpectralNoiseReductionPolicy.NormalizeMode((SpectralNoiseReductionMode)99));
        Assert.Equal("Wiener", SpectralNoiseReductionPolicy.Label(SpectralNoiseReductionMode.Wiener));
        Assert.Equal("Spectral subtraction", SpectralNoiseReductionPolicy.Label(SpectralNoiseReductionMode.SpectralSubtraction));
        Assert.Equal("Off", SpectralNoiseReductionPolicy.FormatSummary(false, SpectralNoiseReductionMode.Wiener, 50));
        Assert.Equal("Wiener · 50%", SpectralNoiseReductionPolicy.FormatSummary(true, SpectralNoiseReductionMode.Wiener, 50));
        Assert.Equal("Spectral subtraction · 75%", SpectralNoiseReductionPolicy.FormatSummary(true, SpectralNoiseReductionMode.SpectralSubtraction, 75));
        Assert.Equal("Frequency-domain noise reduction off", SpectralNoiseReductionPolicy.FormatHint(false, SpectralNoiseReductionMode.Wiener, 50));
        Assert.Equal("Wiener spectral noise reduction · 50% strength", SpectralNoiseReductionPolicy.FormatHint(true, SpectralNoiseReductionMode.Wiener, 50));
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
        chain.Configure(false, 50, false, 50, false, 1000, false, 50, true, SpectralNoiseReductionMode.Wiener, 0);
        chain.Process(left, right, frames);
        Assert.Equal(expectedLeft, left);
        Assert.Equal(expectedRight, right);
    }

    [Theory]
    [InlineData(SpectralNoiseReductionMode.Wiener)]
    [InlineData(SpectralNoiseReductionMode.SpectralSubtraction)]
    public void Chain_AttenuatesStationaryWhiteNoise(SpectralNoiseReductionMode mode)
    {
        const int frames = 48000;
        var random = new Random(1234);
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            var sample = (float)(random.NextDouble() * 2.0 - 1.0) * 0.15f;
            left[i] = sample;
            right[i] = -sample;
        }

        var inputRms = Rms(left, 0, frames);
        var chain = new NoiseReductionChain();
        chain.Configure(false, 50, false, 50, false, 1000, false, 50, true, mode, 80);
        chain.Process(left, right, frames);
        var outputLeftRms = Rms(left, 24000, 24000);
        var outputRightRms = Rms(right, 24000, 24000);
        Assert.True(outputLeftRms < inputRms * 0.75f, $"{mode} left RMS {outputLeftRms} vs {inputRms}");
        Assert.True(outputRightRms < inputRms * 0.75f, $"{mode} right RMS {outputRightRms} vs {inputRms}");
    }

    [Theory]
    [InlineData(SpectralNoiseReductionMode.Wiener)]
    [InlineData(SpectralNoiseReductionMode.SpectralSubtraction)]
    public void Chain_PreservesToneAboveNoise(SpectralNoiseReductionMode mode)
    {
        const int frames = 48000;
        var random = new Random(5678);
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            var tone = 0.3f * MathF.Sin(2f * MathF.PI * 1000f * i / 48000f);
            var noise = (float)(random.NextDouble() * 2.0 - 1.0) * 0.04f;
            left[i] = tone + noise;
            right[i] = tone - noise;
        }

        var chain = new NoiseReductionChain();
        chain.Configure(false, 50, false, 50, false, 1000, false, 50, true, mode, 70);
        chain.Process(left, right, frames);
        var amplitude = ToneAmplitude(left, 38400, 4800, 1000.0);
        Assert.True(amplitude > 0.2f, $"{mode} tone amplitude {amplitude}");
        var noiseResidual = ResidualRms(left, 38400, 4800, 1000.0);
        Assert.True(noiseResidual < 0.05f, $"{mode} residual {noiseResidual}");
    }

    [Fact]
    public void Chain_ReenableResetsLatencyBuffers()
    {
        const int frames = 2400;
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            left[i] = 0.2f * MathF.Sin(2f * MathF.PI * 1000f * i / 48000f);
            right[i] = left[i];
        }

        var chain = new NoiseReductionChain();
        chain.Configure(false, 50, false, 50, false, 1000, false, 50, true, SpectralNoiseReductionMode.Wiener, 50);
        chain.Process(left, right, frames);
        chain.Configure(false, 50, false, 50, false, 1000, false, 50, false, SpectralNoiseReductionMode.Wiener, 50);
        var bypass = new float[frames];
        chain.Process(bypass, new float[frames], frames);
        Assert.All(bypass, sample => Assert.Equal(0f, sample));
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

    private static float ResidualRms(float[] samples, int start, int count, double frequencyHz)
    {
        double real = 0;
        double imag = 0;
        for (var i = 0; i < count; i++)
        {
            var angle = 2.0 * Math.PI * frequencyHz * (start + i) / 48000.0;
            real += samples[start + i] * Math.Cos(angle);
            imag += samples[start + i] * Math.Sin(angle);
        }

        var cosine = (float)(2.0 * real / count);
        var sine = (float)(2.0 * imag / count);
        double sum = 0;
        for (var i = 0; i < count; i++)
        {
            var angle = 2.0 * Math.PI * frequencyHz * (start + i) / 48000.0;
            var residual = samples[start + i] - cosine * MathF.Cos((float)angle) - sine * MathF.Sin((float)angle);
            sum += residual * residual;
        }

        return (float)Math.Sqrt(sum / count);
    }
}
