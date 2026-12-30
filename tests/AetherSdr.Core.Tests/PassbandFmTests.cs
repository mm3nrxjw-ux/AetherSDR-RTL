using AetherSdr.Core.Dsp;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class PassbandFmTests
{
    private const double TwoPi = 2.0 * Math.PI;
    private const double AudioRate = 48000.0;

    [Fact]
    public void SsbPassbandPolicy_NormalizesAndEnforcesMinimumWidth()
    {
        var defaults = SsbPassbandPolicy.Normalize(double.NaN, double.NaN);
        Assert.Equal(300.0, defaults.LowCutHz);
        Assert.Equal(2700.0, defaults.HighCutHz);

        var low = SsbPassbandPolicy.Normalize(10, 9000);
        Assert.Equal(50.0, low.LowCutHz);
        Assert.Equal(6000.0, low.HighCutHz);

        var tooNarrow = SsbPassbandPolicy.Normalize(900, 950);
        Assert.Equal(750.0, tooNarrow.LowCutHz);
        Assert.Equal(950.0, tooNarrow.HighCutHz);
        Assert.Equal(200.0, tooNarrow.HighCutHz - tooNarrow.LowCutHz);

        var lowAboveHigh = SsbPassbandPolicy.Normalize(1000, 500);
        Assert.Equal(300.0, lowAboveHigh.LowCutHz);
        Assert.Equal(500.0, lowAboveHigh.HighCutHz);

        Assert.Equal(2400.0, SsbPassbandPolicy.WidthHz(300, 2700));
        Assert.Equal(1500.0, SsbPassbandPolicy.CenterHz(300, 2700));
    }

    [Fact]
    public void FmIfBandwidthPolicy_ProvidesModePresets()
    {
        Assert.True(FmIfBandwidthPolicy.Supports(DemodMode.WFM));
        Assert.True(FmIfBandwidthPolicy.Supports(DemodMode.NFM));
        Assert.False(FmIfBandwidthPolicy.Supports(DemodMode.AM));
        Assert.Equal(8, FmIfBandwidthPolicy.PresetsFor(DemodMode.WFM).Count);
        Assert.Equal(8, FmIfBandwidthPolicy.PresetsFor(DemodMode.NFM).Count);
        Assert.True(FmIfBandwidthPolicy.TryMatchPreset(DemodMode.NFM, 12_500, out var matched));
        Assert.Equal(12_500, matched);
        Assert.False(FmIfBandwidthPolicy.TryMatchPreset(DemodMode.NFM, 11_000, out _));
        Assert.Equal(10_000, FmIfBandwidthPolicy.NearestPreset(DemodMode.NFM, 11_000));
        Assert.Equal(180_000, FmIfBandwidthPolicy.NearestPreset(DemodMode.WFM, 190_000));
        Assert.Equal(200_000, FmIfBandwidthPolicy.NearestPreset(DemodMode.WFM, 195_000));
        Assert.Equal("12.5 kHz", FmIfBandwidthPolicy.FormatPreset(12_500));
    }

    [Fact]
    public void Settings_RoundTripSsbPassbandAndFmNoiseReduction()
    {
        var settings = new AppSettings
        {
            SsbLowCutHz = 450,
            SsbHighCutHz = 2200,
            FmNoiseReductionPercent = 55,
        };

        var ini = IniSettings.Write(settings);
        Assert.Contains("SsbLowCutHz=450", ini);
        Assert.Contains("SsbHighCutHz=2200", ini);
        Assert.Contains("FmNoiseReductionPercent=55", ini);
        var fromIni = IniSettings.Parse(ini);
        Assert.Equal(450, fromIni.SsbLowCutHz);
        Assert.Equal(2200, fromIni.SsbHighCutHz);
        Assert.Equal(55, fromIni.FmNoiseReductionPercent);

        var fromJson = SettingsStore.FromJson(SettingsStore.ToJson(settings));
        Assert.Equal(450, fromJson.SsbLowCutHz);
        Assert.Equal(2200, fromJson.SsbHighCutHz);
        Assert.Equal(55, fromJson.FmNoiseReductionPercent);
    }

    [Fact]
    public void Demodulator_SsbPassband_UsbPreservesAudioFrequencyAndRejectsOutOfBand()
    {
        const double rate = 2_048_000.0;
        var pass = DemodulatorWithTone(rate, DemodMode.USB, 2000.0, 300.0, 2700.0);
        var steady = pass.Skip(48000 / 4).ToArray();
        Assert.True(Rms(steady) > 0.05, $"USB 2 kHz tone RMS too low: {Rms(steady):F4}");
        Assert.True(ToneMagnitude(steady, 2000.0, AudioRate) > 0.1, "USB 2 kHz tone not recovered at 2 kHz.");
        Assert.True(ToneMagnitude(steady, 500.0, AudioRate) < 0.03, "USB passband folded the tone to 500 Hz.");

        var lowOut = DemodulatorWithTone(rate, DemodMode.USB, 150.0, 300.0, 2700.0);
        var lowSteady = lowOut.Skip(48000 / 4).ToArray();
        Assert.True(Rms(lowSteady) < 0.03, $"USB below low cut leaked: RMS={Rms(lowSteady):F4}");

        var highOut = DemodulatorWithTone(rate, DemodMode.USB, 3500.0, 300.0, 2700.0);
        var highSteady = highOut.Skip(48000 / 4).ToArray();
        Assert.True(Rms(highSteady) < 0.03, $"USB above high cut leaked: RMS={Rms(highSteady):F4}");
    }

    [Fact]
    public void Demodulator_SsbPassband_LsbPreservesAudioFrequencyAndRejectsOppositeSideband()
    {
        const double rate = 2_048_000.0;
        var pass = DemodulatorWithTone(rate, DemodMode.LSB, -1200.0, 300.0, 2700.0);
        var steady = pass.Skip(48000 / 4).ToArray();
        Assert.True(Rms(steady) > 0.05, $"LSB 1.2 kHz tone RMS too low: {Rms(steady):F4}");
        Assert.True(ToneMagnitude(steady, 1200.0, AudioRate) > 0.1, "LSB 1.2 kHz tone not recovered.");

        var opposite = DemodulatorWithTone(rate, DemodMode.LSB, 1200.0, 300.0, 2700.0);
        var oppositeSteady = opposite.Skip(48000 / 4).ToArray();
        Assert.True(Rms(oppositeSteady) < 0.03, $"LSB opposite sideband leaked: RMS={Rms(oppositeSteady):F4}");
    }

    [Fact]
    public void Demodulator_SsbPassband_IndependentLowAndHighCuts()
    {
        const double rate = 2_048_000.0;

        var inBand = DemodulatorWithTone(rate, DemodMode.USB, 900.0, 600.0, 1800.0);
        var inSteady = inBand.Skip(48000 / 4).ToArray();
        Assert.True(ToneMagnitude(inSteady, 900.0, AudioRate) > 0.1, "In-band tone not recovered with custom cuts.");

        var belowLow = DemodulatorWithTone(rate, DemodMode.USB, 300.0, 600.0, 1800.0);
        var belowSteady = belowLow.Skip(48000 / 4).ToArray();
        Assert.True(Rms(belowSteady) < 0.03, $"Tone below custom low cut leaked: RMS={Rms(belowSteady):F4}");

        var aboveHigh = DemodulatorWithTone(rate, DemodMode.USB, 2600.0, 600.0, 1800.0);
        var aboveSteady = aboveHigh.Skip(48000 / 4).ToArray();
        Assert.True(Rms(aboveSteady) < 0.03, $"Tone above custom high cut leaked: RMS={Rms(aboveSteady):F4}");
    }

    [Fact]
    public void FmNoiseReduction_BypassesAtZero()
    {
        var nr = new FmNoiseReduction();
        nr.Configure(0.0);
        var left = new float[4800];
        var right = new float[4800];
        for (var i = 0; i < left.Length; i++)
        {
            var value = (float)(0.4 * Math.Sin(TwoPi * 1000.0 * i / AudioRate) + 0.2 * Math.Sin(TwoPi * 8000.0 * i / AudioRate));
            left[i] = value;
            right[i] = -value;
        }

        var expectedLeft = left.ToArray();
        var expectedRight = right.ToArray();
        nr.Process(left, right, left.Length);
        Assert.Equal(expectedLeft, left);
        Assert.Equal(expectedRight, right);
    }

    [Fact]
    public void FmNoiseReduction_HighCutAttenuatesHighFrequencyAudio()
    {
        var nr = new FmNoiseReduction();
        nr.Configure(1.0);
        var left = BuildTone(1000.0, 0.4, 24000);
        var right = BuildTone(8000.0, 0.4, 24000);
        nr.Process(left, right, left.Length);
        var steadyLeft = left.Skip(4800).ToArray();
        var steadyRight = right.Skip(4800).ToArray();

        Assert.True(ToneMagnitude(steadyLeft, 1000.0, AudioRate) > 0.3, "Low audio tone was over-attenuated.");
        Assert.True(ToneMagnitude(steadyRight, 8000.0, AudioRate) < 0.05,
            $"High-frequency tone was not attenuated: {ToneMagnitude(steadyRight, 8000.0, AudioRate):F4}");
    }

    [Fact]
    public void FmNoiseReduction_BlanksImpulses()
    {
        var clean = new float[12000];
        var noisy = new float[12000];
        for (var i = 0; i < clean.Length; i++)
        {
            clean[i] = 0.0f;
        }

        for (var i = 2400; i < noisy.Length; i += 2400)
        {
            noisy[i] = 0.9f;
        }

        var bypass = (float[])noisy.Clone();
        var nr = new FmNoiseReduction();
        nr.Configure(1.0);
        nr.Process(noisy, noisy, noisy.Length);
        var peakBypass = bypass.Max(Math.Abs);
        var peakNr = noisy.Skip(4800).Max(Math.Abs);
        Assert.True(peakNr < peakBypass * 0.5f, $"Impulses not blanked enough: bypass={peakBypass:F3}, nr={peakNr:F3}");
        Assert.True(clean.Max(Math.Abs) == 0f);
    }

    private static float[] DemodulatorWithTone(double rate, DemodMode mode, double offsetHz, double lowCutHz, double highCutHz)
    {
        const double seconds = 0.8;
        var samples = (int)(rate * seconds);
        var raw = new byte[samples * 2];
        for (var n = 0; n < samples; n++)
        {
            var phase = TwoPi * offsetHz * n / rate;
            raw[n * 2] = ToByte(0.8 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.8 * Math.Sin(phase));
        }

        var demod = new Demodulator(
            rate,
            mode,
            highCutHz - lowCutHz,
            32768,
            1500.0,
            FmDeEmphasisMode.Us50,
            CwPolicy.DefaultPitchHz,
            lowCutHz,
            highCutHz);
        return RunDemodulator(demod, raw, 16384);
    }

    private static float[] RunDemodulator(Demodulator demod, byte[] rawIq, int blockSamples)
    {
        var output = new List<float>();
        var audioL = new float[8192];
        var audioR = new float[8192];
        var totalSamples = rawIq.Length / 2;
        for (var offset = 0; offset < totalSamples; offset += blockSamples)
        {
            var count = Math.Min(blockSamples, totalSamples - offset);
            var frames = demod.Process(rawIq.AsSpan(offset * 2, count * 2), 0.0, audioL, audioR, out _, out _);
            for (var i = 0; i < frames; i++)
            {
                output.Add(audioL[i]);
            }
        }

        return output.ToArray();
    }

    private static float[] BuildTone(double frequencyHz, double amplitude, int samples)
    {
        var result = new float[samples];
        for (var i = 0; i < samples; i++)
        {
            result[i] = (float)(amplitude * Math.Sin(TwoPi * frequencyHz * i / AudioRate));
        }

        return result;
    }

    private static byte ToByte(double value)
    {
        var clamped = Math.Clamp(value, -1.0, 1.0);
        return (byte)Math.Clamp((int)Math.Round(127.5 + clamped * 127.5), 0, 255);
    }

    private static double Rms(ReadOnlySpan<float> samples)
    {
        double sum = 0;
        foreach (var sample in samples) sum += sample * sample;
        return Math.Sqrt(sum / Math.Max(1, samples.Length));
    }

    private static double ToneMagnitude(ReadOnlySpan<float> samples, double frequencyHz, double sampleRate)
    {
        var n = samples.Length;
        if (n < 16) return 0;
        double re = 0, im = 0, windowSum = 0;
        for (var i = 0; i < n; i++)
        {
            var window = 0.5 - 0.5 * Math.Cos(TwoPi * i / (n - 1));
            var angle = TwoPi * frequencyHz * i / sampleRate;
            re += samples[i] * window * Math.Cos(angle);
            im -= samples[i] * window * Math.Sin(angle);
            windowSum += window;
        }

        return 2.0 * Math.Sqrt(re * re + im * im) / windowSum;
    }
}
