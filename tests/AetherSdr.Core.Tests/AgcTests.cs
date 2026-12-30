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

    [Fact]
    public void AgcPolicy_NormalizesRangesAndProvidesPresets()
    {
        Assert.Equal(12.0, AgcPolicy.NormalizeTargetPercent(double.NaN));
        Assert.Equal(1.0, AgcPolicy.NormalizeTargetPercent(0.0));
        Assert.Equal(50.0, AgcPolicy.NormalizeTargetPercent(100.0));
        Assert.Equal(0.12, AgcPolicy.NormalizeTargetRms(double.NaN));
        Assert.Equal(1.0, AgcPolicy.NormalizeAttackMs(-5.0));
        Assert.Equal(1000.0, AgcPolicy.NormalizeAttackMs(5000.0));
        Assert.Equal(10.0, AgcPolicy.NormalizeReleaseMs(0.0));
        Assert.Equal(5000.0, AgcPolicy.NormalizeReleaseMs(9000.0));
        Assert.Equal(10.0, AgcPolicy.NormalizeDecayMs(0.0));
        Assert.Equal(10000.0, AgcPolicy.NormalizeDecayMs(20000.0));

        var fast = AgcPolicy.Preset(AgcMode.Fast);
        var medium = AgcPolicy.Preset(AgcMode.Medium);
        var slow = AgcPolicy.Preset(AgcMode.Slow);
        Assert.Equal(10.0, fast.AttackMs);
        Assert.Equal(80.0, fast.ReleaseMs);
        Assert.Equal(150.0, fast.DecayMs);
        Assert.Equal(25.0, medium.AttackMs);
        Assert.Equal(300.0, medium.ReleaseMs);
        Assert.Equal(500.0, medium.DecayMs);
        Assert.Equal(80.0, slow.AttackMs);
        Assert.Equal(1200.0, slow.ReleaseMs);
        Assert.Equal(2000.0, slow.DecayMs);

        var normalized = AgcPolicy.Normalize(30.0, 5.0, 200.0, 100.0);
        Assert.Equal(0.30, normalized.TargetRms);
        Assert.Equal(5.0, normalized.AttackMs);
        Assert.Equal(200.0, normalized.ReleaseMs);
        Assert.Equal(100.0, normalized.DecayMs);
    }

    [Fact]
    public void AudioAgc_CustomTargetLevel_ChangesNormalizedGain()
    {
        var low = new AudioAgc { TargetRms = 0.06, AttackMs = 5.0, ReleaseMs = 300.0, DecayMs = 500.0 };
        var high = new AudioAgc { TargetRms = 0.24, AttackMs = 5.0, ReleaseMs = 300.0, DecayMs = 500.0 };
        var lowLeft = new float[480];
        var lowRight = new float[480];
        var highLeft = new float[480];
        var highRight = new float[480];
        for (var block = 0; block < 150; block++)
        {
            Array.Fill(lowLeft, 0.01f);
            Array.Fill(lowRight, 0.01f);
            Array.Fill(highLeft, 0.01f);
            Array.Fill(highRight, 0.01f);
            low.Process(lowLeft, lowRight, 480, active: true, AgcMode.Medium);
            high.Process(highLeft, highRight, 480, active: true, AgcMode.Medium);
        }

        Assert.InRange(low.Gain, 5.0, 7.0);
        Assert.InRange(high.Gain, 20.0, 28.0);
        Assert.True(high.Gain > low.Gain * 2.5);
    }

    [Fact]
    public void AudioAgc_AttackAndRelease_ControlConvergenceSpeed()
    {
        var fastAttack = new AudioAgc { TargetRms = 0.12, AttackMs = 1.0, ReleaseMs = 300.0, DecayMs = 500.0 };
        var slowAttack = new AudioAgc { TargetRms = 0.12, AttackMs = 200.0, ReleaseMs = 300.0, DecayMs = 500.0 };
        var fastLeft = Enumerable.Repeat(0.5f, 480).ToArray();
        var fastRight = Enumerable.Repeat(0.5f, 480).ToArray();
        var slowLeft = Enumerable.Repeat(0.5f, 480).ToArray();
        var slowRight = Enumerable.Repeat(0.5f, 480).ToArray();
        fastAttack.Process(fastLeft, fastRight, 480, active: true, AgcMode.Medium);
        slowAttack.Process(slowLeft, slowRight, 480, active: true, AgcMode.Medium);
        Assert.True(fastAttack.Gain < 0.3);
        Assert.True(slowAttack.Gain > 0.8);
        Assert.True(fastAttack.Gain < slowAttack.Gain);

        var fastRelease = new AudioAgc { TargetRms = 0.12, AttackMs = 1.0, ReleaseMs = 10.0, DecayMs = 500.0 };
        var slowRelease = new AudioAgc { TargetRms = 0.12, AttackMs = 1.0, ReleaseMs = 2000.0, DecayMs = 500.0 };
        var chargeLeft = Enumerable.Repeat(0.5f, 480).ToArray();
        var chargeRight = Enumerable.Repeat(0.5f, 480).ToArray();
        var charge2Left = Enumerable.Repeat(0.5f, 480).ToArray();
        var charge2Right = Enumerable.Repeat(0.5f, 480).ToArray();
        fastRelease.Process(chargeLeft, chargeRight, 480, active: true, AgcMode.Medium);
        slowRelease.Process(charge2Left, charge2Right, 480, active: true, AgcMode.Medium);
        var quietLeft = Enumerable.Repeat(0.005f, 480).ToArray();
        var quietRight = Enumerable.Repeat(0.005f, 480).ToArray();
        var quiet2Left = Enumerable.Repeat(0.005f, 480).ToArray();
        var quiet2Right = Enumerable.Repeat(0.005f, 480).ToArray();
        fastRelease.Process(quietLeft, quietRight, 480, active: true, AgcMode.Medium);
        slowRelease.Process(quiet2Left, quiet2Right, 480, active: true, AgcMode.Medium);
        Assert.True(fastRelease.Gain > 10.0);
        Assert.True(slowRelease.Gain < 1.0);
        Assert.True(fastRelease.Gain > slowRelease.Gain * 5.0);
    }

    [Fact]
    public void AudioAgc_DecayMovesGainTowardUnityWhenInactiveOrSilent()
    {
        var fastDecay = new AudioAgc { TargetRms = 0.12, AttackMs = 1.0, ReleaseMs = 1.0, DecayMs = 10.0 };
        var slowDecay = new AudioAgc { TargetRms = 0.12, AttackMs = 1.0, ReleaseMs = 1.0, DecayMs = 1000.0 };
        for (var block = 0; block < 20; block++)
        {
            var left = Enumerable.Repeat(0.005f, 480).ToArray();
            var right = Enumerable.Repeat(0.005f, 480).ToArray();
            var left2 = Enumerable.Repeat(0.005f, 480).ToArray();
            var right2 = Enumerable.Repeat(0.005f, 480).ToArray();
            fastDecay.Process(left, right, 480, active: true, AgcMode.Medium);
            slowDecay.Process(left2, right2, 480, active: true, AgcMode.Medium);
        }

        Assert.True(fastDecay.Gain > 15.0);
        Assert.True(slowDecay.Gain > 15.0);
        var inactiveLeft = new float[480];
        var inactiveRight = new float[480];
        var inactive2Left = new float[480];
        var inactive2Right = new float[480];
        fastDecay.Process(inactiveLeft, inactiveRight, 480, active: false, AgcMode.Medium);
        slowDecay.Process(inactive2Left, inactive2Right, 480, active: false, AgcMode.Medium);
        Assert.True(fastDecay.Gain > 1.0);
        Assert.True(fastDecay.Gain < slowDecay.Gain);
        Assert.True(fastDecay.Gain < slowDecay.Gain * 0.7);

        var silent = new AudioAgc { TargetRms = 0.12, AttackMs = 1.0, ReleaseMs = 1.0, DecayMs = 10.0 };
        for (var block = 0; block < 20; block++)
        {
            var left = Enumerable.Repeat(0.005f, 480).ToArray();
            var right = Enumerable.Repeat(0.005f, 480).ToArray();
            silent.Process(left, right, 480, active: true, AgcMode.Medium);
        }

        var before = silent.Gain;
        var zerosLeft = new float[480];
        var zerosRight = new float[480];
        silent.Process(zerosLeft, zerosRight, 480, active: true, AgcMode.Medium);
        Assert.True(silent.Gain > 1.0);
        Assert.True(silent.Gain < before * 0.7);
    }
}
