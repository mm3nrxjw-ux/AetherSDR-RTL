using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class AudioCompressorTests
{
    private static (float[] Left, float[] Right) ConstantStereo(float value, int frames)
    {
        var left = Enumerable.Repeat(value, frames).ToArray();
        var right = Enumerable.Repeat(value, frames).ToArray();
        return (left, right);
    }

    [Fact]
    public void Disabled_LeavesSamplesUnchanged()
    {
        var compressor = new AudioCompressor();
        var (left, right) = ConstantStereo(0.5f, 128);
        compressor.Configure(false, -18.0, 4.0, 10.0, 150.0);

        compressor.Process(left, right, left.Length);

        Assert.All(left, sample => Assert.Equal(0.5f, sample));
        Assert.All(right, sample => Assert.Equal(0.5f, sample));
        Assert.Equal(0.0, compressor.GainReductionDb);
    }

    [Fact]
    public void AboveThreshold_ReducesLevel()
    {
        var compressor = new AudioCompressor();
        var (left, right) = ConstantStereo(0.5f, 4800);
        compressor.Configure(true, -18.0, 4.0, 0.1, 100.0);

        compressor.Process(left, right, left.Length);

        Assert.True(compressor.GainReductionDb < -6.0);
        Assert.InRange(left[^1], 0.1f, 0.25f);
        Assert.Equal(left[^1], right[^1]);
    }

    [Fact]
    public void BelowThreshold_IsUnchanged()
    {
        var compressor = new AudioCompressor();
        var (left, right) = ConstantStereo(0.05f, 4800);
        compressor.Configure(true, -18.0, 4.0, 0.1, 100.0);

        compressor.Process(left, right, left.Length);

        Assert.Equal(0.0, compressor.GainReductionDb);
        Assert.InRange(left[^1], 0.0499f, 0.0501f);
    }

    [Fact]
    public void HigherRatio_ReducesMore()
    {
        var gentle = new AudioCompressor();
        var aggressive = new AudioCompressor();
        var (gentleLeft, gentleRight) = ConstantStereo(0.5f, 4800);
        var (aggressiveLeft, aggressiveRight) = ConstantStereo(0.5f, 4800);
        gentle.Configure(true, -18.0, 2.0, 0.1, 100.0);
        aggressive.Configure(true, -18.0, 8.0, 0.1, 100.0);

        gentle.Process(gentleLeft, gentleRight, gentleLeft.Length);
        aggressive.Process(aggressiveLeft, aggressiveRight, aggressiveLeft.Length);

        Assert.True(aggressive.GainReductionDb < gentle.GainReductionDb);
        Assert.True(aggressiveLeft[^1] < gentleLeft[^1]);
    }

    [Fact]
    public void FastAttack_ReducesSoonerThanSlowAttack()
    {
        var fast = new AudioCompressor();
        var slow = new AudioCompressor();
        var (fastLeft, fastRight) = ConstantStereo(0.5f, 200);
        var (slowLeft, slowRight) = ConstantStereo(0.5f, 200);
        fast.Configure(true, -18.0, 4.0, 0.1, 100.0);
        slow.Configure(true, -18.0, 4.0, 50.0, 100.0);

        fast.Process(fastLeft, fastRight, fastLeft.Length);
        slow.Process(slowLeft, slowRight, slowLeft.Length);

        Assert.True(fast.GainReductionDb < slow.GainReductionDb);
        Assert.True(fastLeft[^1] < slowLeft[^1]);
    }

    [Fact]
    public void FastRelease_RecoversSoonerThanSlowRelease()
    {
        var fast = new AudioCompressor();
        var slow = new AudioCompressor();
        var (fastLeft, fastRight) = ConstantStereo(0.5f, 4800);
        var (slowLeft, slowRight) = ConstantStereo(0.5f, 4800);
        fast.Configure(true, -18.0, 4.0, 0.1, 10.0);
        slow.Configure(true, -18.0, 4.0, 0.1, 1000.0);
        fast.Process(fastLeft, fastRight, fastLeft.Length);
        slow.Process(slowLeft, slowRight, slowLeft.Length);

        var (fastQuietLeft, fastQuietRight) = ConstantStereo(0.001f, 480);
        var (slowQuietLeft, slowQuietRight) = ConstantStereo(0.001f, 480);
        fast.Process(fastQuietLeft, fastQuietRight, fastQuietLeft.Length);
        slow.Process(slowQuietLeft, slowQuietRight, slowQuietLeft.Length);

        Assert.True(fast.GainReductionDb > slow.GainReductionDb);
    }
}
