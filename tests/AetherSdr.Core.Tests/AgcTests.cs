using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class AgcTests
{
    [Fact]
    public void Off_BypassesGainAndLeavesSamplesUnchanged()
    {
        var agc = new AudioAgc { TargetRms = 0.12 };
        var left = Enumerable.Repeat(0.5f, 64).ToArray();
        var right = Enumerable.Repeat(-0.25f, 64).ToArray();

        agc.Process(left, right, 64, active: true, AgcMode.Off);

        Assert.Equal(1.0, agc.Gain);
        Assert.All(left, sample => Assert.Equal(0.5f, sample));
        Assert.All(right, sample => Assert.Equal(-0.25f, sample));
    }

    [Fact]
    public void Fast_RespondsFasterThanMediumAndSlow()
    {
        var fast = new AudioAgc { TargetRms = 0.12 };
        var medium = new AudioAgc { TargetRms = 0.12 };
        var slow = new AudioAgc { TargetRms = 0.12 };

        var fastLeft = Enumerable.Repeat(0.01f, 64).ToArray();
        var fastRight = Enumerable.Repeat(0.01f, 64).ToArray();
        var mediumLeft = Enumerable.Repeat(0.01f, 64).ToArray();
        var mediumRight = Enumerable.Repeat(0.01f, 64).ToArray();
        var slowLeft = Enumerable.Repeat(0.01f, 64).ToArray();
        var slowRight = Enumerable.Repeat(0.01f, 64).ToArray();

        fast.Process(fastLeft, fastRight, 64, active: true, AgcMode.Fast);
        medium.Process(mediumLeft, mediumRight, 64, active: true, AgcMode.Medium);
        slow.Process(slowLeft, slowRight, 64, active: true, AgcMode.Slow);

        Assert.True(fast.Gain > medium.Gain);
        Assert.True(medium.Gain > slow.Gain);
        Assert.True(slow.Gain > 1.0);
    }

    [Fact]
    public void Slow_StillNormalizesQuietSignalOverTime()
    {
        var agc = new AudioAgc { TargetRms = 0.12 };
        var left = new float[480];
        var right = new float[480];
        for (var block = 0; block < 400; block++)
        {
            for (var i = 0; i < left.Length; i++)
            {
                left[i] = 0.005f * MathF.Sin(i * 0.1f);
                right[i] = 0.005f * MathF.Sin(i * 0.1f + 0.5f);
            }

            agc.Process(left, right, left.Length, active: true, AgcMode.Slow);
        }

        var rms = Math.Sqrt(left.Select(x => (double)x * x).Average());
        Assert.InRange(rms, 0.08, 0.16);
    }
}
