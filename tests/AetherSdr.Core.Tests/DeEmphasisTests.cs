using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class DeEmphasisTests
{
    private static double DecodeToneRms(FmDeEmphasisMode mode, double toneHz = 10_000.0)
    {
        const double rate = 256_000.0;
        const double deviation = 75_000.0;
        var count = (int)(rate * 0.1);
        var inputI = new float[count];
        var inputQ = new float[count];
        var outputL = new float[count];
        var outputR = new float[count];
        for (var n = 0; n < count; n++)
        {
            var t = n / rate;
            var phase = deviation / toneHz * Math.Sin(2.0 * Math.PI * toneHz * t);
            inputI[n] = (float)Math.Cos(phase);
            inputQ[n] = (float)Math.Sin(phase);
        }

        var decoder = new FmStereoDecoder(rate, mode);
        decoder.Process(inputI, inputQ, outputL, outputR, stereoEnabled: false);

        var start = count / 2;
        double sum = 0.0;
        for (var n = start; n < count; n++)
        {
            sum += outputL[n] * (double)outputL[n];
        }

        return Math.Sqrt(sum / (count - start));
    }

    [Fact]
    public void Off_PassesMoreHighFrequencyThan50And75()
    {
        var off = DecodeToneRms(FmDeEmphasisMode.Off);
        var us50 = DecodeToneRms(FmDeEmphasisMode.Us50);
        var us75 = DecodeToneRms(FmDeEmphasisMode.Us75);

        Assert.True(off > us50);
        Assert.True(us50 > us75);
        Assert.True(us75 > 0.0);
    }

    [Fact]
    public void Us75_AttenuatesMoreThanUs50At10kHz()
    {
        var us50 = DecodeToneRms(FmDeEmphasisMode.Us50);
        var us75 = DecodeToneRms(FmDeEmphasisMode.Us75);

        var ratio = us75 / us50;
        Assert.InRange(ratio, 0.55, 0.80);
    }
}
