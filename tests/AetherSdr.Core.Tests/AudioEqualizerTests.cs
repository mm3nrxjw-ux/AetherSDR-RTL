using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class AudioEqualizerTests
{
    [Fact]
    public void Policy_NormalizesAndFormats()
    {
        Assert.Equal(10, AudioEqualizerPolicy.BandCount);
        Assert.Equal(31.0, AudioEqualizerPolicy.BandFrequenciesHz[0]);
        Assert.Equal(1000.0, AudioEqualizerPolicy.BandFrequenciesHz[5]);
        Assert.Equal(16000.0, AudioEqualizerPolicy.BandFrequenciesHz[9]);
        Assert.Equal(-12.0, AudioEqualizerPolicy.NormalizeGain(-20));
        Assert.Equal(12.0, AudioEqualizerPolicy.NormalizeGain(20));
        Assert.Equal(0.0, AudioEqualizerPolicy.NormalizeGain(double.NaN));
        Assert.Equal(0.0, AudioEqualizerPolicy.NormalizeGain(double.PositiveInfinity));
        Assert.Equal("31", AudioEqualizerPolicy.BandLabel(0));
        Assert.Equal("16k", AudioEqualizerPolicy.BandLabel(9));
        Assert.Equal("1 kHz", AudioEqualizerPolicy.BandFrequencyLabel(5));
        Assert.Equal("+3.0", AudioEqualizerPolicy.FormatGainValue(3));
        Assert.Equal("-2.5", AudioEqualizerPolicy.FormatGainValue(-2.5));
        Assert.Equal("0.0", AudioEqualizerPolicy.FormatGainValue(0));
        Assert.Equal("+3.0 dB", AudioEqualizerPolicy.FormatBandGain(3));
        Assert.Equal("Off", AudioEqualizerPolicy.FormatSummary(false, AudioEqualizerPolicy.CreateFlatGains()));
        Assert.Equal("Flat", AudioEqualizerPolicy.FormatSummary(true, AudioEqualizerPolicy.CreateFlatGains()));
        Assert.Equal("Custom", AudioEqualizerPolicy.FormatSummary(true, new[] { 3.0 }));
        Assert.Equal("10-band graphic EQ off", AudioEqualizerPolicy.FormatHint(false, new[] { 3.0 }));
        Assert.Equal("10-band graphic EQ · flat response", AudioEqualizerPolicy.FormatHint(true, AudioEqualizerPolicy.CreateFlatGains()));
        Assert.Equal("10-band graphic EQ · 2 bands adjusted", AudioEqualizerPolicy.FormatHint(true, new[] { 3.0, -2.0 }));
        Assert.Equal("10-band graphic EQ · 1 band adjusted", AudioEqualizerPolicy.FormatHint(true, new[] { 3.0 }));
        Assert.Equal("Off", AudioEqualizerPolicy.FormatDiagnostics(false, new[] { 3.0 }));
        Assert.Equal("Flat (all bands 0.0 dB)", AudioEqualizerPolicy.FormatDiagnostics(true, AudioEqualizerPolicy.CreateFlatGains()));
        Assert.Equal("On · 31 Hz +3.0 dB · 1 kHz -2.5 dB", AudioEqualizerPolicy.FormatDiagnostics(true, new[] { 3.0, 0, 0, 0, 0, -2.5 }));
    }

    [Fact]
    public void Policy_ParsesAndFormatsGains()
    {
        var gains = new[] { 3.0, -2.5, 0, 6.0, 0, -1.5, 0, 0, 4.0, 0 };
        var text = AudioEqualizerPolicy.FormatGains(gains);
        Assert.Equal("3,-2.5,0,6,0,-1.5,0,0,4,0", text);
        Assert.Equal(gains, AudioEqualizerPolicy.ParseGains(text));
        Assert.Equal(new[] { 1.0, -1.0, 0, 0, 0, 0, 0, 0, 0, 0 }, AudioEqualizerPolicy.ParseGains("1;-1;bad"));
        Assert.Equal(AudioEqualizerPolicy.CreateFlatGains(), AudioEqualizerPolicy.ParseGains(null));
        Assert.Equal(5, AudioEqualizerPolicy.CountAdjusted(gains));
        Assert.False(AudioEqualizerPolicy.IsFlat(gains));
        Assert.True(AudioEqualizerPolicy.IsFlat(AudioEqualizerPolicy.CreateFlatGains()));
        Assert.Equal(12.0, AudioEqualizerPolicy.NormalizeGains(new[] { 99.0 })[0]);
        Assert.Equal(0.0, AudioEqualizerPolicy.NormalizeGains(new[] { 99.0 })[9]);
    }

    [Fact]
    public void DisabledOrFlatLeavesAudioUnchanged()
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
        var gains = new[] { 6.0, -3.0, 2.0, 0, 0, 4.0, 0, -2.0, 1.0, 3.0 };
        var equalizer = new AudioEqualizer();
        equalizer.Configure(false, gains);
        equalizer.Process(left, right, frames);
        Assert.Equal(expectedLeft, left);
        Assert.Equal(expectedRight, right);
        Assert.False(equalizer.IsActive);

        equalizer.Configure(true, AudioEqualizerPolicy.CreateFlatGains());
        equalizer.Process(left, right, frames);
        Assert.Equal(expectedLeft, left);
        Assert.Equal(expectedRight, right);
        Assert.False(equalizer.IsActive);
    }

    [Theory]
    [InlineData(0, 31.0)]
    [InlineData(5, 1000.0)]
    [InlineData(9, 16000.0)]
    public void PeakingBandBoostsAndCutsAtCenterFrequency(int band, double frequencyHz)
    {
        var boost = MeasureGain(band, frequencyHz, 12.0);
        Assert.InRange(boost, 3.4, 4.4);
        var cut = MeasureGain(band, frequencyHz, -12.0);
        Assert.InRange(cut, 0.21, 0.30);
    }

    [Fact]
    public void AdjacentBandsAreLessAffectedThanCenter()
    {
        var center = MeasureGain(5, 1000.0, 12.0);
        var halfOctave = MeasureGain(5, 500.0, 12.0);
        var far = MeasureGain(5, 100.0, 12.0);
        Assert.True(center > halfOctave, $"center {center} vs 500 Hz {halfOctave}");
        Assert.True(halfOctave > 1.1f, $"500 Hz gain {halfOctave}");
        Assert.InRange(far, 0.85f, 1.15f);
    }

    [Fact]
    public void MultipleBandsAndStereoChannelsProcessIndependently()
    {
        const int frames = 48000;
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            left[i] = 0.2f * MathF.Sin(2f * MathF.PI * 125f * i / 48000f);
            right[i] = 0.2f * MathF.Sin(2f * MathF.PI * 1000f * i / 48000f);
        }

        var inputLeft = Rms(left, 0, frames);
        var inputRight = Rms(right, 0, frames);
        var gains = AudioEqualizerPolicy.CreateFlatGains();
        gains[2] = 6.0;
        gains[5] = -12.0;
        var equalizer = new AudioEqualizer();
        equalizer.Configure(true, gains);
        equalizer.Process(left, right, frames);

        var leftRatio = Rms(left, 24000, 24000) / inputLeft;
        var rightRatio = Rms(right, 24000, 24000) / inputRight;
        Assert.InRange(leftRatio, 1.6f, 2.4f);
        Assert.InRange(rightRatio, 0.21f, 0.30f);
    }

    [Fact]
    public void ResetClearsFilterState()
    {
        const int frames = 2048;
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            left[i] = 0.5f * MathF.Sin(2f * MathF.PI * 1000f * i / 48000f);
            right[i] = left[i];
        }

        var gains = AudioEqualizerPolicy.CreateFlatGains();
        gains[5] = 12.0;
        var equalizer = new AudioEqualizer();
        equalizer.Configure(true, gains);
        equalizer.Process(left, right, frames);
        equalizer.Reset();

        var silenceLeft = new float[64];
        var silenceRight = new float[64];
        equalizer.Process(silenceLeft, silenceRight, 64);
        Assert.All(silenceLeft, sample => Assert.Equal(0f, sample));
        Assert.All(silenceRight, sample => Assert.Equal(0f, sample));
    }

    [Fact]
    public void DisablingBypassesAndReenableStartsClean()
    {
        const int frames = 256;
        var gains = AudioEqualizerPolicy.CreateFlatGains();
        gains[5] = 9.0;
        var equalizer = new AudioEqualizer();
        equalizer.Configure(true, gains);
        var warmLeft = new float[frames];
        var warmRight = new float[frames];
        Array.Fill(warmLeft, 0.4f);
        Array.Fill(warmRight, -0.4f);
        equalizer.Process(warmLeft, warmRight, frames);

        equalizer.Configure(false, gains);
        var bypassLeft = new float[frames];
        var bypassRight = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            bypassLeft[i] = 0.1f * MathF.Sin(2f * MathF.PI * 1000f * i / 48000f);
            bypassRight[i] = bypassLeft[i];
        }

        var expectedLeft = (float[])bypassLeft.Clone();
        var expectedRight = (float[])bypassRight.Clone();
        equalizer.Process(bypassLeft, bypassRight, frames);
        Assert.Equal(expectedLeft, bypassLeft);
        Assert.Equal(expectedRight, bypassRight);

        equalizer.Configure(true, gains);
        var silenceLeft = new float[64];
        var silenceRight = new float[64];
        equalizer.Process(silenceLeft, silenceRight, 64);
        Assert.All(silenceLeft, sample => Assert.Equal(0f, sample));
        Assert.All(silenceRight, sample => Assert.Equal(0f, sample));
    }

    [Fact]
    public void WhiteNoiseWithExtremeBandsRemainsFinite()
    {
        const int frames = 24000;
        var random = new Random(1357);
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            left[i] = (float)(random.NextDouble() * 2.0 - 1.0) * 0.1f;
            right[i] = (float)(random.NextDouble() * 2.0 - 1.0) * 0.1f;
        }

        var gains = new[] { 12.0, -12.0, 12.0, -12.0, 12.0, -12.0, 12.0, -12.0, 12.0, -12.0 };
        var equalizer = new AudioEqualizer();
        equalizer.Configure(true, gains);
        equalizer.Process(left, right, frames);
        Assert.All(left, sample => Assert.True(float.IsFinite(sample)));
        Assert.All(right, sample => Assert.True(float.IsFinite(sample)));
    }

    private static float MeasureGain(int band, double frequencyHz, double gainDb)
    {
        const int frames = 96000;
        const int settle = 48000;
        const int measure = 48000;
        var left = new float[frames];
        var right = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            var sample = (float)(0.2 * Math.Sin(2.0 * Math.PI * frequencyHz * i / 48000.0));
            left[i] = sample;
            right[i] = sample;
        }

        var inputRms = Rms(left, 0, measure);
        var gains = AudioEqualizerPolicy.CreateFlatGains();
        gains[band] = gainDb;
        var equalizer = new AudioEqualizer();
        equalizer.Configure(true, gains);
        equalizer.Process(left, right, frames);
        var outputRms = Rms(left, settle, measure);
        return outputRms / inputRms;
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
