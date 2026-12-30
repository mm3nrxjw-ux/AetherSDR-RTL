using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class StereoControlTests
{
    private const double TwoPi = 2.0 * Math.PI;

    [Fact]
    public void FmStereoPolicy_NormalizesRangesAndDefaults()
    {
        Assert.Equal(1.5, FmStereoPolicy.NormalizePilotLockThresholdPercent(double.NaN));
        Assert.Equal(0.5, FmStereoPolicy.NormalizePilotLockThresholdPercent(0.0));
        Assert.Equal(8.0, FmStereoPolicy.NormalizePilotLockThresholdPercent(99.0));
        Assert.Equal(100.0, FmStereoPolicy.NormalizeStereoBlendPercent(double.PositiveInfinity));
        Assert.Equal(0.0, FmStereoPolicy.NormalizeStereoBlendPercent(-10.0));
        Assert.Equal(100.0, FmStereoPolicy.NormalizeStereoBlendPercent(150.0));
        Assert.Equal(0.015, FmStereoPolicy.ToPilotLockThreshold(1.5));
        Assert.Equal(1.0, FmStereoPolicy.ToMaxStereoBlend(100.0));
    }

    [Fact]
    public void FmStereoDecoder_DefaultSettingsPreserveStereoLock()
    {
        SynthesizeMpx(0.09, out var inputI, out var inputQ);
        var decoder = new FmStereoDecoder(256000.0, FmDeEmphasisMode.Off);
        var left = new float[inputI.Length];
        var right = new float[inputI.Length];
        decoder.Process(inputI, inputQ, left, right, stereoEnabled: true);

        Assert.True(decoder.StereoLocked);
        Assert.InRange(decoder.StereoBlend, 0.9, 1.0);
        Assert.True(DifferenceRms(left, right) > 0.05);
    }

    [Fact]
    public void FmStereoDecoder_PilotThresholdSuppressesStereoWhenPilotIsBelowThreshold()
    {
        SynthesizeMpx(0.09, out var inputI, out var inputQ);
        var baseline = new FmStereoDecoder(256000.0, FmDeEmphasisMode.Off);
        var baseL = new float[inputI.Length];
        var baseR = new float[inputI.Length];
        baseline.Process(inputI, inputQ, baseL, baseR, stereoEnabled: true);
        var baseDifference = DifferenceRms(baseL, baseR);

        var highThreshold = new FmStereoDecoder(256000.0, FmDeEmphasisMode.Off);
        highThreshold.Configure(FmStereoPolicy.ToPilotLockThreshold(4.0), FmStereoPolicy.ToMaxStereoBlend(100.0));
        var highL = new float[inputI.Length];
        var highR = new float[inputI.Length];
        highThreshold.Process(inputI, inputQ, highL, highR, stereoEnabled: true);

        Assert.False(highThreshold.StereoLocked);
        Assert.InRange(highThreshold.StereoBlend, 0.1, 0.35);
        Assert.True(DifferenceRms(highL, highR) < baseDifference * 0.6);

        var suppressed = new FmStereoDecoder(256000.0, FmDeEmphasisMode.Off);
        suppressed.Configure(FmStereoPolicy.ToPilotLockThreshold(8.0), FmStereoPolicy.ToMaxStereoBlend(100.0));
        var suppressedL = new float[inputI.Length];
        var suppressedR = new float[inputI.Length];
        suppressed.Process(inputI, inputQ, suppressedL, suppressedR, stereoEnabled: true);
        Assert.False(suppressed.StereoLocked);
        Assert.Equal(0.0, suppressed.StereoBlend, 3);
        Assert.True(DifferenceRms(suppressedL, suppressedR) < 1e-4);
    }

    [Fact]
    public void FmStereoDecoder_MaxStereoBlendLimitsStereoDifference()
    {
        SynthesizeMpx(0.09, out var inputI, out var inputQ);
        var baseline = new FmStereoDecoder(256000.0, FmDeEmphasisMode.Off);
        var baseL = new float[inputI.Length];
        var baseR = new float[inputI.Length];
        baseline.Process(inputI, inputQ, baseL, baseR, stereoEnabled: true);
        var baseDifference = DifferenceRms(baseL, baseR);

        var halfBlend = new FmStereoDecoder(256000.0, FmDeEmphasisMode.Off);
        halfBlend.Configure(FmStereoPolicy.ToPilotLockThreshold(1.5), FmStereoPolicy.ToMaxStereoBlend(50.0));
        var halfL = new float[inputI.Length];
        var halfR = new float[inputI.Length];
        halfBlend.Process(inputI, inputQ, halfL, halfR, stereoEnabled: true);

        Assert.False(halfBlend.StereoLocked);
        Assert.InRange(halfBlend.StereoBlend, 0.35, 0.5);
        var halfDifference = DifferenceRms(halfL, halfR);
        Assert.True(halfDifference < baseDifference * 0.75);
        Assert.True(halfDifference > baseDifference * 0.2);

        var monoBlend = new FmStereoDecoder(256000.0, FmDeEmphasisMode.Off);
        monoBlend.Configure(FmStereoPolicy.ToPilotLockThreshold(1.5), FmStereoPolicy.ToMaxStereoBlend(0.0));
        var monoL = new float[inputI.Length];
        var monoR = new float[inputI.Length];
        monoBlend.Process(inputI, inputQ, monoL, monoR, stereoEnabled: true);

        Assert.False(monoBlend.StereoLocked);
        Assert.Equal(0.0, monoBlend.StereoBlend, 3);
        Assert.True(DifferenceRms(monoL, monoR) < 1e-4);
    }

    private static void SynthesizeMpx(double pilotAmplitude, out float[] inputI, out float[] inputQ)
    {
        const double rate = 256000.0;
        const double seconds = 0.7;
        var samples = (int)(rate * seconds);
        inputI = new float[samples];
        inputQ = new float[samples];
        var phase = 0.0;
        for (var n = 0; n < samples; n++)
        {
            var t = n / rate;
            var left = 0.5 * Math.Cos(TwoPi * 1000.0 * t);
            var right = 0.5 * Math.Cos(TwoPi * 2000.0 * t);
            var mpx = 0.9 * (left + right)
                      + 0.1 * (left - right) * Math.Cos(TwoPi * 38000.0 * t)
                      + pilotAmplitude * Math.Cos(TwoPi * 19000.0 * t);
            phase += TwoPi * 75000.0 * mpx / rate;
            inputI[n] = (float)Math.Cos(phase);
            inputQ[n] = (float)Math.Sin(phase);
        }
    }

    private static double DifferenceRms(float[] left, float[] right)
    {
        var skip = left.Length / 2;
        double sum = 0.0;
        var count = 0;
        for (var i = skip; i < left.Length; i++)
        {
            var difference = left[i] - right[i];
            sum += difference * difference;
            count++;
        }

        return Math.Sqrt(sum / Math.Max(1, count));
    }
}
