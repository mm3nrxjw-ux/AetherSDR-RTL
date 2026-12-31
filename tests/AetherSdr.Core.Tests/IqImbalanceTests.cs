using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class IqImbalancePolicyTests
{
    private const double TwoPi = 2.0 * Math.PI;

    [Fact]
    public void Defaults_AreDisabledIdentity()
    {
        Assert.Equal(0.0, IqImbalancePolicy.DefaultAmplitudeDb);
        Assert.Equal(0.0, IqImbalancePolicy.DefaultPhaseDeg);
        Assert.False(IqImbalanceCorrection.None.Active);
        var (i, q) = IqImbalanceCorrection.None.Apply(0.4f, -0.3f);
        Assert.Equal(0.4f, i);
        Assert.Equal(-0.3f, q);
    }

    [Fact]
    public void Normalize_ClampsAndRejectsNonFiniteValues()
    {
        Assert.Equal(-3.0, IqImbalancePolicy.NormalizeAmplitudeDb(-99.0));
        Assert.Equal(3.0, IqImbalancePolicy.NormalizeAmplitudeDb(99.0));
        Assert.Equal(0.0, IqImbalancePolicy.NormalizeAmplitudeDb(double.NaN));
        Assert.Equal(0.0, IqImbalancePolicy.NormalizeAmplitudeDb(double.PositiveInfinity));
        Assert.Equal(-20.0, IqImbalancePolicy.NormalizePhaseDeg(-90.0));
        Assert.Equal(20.0, IqImbalancePolicy.NormalizePhaseDeg(90.0));
        Assert.Equal(0.0, IqImbalancePolicy.NormalizePhaseDeg(double.NaN));
        Assert.Equal(0.0, IqImbalancePolicy.NormalizePhaseDeg(double.NegativeInfinity));
    }

    [Fact]
    public void Resolve_DisabledOrZero_ReturnsIdentity()
    {
        Assert.False(IqImbalancePolicy.Resolve(false, 2.0, 5.0).Active);
        Assert.False(IqImbalancePolicy.Resolve(true, 0.0, 0.0).Active);
        Assert.False(IqImbalancePolicy.Resolve(true, 1e-9, -1e-9).Active);
    }

    [Fact]
    public void Resolve_ComputesAmplitudeGainAndPhaseCrossTerms()
    {
        var correction = IqImbalancePolicy.Resolve(true, 2.0, 10.0);
        Assert.True(correction.Active);

        var qScale = Math.Pow(10.0, 2.0 / 20.0);
        var radians = 10.0 * Math.PI / 180.0;
        Assert.InRange(correction.QGain, (float)(qScale / Math.Cos(radians)) - 1e-4f, (float)(qScale / Math.Cos(radians)) + 1e-4f);
        Assert.InRange(correction.Cross, (float)Math.Tan(radians) - 1e-4f, (float)Math.Tan(radians) + 1e-4f);

        var (i, q) = correction.Apply(0.25f, -0.5f);
        Assert.Equal(0.25f, i);
        Assert.InRange(q, -0.5f * correction.QGain - 0.25f * correction.Cross - 1e-4f, -0.5f * correction.QGain - 0.25f * correction.Cross + 1e-4f);
    }

    [Fact]
    public void Apply_CorrectsSyntheticAmplitudeAndPhaseImbalance()
    {
        const double amplitudeScale = 0.8;
        const double phaseErrorDeg = 5.0;
        var amplitudeDb = 20.0 * Math.Log10(1.0 / amplitudeScale);
        var correction = IqImbalancePolicy.Resolve(true, amplitudeDb, phaseErrorDeg);
        Assert.True(correction.Active);

        for (var n = 0; n < 32; n++)
        {
            var theta = TwoPi * n / 32.0;
            var idealI = Math.Cos(theta);
            var idealQ = Math.Sin(theta);
            var measuredI = idealI;
            var measuredQ = amplitudeScale * Math.Sin(theta + phaseErrorDeg * Math.PI / 180.0);
            var (_, correctedQ) = correction.Apply((float)measuredI, (float)measuredQ);
            Assert.InRange(correctedQ, (float)idealQ - 1e-4f, (float)idealQ + 1e-4f);
        }
    }

    [Fact]
    public void SpectrumAnalyzer_CorrectionRejectsSyntheticImage()
    {
        const int size = 4096;
        const double sampleRate = 2_048_000.0;
        const double toneHz = 100_000.0;
        const double amplitudeScale = 0.8;
        const double phaseErrorDeg = 5.0;
        var raw = new byte[size * 2];
        for (var n = 0; n < size; n++)
        {
            var phase = TwoPi * toneHz * n / sampleRate;
            var i = 0.6 * Math.Cos(phase);
            var q = 0.6 * amplitudeScale * Math.Sin(phase + phaseErrorDeg * Math.PI / 180.0);
            raw[n * 2] = ToByte(i);
            raw[n * 2 + 1] = ToByte(q);
        }

        var analyzer = new SpectrumAnalyzer(size);
        var uncorrected = new float[size];
        analyzer.Compute(raw, uncorrected);
        var amplitudeDb = 20.0 * Math.Log10(1.0 / amplitudeScale);
        var correction = IqImbalancePolicy.Resolve(true, amplitudeDb, phaseErrorDeg);
        var corrected = new float[size];
        analyzer.Compute(raw, corrected, iqImbalance: correction);

        var signalBin = size / 2 + (int)Math.Round(toneHz / (sampleRate / size));
        var imageBin = size / 2 - (int)Math.Round(toneHz / (sampleRate / size));
        Assert.InRange(uncorrected[signalBin], -10f, 0f);
        Assert.True(uncorrected[imageBin] > -35f);
        Assert.True(corrected[imageBin] < uncorrected[imageBin] - 25f);
        Assert.InRange(corrected[signalBin], -10f, 0f);
    }

    [Fact]
    public void Demodulator_Am_SuppressesImbalanceEnvelopeRipple()
    {
        const double rate = 2_048_000.0;
        const double toneHz = 1000.0;
        const int samples = 131_072;
        const double amplitudeScale = 0.8;
        const double phaseErrorDeg = 5.0;
        var raw = new byte[samples * 2];
        for (var n = 0; n < samples; n++)
        {
            var phase = TwoPi * toneHz * n / rate;
            raw[n * 2] = ToByte(0.6 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.6 * amplitudeScale * Math.Sin(phase + phaseErrorDeg * Math.PI / 180.0));
        }

        var uncorrected = RunAm(raw, rate, IqImbalanceCorrection.None);
        var amplitudeDb = 20.0 * Math.Log10(1.0 / amplitudeScale);
        var corrected = RunAm(raw, rate, IqImbalancePolicy.Resolve(true, amplitudeDb, phaseErrorDeg));

        var uncorrectedRms = Rms(uncorrected.AsSpan(500));
        var correctedRms = Rms(corrected.AsSpan(500));
        Assert.True(uncorrectedRms > 0.01, $"Expected image ripple, got RMS {uncorrectedRms:F5}");
        Assert.True(correctedRms < uncorrectedRms * 0.25, $"Corrected RMS {correctedRms:F5} not below 25% of {uncorrectedRms:F5}");
    }

    private static float[] RunAm(byte[] rawIq, double rate, IqImbalanceCorrection correction)
    {
        var demod = new Demodulator(rate, DemodMode.AM, 10000.0);
        var audioL = new float[8192];
        var audioR = new float[8192];
        var output = new List<float>();
        var totalSamples = rawIq.Length / 2;
        const int blockSamples = 16384;
        for (var offset = 0; offset < totalSamples; offset += blockSamples)
        {
            var count = Math.Min(blockSamples, totalSamples - offset);
            var frames = demod.Process(
                rawIq.AsSpan(offset * 2, count * 2),
                0.0,
                audioL,
                audioR,
                out _,
                out _,
                false,
                true,
                default,
                correction);
            for (var i = 0; i < frames; i++) output.Add(audioL[i]);
        }

        return output.ToArray();
    }

    private static double Rms(ReadOnlySpan<float> samples)
    {
        double sum = 0;
        foreach (var sample in samples) sum += sample * sample;
        return Math.Sqrt(sum / Math.Max(1, samples.Length));
    }

    private static byte ToByte(double value) =>
        (byte)Math.Clamp((int)Math.Round(127.5 + value * 127.5), 0, 255);
}
