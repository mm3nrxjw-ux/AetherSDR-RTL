using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class NoiseReductionTests
{
    [Fact]
    public void NoiseBlanker_AttenuatesImpulse()
    {
        const int frames = 480;
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            left[i] = 0.1f * MathF.Sin(2f * MathF.PI * 1000f * i / 48000f);
            right[i] = left[i];
        }

        left[400] = 1.0f;
        right[400] = 1.0f;
        var blanker = new NoiseBlanker();
        blanker.Process(left, right, frames, 80);
        Assert.True(MathF.Abs(left[400]) < 0.2f);
        Assert.True(MathF.Abs(right[400]) < 0.2f);
    }

    [Fact]
    public void AnlLimiter_LimitsPeaks()
    {
        const int frames = 480;
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            left[i] = MathF.Sin(2f * MathF.PI * 1000f * i / 48000f);
            right[i] = left[i];
        }

        var limiter = new AnlLimiter();
        limiter.Process(left, right, frames, 50);
        var peak = 0f;
        for (var i = 0; i < frames; i++)
        {
            peak = MathF.Max(peak, MathF.Abs(left[i]));
        }

        Assert.True(peak < 0.7f);
    }

    [Fact]
    public void ManualNotch_AttenuatesTone()
    {
        const int frames = 4800;
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            left[i] = 0.5f * MathF.Sin(2f * MathF.PI * 1000f * i / 48000f);
            right[i] = left[i];
        }

        var chain = new NoiseReductionChain();
        chain.Configure(false, 50, false, 50, true, 1000, false, 50);
        chain.Process(left, right, frames);
        var rms = Rms(left, 2400, 2400);
        Assert.True(rms < 0.05f, $"RMS was {rms}");
    }

    [Fact]
    public void AutoNotch_DetectsAndAttenuatesTone()
    {
        const int frames = 9600;
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            left[i] = 0.5f * MathF.Sin(2f * MathF.PI * 1000f * i / 48000f);
            right[i] = left[i];
        }

        var chain = new NoiseReductionChain();
        chain.Configure(false, 50, false, 50, false, 1000, true, 100);
        chain.Process(left, right, frames);
        var rms = Rms(left, 4800, 4800);
        Assert.True(rms < 0.1f, $"RMS was {rms}");
    }

    [Fact]
    public void Chain_DisabledLeavesAudioUnchanged()
    {
        const int frames = 256;
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            left[i] = 0.25f * MathF.Sin(2f * MathF.PI * 440f * i / 48000f);
            right[i] = -left[i];
        }

        var expectedL = (float[])left.Clone();
        var expectedR = (float[])right.Clone();
        var chain = new NoiseReductionChain();
        chain.Configure(false, 50, false, 50, false, 1000, false, 50);
        chain.Process(left, right, frames);
        Assert.Equal(expectedL, left);
        Assert.Equal(expectedR, right);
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
}
