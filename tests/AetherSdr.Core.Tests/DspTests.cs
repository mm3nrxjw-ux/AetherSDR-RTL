using AetherSdr.Core.Dsp;
using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Tests;

public class DspTests
{
    private const double TwoPi = 2.0 * Math.PI;

    [Fact]
    public void SpectrumAnalyzer_FullScaleTone_ReadsNearZeroDbfsAtCorrectBin()
    {
        const int size = 4096;
        const double sampleRate = 2_048_000.0;
        const double toneHz = 100_000.0;
        var raw = new byte[size * 2];
        for (var n = 0; n < size; n++)
        {
            var phase = TwoPi * toneHz * n / sampleRate;
            raw[n * 2] = ToByte(0.9 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.9 * Math.Sin(phase));
        }

        var analyzer = new SpectrumAnalyzer(size);
        var spectrum = new float[size];
        analyzer.Compute(raw, spectrum);

        var expectedBin = size / 2 + (int)Math.Round(toneHz / (sampleRate / size));
        var peakBin = 0;
        for (var i = 1; i < size; i++)
        {
            if (spectrum[i] > spectrum[peakBin]) peakBin = i;
        }

        Assert.Equal(expectedBin, peakBin);
        Assert.InRange(spectrum[peakBin], -2.5f, 0.5f);
        Assert.True(spectrum[100] < -50f);
    }

    [Fact]
    public void SpectrumAnalyzer_SwapIq_MirrorsTone()
    {
        const int size = 4096;
        const double sampleRate = 2_048_000.0;
        const double toneHz = 100_000.0;
        var raw = new byte[size * 2];
        for (var n = 0; n < size; n++)
        {
            var phase = TwoPi * toneHz * n / sampleRate;
            raw[n * 2] = ToByte(0.9 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.9 * Math.Sin(phase));
        }

        var analyzer = new SpectrumAnalyzer(size);
        var spectrum = new float[size];
        analyzer.Compute(raw, spectrum, swapIq: true);

        var expectedBin = size / 2 - (int)Math.Round(toneHz / (sampleRate / size));
        var peakBin = 0;
        for (var i = 1; i < size; i++)
        {
            if (spectrum[i] > spectrum[peakBin]) peakBin = i;
        }

        Assert.Equal(expectedBin, peakBin);
        Assert.InRange(spectrum[peakBin], -2.5f, 0.5f);
    }

    [Fact]
    public void DcOffsetCorrector_AutoTracksBias()
    {
        const int size = 16384;
        const double rate = 2_048_000.0;
        const double toneHz = 10_000.0;
        var raw = new byte[size * 2];
        for (var n = 0; n < size; n++)
        {
            var phase = TwoPi * toneHz * n / rate;
            raw[n * 2] = ToByte(0.5 * Math.Cos(phase) + 15.0 / 127.5);
            raw[n * 2 + 1] = ToByte(0.5 * Math.Sin(phase) - 10.0 / 127.5);
        }

        var corrector = new DcOffsetCorrector();
        for (var i = 0; i < 5; i++) corrector.Update(raw, DcOffsetMode.Auto, 0, 0);

        Assert.True(corrector.HasEstimate);
        Assert.InRange(corrector.Current.IOffset, 14.5, 15.5);
        Assert.InRange(corrector.Current.QOffset, -10.5, -9.5);
    }

    [Fact]
    public void DcOffsetCorrector_OffAndManualModes()
    {
        var corrector = new DcOffsetCorrector();
        var off = corrector.Update(Array.Empty<byte>(), DcOffsetMode.Off, 12, -8);
        Assert.Equal(DcOffsetCorrection.None, off);

        var manual = corrector.Update(Array.Empty<byte>(), DcOffsetMode.Manual, 12.5, -7.25);
        Assert.Equal(12.5, manual.IOffset);
        Assert.Equal(-7.25, manual.QOffset);

        var clamped = corrector.Update(Array.Empty<byte>(), DcOffsetMode.Manual, 80, -80);
        Assert.Equal(DcOffsetPolicy.MaxManualOffset, clamped.IOffset);
        Assert.Equal(DcOffsetPolicy.MinManualOffset, clamped.QOffset);

        Assert.Equal(0.0, DcOffsetPolicy.NormalizeManualOffset(double.NaN));
        Assert.Equal(0.0, DcOffsetPolicy.NormalizeManualOffset(double.PositiveInfinity));
        Assert.Equal(-50.0, DcOffsetPolicy.NormalizeManualOffset(-100.0));
    }

    [Fact]
    public void SpectrumAnalyzer_ManualDcOffset_RemovesDcSpike()
    {
        const int size = 4096;
        const double sampleRate = 2_048_000.0;
        const double toneHz = 100_000.0;
        var raw = new byte[size * 2];
        for (var n = 0; n < size; n++)
        {
            var phase = TwoPi * toneHz * n / sampleRate;
            raw[n * 2] = ToByte(0.6 * Math.Cos(phase) + 20.4 / 127.5);
            raw[n * 2 + 1] = ToByte(0.6 * Math.Sin(phase) - 15.3 / 127.5);
        }

        var analyzer = new SpectrumAnalyzer(size);
        var uncorrected = new float[size];
        analyzer.Compute(raw, uncorrected);
        var corrected = new float[size];
        analyzer.Compute(raw, corrected, dcOffset: new DcOffsetCorrection(20.4, -15.3));

        var expectedBin = size / 2 + (int)Math.Round(toneHz / (sampleRate / size));
        Assert.True(uncorrected[size / 2] > -25f, $"Uncorrected DC bin too low: {uncorrected[size / 2]:F1}");
        Assert.True(corrected[size / 2] < -55f, $"Corrected DC bin still high: {corrected[size / 2]:F1}");
        Assert.InRange(corrected[expectedBin], -6.5f, -2.5f);
    }

    [Fact]
    public void SpectrumAnalyzer_AutoDcOffset_RemovesDcSpike()
    {
        const int size = 4096;
        const double sampleRate = 2_048_000.0;
        const double toneHz = 100_000.0;
        var raw = new byte[size * 2];
        for (var n = 0; n < size; n++)
        {
            var phase = TwoPi * toneHz * n / sampleRate;
            raw[n * 2] = ToByte(0.6 * Math.Cos(phase) + 18.0 / 127.5);
            raw[n * 2 + 1] = ToByte(0.6 * Math.Sin(phase) - 12.0 / 127.5);
        }

        var corrector = new DcOffsetCorrector();
        var correction = corrector.Update(raw, DcOffsetMode.Auto, 0, 0);
        var analyzer = new SpectrumAnalyzer(size);
        var spectrum = new float[size];
        analyzer.Compute(raw, spectrum, dcOffset: correction);

        Assert.True(spectrum[size / 2] < -55f, $"Auto-corrected DC bin still high: {spectrum[size / 2]:F1}");
    }

    [Fact]
    public void SpectrumAnalyzer_SwapIq_AppliesPhysicalDcOffsets()
    {
        const int size = 4096;
        const double sampleRate = 2_048_000.0;
        const double toneHz = 100_000.0;
        var raw = new byte[size * 2];
        for (var n = 0; n < size; n++)
        {
            var phase = TwoPi * toneHz * n / sampleRate;
            raw[n * 2] = ToByte(0.6 * Math.Cos(phase) + 20.4 / 127.5);
            raw[n * 2 + 1] = ToByte(0.6 * Math.Sin(phase) - 15.3 / 127.5);
        }

        var analyzer = new SpectrumAnalyzer(size);
        var spectrum = new float[size];
        analyzer.Compute(raw, spectrum, swapIq: true, dcOffset: new DcOffsetCorrection(20.4, -15.3));

        Assert.True(spectrum[size / 2] < -55f, $"Swapped corrected DC bin still high: {spectrum[size / 2]:F1}");
    }

    [Fact]
    public void Demodulator_ManualDcOffset_RemovesBiasPower()
    {
        const double rate = 2_048_000.0;
        const double toneHz = 1000.0;
        const double seconds = 0.5;
        const double biasI = 38.25;
        const double biasQ = -25.5;
        var samples = (int)(rate * seconds);
        var cleanRaw = new byte[samples * 2];
        var biasedRaw = new byte[samples * 2];
        for (var n = 0; n < samples; n++)
        {
            var t = n / rate;
            var envelope = 0.4 * (1.0 + 0.5 * Math.Cos(TwoPi * toneHz * t));
            cleanRaw[n * 2] = ToByte(envelope);
            cleanRaw[n * 2 + 1] = ToByte(0.0);
            biasedRaw[n * 2] = ToByte(envelope + biasI / 127.5);
            biasedRaw[n * 2 + 1] = ToByte(biasQ / 127.5);
        }

        var clean = RunDemodulator(new Demodulator(rate, DemodMode.AM, 10000.0), cleanRaw, 16384);
        var uncorrected = RunDemodulator(new Demodulator(rate, DemodMode.AM, 10000.0), biasedRaw, 16384);
        var corrected = RunDemodulator(new Demodulator(rate, DemodMode.AM, 10000.0), biasedRaw, 16384, dcOffset: new DcOffsetCorrection(biasI, biasQ));

        Assert.True(uncorrected.SignalDbfs > clean.SignalDbfs + 1.5, $"Bias did not raise signal power: clean={clean.SignalDbfs:F2} biased={uncorrected.SignalDbfs:F2}");
        Assert.InRange(corrected.SignalDbfs, clean.SignalDbfs - 0.25, clean.SignalDbfs + 0.25);
    }

    [Fact]
    public void SsbOffsetEstimator_UsbTone_FindsOffset()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        var spectrum = BuildSpectrum(size, rate, -100f, (2000.0, -20f));

        var ok = SsbOffsetEstimator.TryEstimate(spectrum, rate, 0, DemodMode.USB, 2400, out var offset);

        Assert.True(ok);
        Assert.InRange(offset, 1900, 2100);
    }

    [Fact]
    public void SsbOffsetEstimator_LsbTone_FindsOffset()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        var spectrum = BuildSpectrum(size, rate, -100f, (-3000.0, -20f));

        var ok = SsbOffsetEstimator.TryEstimate(spectrum, rate, 0, DemodMode.LSB, 2400, out var offset);

        Assert.True(ok);
        Assert.InRange(offset, 2900, 3100);
    }

    [Fact]
    public void SsbOffsetEstimator_AccountsForVfoOffset()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        var spectrum = BuildSpectrum(size, rate, -100f, (102_500.0, -20f));

        var ok = SsbOffsetEstimator.TryEstimate(spectrum, rate, 100_000.0, DemodMode.USB, 2400, out var offset);

        Assert.True(ok);
        Assert.InRange(offset, 2400, 2600);
    }

    [Fact]
    public void SsbOffsetEstimator_ClampsToHalfBandwidth()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        var spectrum = BuildSpectrum(size, rate, -100f, (800.0, -20f));

        var ok = SsbOffsetEstimator.TryEstimate(spectrum, rate, 0, DemodMode.USB, 2400, out var offset);

        Assert.True(ok);
        Assert.Equal(1200.0, offset, 3);
    }

    [Fact]
    public void SsbOffsetEstimator_MultiTone_ReturnsCentroid()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        var spectrum = BuildSpectrum(size, rate, -100f, (1200.0, -20f), (2000.0, -20f), (2800.0, -20f));

        var ok = SsbOffsetEstimator.TryEstimate(spectrum, rate, 0, DemodMode.USB, 2400, out var offset);

        Assert.True(ok);
        Assert.InRange(offset, 1900, 2100);
    }

    [Fact]
    public void SsbOffsetEstimator_FlatNoise_ReturnsFalse()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        var spectrum = BuildSpectrum(size, rate, -100f);

        var ok = SsbOffsetEstimator.TryEstimate(spectrum, rate, 0, DemodMode.USB, 2400, out _);

        Assert.False(ok);
    }

    [Fact]
    public void SsbOffsetEstimator_FromSpectrumAnalyzer_FindsUsbTone()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        const double toneHz = 2000.0;
        var raw = new byte[size * 2];
        for (var n = 0; n < size; n++)
        {
            var phase = TwoPi * toneHz * n / rate;
            raw[n * 2] = ToByte(0.8 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.8 * Math.Sin(phase));
        }

        var analyzer = new SpectrumAnalyzer(size);
        var spectrum = new float[size];
        analyzer.Compute(raw, spectrum);

        var ok = SsbOffsetEstimator.TryEstimate(spectrum, rate, 0, DemodMode.USB, 2400, out var offset);

        Assert.True(ok);
        Assert.InRange(offset, 1950, 2050);
    }

    [Fact]
    public void SsbOffsetEstimator_FromSpectrumAnalyzer_SwapIqFindsLsbTone()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        const double toneHz = 2000.0;
        var raw = new byte[size * 2];
        for (var n = 0; n < size; n++)
        {
            var phase = TwoPi * toneHz * n / rate;
            raw[n * 2] = ToByte(0.8 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.8 * Math.Sin(phase));
        }

        var analyzer = new SpectrumAnalyzer(size);
        var spectrum = new float[size];
        analyzer.Compute(raw, spectrum, swapIq: true);

        var ok = SsbOffsetEstimator.TryEstimate(spectrum, rate, 0, DemodMode.LSB, 2400, out var offset);

        Assert.True(ok);
        Assert.InRange(offset, 1950, 2050);
    }

    [Fact]
    public void ModeDetector_WidebandSignal_SelectsWfm()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        var spectrum = BuildWidebandSpectrum(size, rate, -100f, 90_000.0, -40f);

        var ok = ModeDetector.TryDetect(spectrum, rate, 0, out var mode, out var bandwidth);

        Assert.True(ok);
        Assert.Equal(DemodMode.WFM, mode);
        Assert.Equal(200_000.0, bandwidth);
    }

    [Fact]
    public void ModeDetector_AmCarrierWithSymmetricSidebands_SelectsAm()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        var spectrum = BuildSpectrum(
            size,
            rate,
            -100f,
            (0.0, -20f),
            (1000.0, -35f),
            (-1000.0, -35f),
            (2000.0, -35f),
            (-2000.0, -35f));

        var ok = ModeDetector.TryDetect(spectrum, rate, 0, out var mode, out var bandwidth);

        Assert.True(ok);
        Assert.Equal(DemodMode.AM, mode);
        Assert.Equal(10_000.0, bandwidth);
    }

    [Fact]
    public void ModeDetector_NfmSymmetricSidebands_SelectsNfm()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        var spectrum = BuildSpectrum(
            size,
            rate,
            -100f,
            (0.0, -50f),
            (1500.0, -40f),
            (-1500.0, -40f),
            (3000.0, -40f),
            (-3000.0, -40f),
            (4500.0, -40f),
            (-4500.0, -40f));

        var ok = ModeDetector.TryDetect(spectrum, rate, 0, out var mode, out var bandwidth);

        Assert.True(ok);
        Assert.Equal(DemodMode.NFM, mode);
        Assert.Equal(12_500.0, bandwidth);
    }

    [Fact]
    public void ModeDetector_UpperSidebandSignal_SelectsUsb()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        var spectrum = BuildSpectrum(size, rate, -100f, (1200.0, -30f), (2000.0, -30f), (2800.0, -30f));

        var ok = ModeDetector.TryDetect(spectrum, rate, 0, out var mode, out var bandwidth);

        Assert.True(ok);
        Assert.Equal(DemodMode.USB, mode);
        Assert.Equal(2_400.0, bandwidth);
    }

    [Fact]
    public void ModeDetector_LowerSidebandSignal_SelectsLsb()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        var spectrum = BuildSpectrum(size, rate, -100f, (-1200.0, -30f), (-2000.0, -30f), (-2800.0, -30f));

        var ok = ModeDetector.TryDetect(spectrum, rate, 0, out var mode, out var bandwidth);

        Assert.True(ok);
        Assert.Equal(DemodMode.LSB, mode);
        Assert.Equal(2_400.0, bandwidth);
    }

    [Fact]
    public void ModeDetector_AccountsForVfoOffset()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        var spectrum = BuildSpectrum(
            size,
            rate,
            -100f,
            (101_200.0, -30f),
            (102_000.0, -30f),
            (102_800.0, -30f));

        var ok = ModeDetector.TryDetect(spectrum, rate, 100_000.0, out var mode, out _);

        Assert.True(ok);
        Assert.Equal(DemodMode.USB, mode);
    }

    [Fact]
    public void ModeDetector_FlatNoise_ReturnsFalse()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        var spectrum = BuildSpectrum(size, rate, -100f);

        var ok = ModeDetector.TryDetect(spectrum, rate, 0, out _, out _);

        Assert.False(ok);
    }

    [Fact]
    public void PolyphaseDecimator_PassesInBandTone_AndRejectsOutOfBandTone()
    {
        const double inputRate = 2_048_000.0;
        const int decimation = 4;
        const double outputRate = inputRate / decimation;
        const int samples = 32768;

        var inBandI = new float[samples];
        var inBandQ = new float[samples];
        var outOfBandI = new float[samples];
        var outOfBandQ = new float[samples];
        for (var n = 0; n < samples; n++)
        {
            var inBandPhase = TwoPi * 50_000.0 * n / inputRate;
            inBandI[n] = (float)Math.Cos(inBandPhase);
            inBandQ[n] = (float)Math.Sin(inBandPhase);
            var outOfBandPhase = TwoPi * 400_000.0 * n / inputRate;
            outOfBandI[n] = (float)Math.Cos(outOfBandPhase);
            outOfBandQ[n] = (float)Math.Sin(outOfBandPhase);
        }

        var decimator = new PolyphaseDecimator(0.42 * outputRate, inputRate, decimation);
        var outputI = new float[samples / decimation + 8];
        var outputQ = new float[samples / decimation + 8];
        var count = decimator.Process(inBandI, inBandQ, outputI, outputQ);
        Assert.InRange(count, samples / decimation - 1, samples / decimation + 1);

        var skip = 64;
        var inBandRms = Rms(outputI.AsSpan(skip, count - skip), outputQ.AsSpan(skip, count - skip));
        Assert.InRange(inBandRms, 0.9, 1.1);

        decimator.Reset();
        count = decimator.Process(outOfBandI, outOfBandQ, outputI, outputQ);
        var outOfBandRms = Rms(outputI.AsSpan(skip, count - skip), outputQ.AsSpan(skip, count - skip));
        Assert.True(outOfBandRms < 0.01, $"Out-of-band tone leaked at RMS {outOfBandRms:F4}.");
    }

    [Fact]
    public void LinearResampler_64kTo48k_PreservesToneAndLength()
    {
        const double inputRate = 64_000.0;
        const double outputRate = 48_000.0;
        const double toneHz = 1000.0;
        const int inputSamples = 32_000;
        var input = new float[inputSamples];
        for (var n = 0; n < inputSamples; n++)
        {
            input[n] = (float)Math.Sin(TwoPi * toneHz * n / inputRate);
        }

        var resampler = new LinearResampler(inputRate, outputRate);
        var output = new List<float>();
        var buffer = new float[2048];
        for (var offset = 0; offset < inputSamples; offset += 1000)
        {
            var length = Math.Min(1000, inputSamples - offset);
            var count = resampler.Process(input.AsSpan(offset, length), buffer);
            output.AddRange(buffer.AsSpan(0, count).ToArray());
        }

        Assert.InRange(output.Count, 23_990, 24_010);
        var steady = output.Skip(4800).ToArray();
        var magnitude = ToneMagnitude(steady, toneHz, outputRate);
        Assert.InRange(magnitude, 0.85, 1.05);
        Assert.True(ToneMagnitude(steady, 3000.0, outputRate) < 0.05);
    }

    [Fact]
    public void Demodulator_AM_RecoversOneKhzTone()
    {
        const double rate = 2_048_000.0;
        const double toneHz = 1000.0;
        const double seconds = 0.6;
        var samples = (int)(rate * seconds);
        var raw = new byte[samples * 2];
        for (var n = 0; n < samples; n++)
        {
            var t = n / rate;
            var envelope = 0.7 * (1.0 + 0.5 * Math.Cos(TwoPi * toneHz * t));
            raw[n * 2] = ToByte(envelope);
            raw[n * 2 + 1] = ToByte(0.0);
        }

        var demod = new Demodulator(rate, DemodMode.AM, 10000.0);
        var result = RunDemodulator(demod, raw, 16384);
        var steady = result.Left.Skip(48000 / 4).ToArray();

        Assert.True(Rms(steady) > 0.05, $"AM audio RMS too low: {Rms(steady):F4}");
        var tone = ToneMagnitude(steady, toneHz, 48000.0);
        Assert.True(tone > 0.1, $"AM 1 kHz tone too weak: {tone:F4}");
        Assert.True(tone > 5.0 * ToneMagnitude(steady, 2200.0, 48000.0));
    }

    [Fact]
    public void Demodulator_NFM_RecoversOneKhzTone()
    {
        const double rate = 2_048_000.0;
        const double toneHz = 1000.0;
        const double seconds = 0.6;
        var samples = (int)(rate * seconds);
        var raw = new byte[samples * 2];
        var phase = 0.0;
        for (var n = 0; n < samples; n++)
        {
            var t = n / rate;
            var instantaneous = 5000.0 * Math.Cos(TwoPi * toneHz * t);
            phase += TwoPi * instantaneous / rate;
            raw[n * 2] = ToByte(0.8 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.8 * Math.Sin(phase));
        }

        var demod = new Demodulator(rate, DemodMode.NFM, 12500.0);
        var result = RunDemodulator(demod, raw, 16384);
        var steady = result.Left.Skip(48000 / 4).ToArray();

        Assert.True(Rms(steady) > 0.05, $"NFM audio RMS too low: {Rms(steady):F4}");
        var tone = ToneMagnitude(steady, toneHz, 48000.0);
        Assert.True(tone > 0.1, $"NFM 1 kHz tone too weak: {tone:F4}");
        Assert.True(tone > 5.0 * ToneMagnitude(steady, 2200.0, 48000.0));
    }

    [Fact]
    public void Demodulator_WFM_Stereo_RecoversLeftAndRightChannels()
    {
        const double rate = 2_048_000.0;
        const double seconds = 1.6;
        var samples = (int)(rate * seconds);
        var raw = new byte[samples * 2];
        var phase = 0.0;
        for (var n = 0; n < samples; n++)
        {
            var t = n / rate;
            var left = 0.5 * Math.Cos(TwoPi * 1000.0 * t);
            var right = 0.5 * Math.Cos(TwoPi * 2000.0 * t);
            var mpx = 0.9 * (left + right)
                      + 0.1 * (left - right) * Math.Cos(TwoPi * 38000.0 * t)
                      + 0.09 * Math.Cos(TwoPi * 19000.0 * t);
            phase += TwoPi * (75000.0 * 0.9 * mpx) / rate;
            raw[n * 2] = ToByte(0.8 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.8 * Math.Sin(phase));
        }

        var demod = new Demodulator(rate, DemodMode.WFM, 200000.0);
        var result = RunDemodulator(demod, raw, 16384);
        var skip = 48000 / 2;
        var leftSteady = result.Left.Skip(skip).ToArray();
        var rightSteady = result.Right.Skip(skip).ToArray();

        Assert.True(result.StereoLocked, "Stereo pilot PLL did not lock.");
        var left1k = ToneMagnitude(leftSteady, 1000.0, 48000.0);
        var left2k = ToneMagnitude(leftSteady, 2000.0, 48000.0);
        var right1k = ToneMagnitude(rightSteady, 1000.0, 48000.0);
        var right2k = ToneMagnitude(rightSteady, 2000.0, 48000.0);

        Assert.True(left1k > 0.08, $"Left 1 kHz tone too weak: {left1k:F4}");
        Assert.True(right2k > 0.08, $"Right 2 kHz tone too weak: {right2k:F4}");
        Assert.True(left1k > 4.0 * left2k, $"Left channel separation poor: 1k={left1k:F4}, 2k={left2k:F4}");
        Assert.True(right2k > 4.0 * right1k, $"Right channel separation poor: 2k={right2k:F4}, 1k={right1k:F4}");
    }

    [Fact]
    public void Demodulator_WFM_Stereo_CanBeForcedToMono()
    {
        const double rate = 2_048_000.0;
        const double seconds = 1.0;
        var samples = (int)(rate * seconds);
        var raw = new byte[samples * 2];
        var phase = 0.0;
        for (var n = 0; n < samples; n++)
        {
            var t = n / rate;
            var l = 0.5 * Math.Cos(TwoPi * 1000.0 * t);
            var r = 0.5 * Math.Cos(TwoPi * 2000.0 * t);
            var mpx = 0.9 * (l + r)
                      + 0.1 * (l - r) * Math.Cos(TwoPi * 38000.0 * t)
                      + 0.09 * Math.Cos(TwoPi * 19000.0 * t);
            phase += TwoPi * (75000.0 * 0.9 * mpx) / rate;
            raw[n * 2] = ToByte(0.8 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.8 * Math.Sin(phase));
        }

        var demod = new Demodulator(rate, DemodMode.WFM, 200000.0);
        var result = RunDemodulator(demod, raw, 16384, fmStereoEnabled: false);
        var skip = 48000 / 2;
        var left = result.Left.Skip(skip).ToArray();
        var right = result.Right.Skip(skip).ToArray();

        Assert.False(result.StereoLocked);
        Assert.True(Rms(left, right) < 0.01, "Forced mono should produce identical left and right channels.");
        Assert.True(ToneMagnitude(left, 1000.0, 48000.0) > 0.08);
        Assert.True(ToneMagnitude(left, 2000.0, 48000.0) > 0.08);
    }

    [Fact]
    public void Demodulator_WFM_MonoStation_DoesNotReportStereoLock()
    {
        const double rate = 2_048_000.0;
        const double seconds = 0.8;
        var samples = (int)(rate * seconds);
        var raw = new byte[samples * 2];
        var phase = 0.0;
        for (var n = 0; n < samples; n++)
        {
            var t = n / rate;
            var mpx = 0.9 * 0.5 * Math.Cos(TwoPi * 1000.0 * t);
            phase += TwoPi * (75000.0 * 0.9 * mpx) / rate;
            raw[n * 2] = ToByte(0.8 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.8 * Math.Sin(phase));
        }

        var demod = new Demodulator(rate, DemodMode.WFM, 200000.0);
        var result = RunDemodulator(demod, raw, 16384);
        var skip = 48000 / 2;
        var left = result.Left.Skip(skip).ToArray();
        var right = result.Right.Skip(skip).ToArray();

        Assert.False(result.StereoLocked);
        Assert.True(ToneMagnitude(left, 1000.0, 48000.0) > 0.08);
        Assert.True(Rms(left, right) < 0.01, "Mono station should produce identical left and right channels.");
    }

    [Theory]
    [InlineData(DemodMode.USB, 2500.0)]
    [InlineData(DemodMode.LSB, -2500.0)]
    public void Demodulator_SSB_RecoversOneKhzTone(DemodMode mode, double carrierOffsetHz)
    {
        const double rate = 2_048_000.0;
        const double seconds = 0.6;
        var samples = (int)(rate * seconds);
        var raw = new byte[samples * 2];
        for (var n = 0; n < samples; n++)
        {
            var phase = TwoPi * carrierOffsetHz * n / rate;
            raw[n * 2] = ToByte(0.8 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.8 * Math.Sin(phase));
        }

        var demod = new Demodulator(rate, mode, 2400.0);
        var result = RunDemodulator(demod, raw, 16384);
        var steady = result.Left.Skip(48000 / 4).ToArray();

        Assert.True(Rms(steady) > 0.05, $"{mode} audio RMS too low: {Rms(steady):F4}");
        var tone = ToneMagnitude(steady, 1000.0, 48000.0);
        Assert.True(tone > 0.1, $"{mode} 1 kHz tone too weak: {tone:F4}");
        Assert.True(tone > 5.0 * ToneMagnitude(steady, 2200.0, 48000.0));
    }

    [Theory]
    [InlineData(DemodMode.USB, 2000.0, 3000.0)]
    [InlineData(DemodMode.LSB, 2000.0, -3000.0)]
    [InlineData(DemodMode.USB, 1000.0, 2000.0)]
    public void Demodulator_SSB_CustomOffset_RecoversTone(DemodMode mode, double offsetHz, double carrierOffsetHz)
    {
        const double rate = 2_048_000.0;
        const double seconds = 0.6;
        var samples = (int)(rate * seconds);
        var raw = new byte[samples * 2];
        for (var n = 0; n < samples; n++)
        {
            var phase = TwoPi * carrierOffsetHz * n / rate;
            raw[n * 2] = ToByte(0.8 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.8 * Math.Sin(phase));
        }

        var demod = new Demodulator(rate, mode, 2400.0, 32768, offsetHz);
        var result = RunDemodulator(demod, raw, 16384);
        var steady = result.Left.Skip(48000 / 4).ToArray();

        Assert.True(Rms(steady) > 0.05, $"{mode} offset {offsetHz} audio RMS too low: {Rms(steady):F4}");
        var tone = ToneMagnitude(steady, 1000.0, 48000.0);
        Assert.True(tone > 0.1, $"{mode} offset {offsetHz} 1 kHz tone too weak: {tone:F4}");
        Assert.True(tone > 5.0 * ToneMagnitude(steady, 2200.0, 48000.0));
    }

    [Theory]
    [InlineData(87_499_999.0, false)]
    [InlineData(87_500_000.0, true)]
    [InlineData(99_500_000.0, true)]
    [InlineData(108_000_000.0, true)]
    [InlineData(108_000_001.0, false)]
    public void SdrEngine_IsBroadcastBand_MatchesFmRange(double frequencyHz, bool expected)
    {
        Assert.Equal(expected, SdrEngine.IsBroadcastBand(frequencyHz));
    }

    [Theory]
    [InlineData(DemodMode.USB, -2500.0)]
    [InlineData(DemodMode.LSB, 2500.0)]
    public void Demodulator_SwapIq_ConjugatesSignal(DemodMode mode, double carrierOffsetHz)
    {
        const double rate = 2_048_000.0;
        const double seconds = 0.6;
        var samples = (int)(rate * seconds);
        var raw = new byte[samples * 2];
        for (var n = 0; n < samples; n++)
        {
            var phase = TwoPi * carrierOffsetHz * n / rate;
            raw[n * 2] = ToByte(0.8 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.8 * Math.Sin(phase));
        }

        var demod = new Demodulator(rate, mode, 2400.0);
        var result = RunDemodulator(demod, raw, 16384, swapIq: true);
        var steady = result.Left.Skip(48000 / 4).ToArray();

        Assert.True(Rms(steady) > 0.05, $"{mode} swapped audio RMS too low: {Rms(steady):F4}");
        var tone = ToneMagnitude(steady, 1000.0, 48000.0);
        Assert.True(tone > 0.1, $"{mode} swapped 1 kHz tone too weak: {tone:F4}");
        Assert.True(tone > 5.0 * ToneMagnitude(steady, 2200.0, 48000.0));
    }

    [Fact]
    public void ByteRingBuffer_WrapsAndReportsOverflow()
    {
        var ring = new ByteRingBuffer(1024);
        var first = Enumerable.Range(0, 700).Select(i => (byte)i).ToArray();
        var second = Enumerable.Range(0, 500).Select(i => (byte)(i + 1)).ToArray();
        Assert.Equal(700, ring.Write(first));
        Assert.Equal(324, ring.Write(second));
        Assert.Equal(176, ring.DroppedBytes);

        var output = new byte[1024];
        Assert.Equal(1024, ring.Read(output));
        Assert.Equal(0, ring.Read(output));
        Assert.Equal(0, ring.Available);

        Assert.Equal(600, ring.Write(first.AsSpan(0, 600)));
        Assert.Equal(600, ring.Read(output));
        Assert.Equal(first.AsSpan(0, 600).ToArray(), output.AsSpan(0, 600).ToArray());
    }

    [Fact]
    public void AudioAgc_NormalizesQuietStereoSignal()
    {
        var agc = new AudioAgc { TargetRms = 0.12 };
        var left = new float[480];
        var right = new float[480];
        for (var block = 0; block < 100; block++)
        {
            for (var i = 0; i < left.Length; i++)
            {
                left[i] = 0.005f * MathF.Sin(i * 0.1f);
                right[i] = 0.005f * MathF.Sin(i * 0.1f + 0.5f);
            }

            agc.Process(left, right, left.Length, active: true);
        }

        var rms = Math.Sqrt(left.Select(x => (double)x * x).Average());
        Assert.InRange(rms, 0.08, 0.16);
    }

    private sealed record DemodResult(float[] Left, float[] Right, bool StereoLocked, double SignalDbfs);

    private static float[] BuildWidebandSpectrum(int size, double sampleRate, float noiseDb, double halfBandwidthHz, float signalDb)
    {
        var spectrum = new float[size];
        Array.Fill(spectrum, noiseDb);
        var binHz = sampleRate / size;
        for (var i = 0; i < size; i++)
        {
            var rel = (i - size / 2) * binHz;
            if (Math.Abs(rel) <= halfBandwidthHz)
            {
                spectrum[i] = signalDb;
            }
        }

        return spectrum;
    }

    private static float[] BuildSpectrum(int size, double sampleRate, float noiseDb, params (double FrequencyHz, float Dbfs)[] tones)
    {
        var spectrum = new float[size];
        Array.Fill(spectrum, noiseDb);
        var binHz = sampleRate / size;
        foreach (var (frequencyHz, dbfs) in tones)
        {
            var center = size / 2 + frequencyHz / binHz;
            for (var i = 0; i < size; i++)
            {
                var distance = Math.Abs(i - center);
                if (distance > 3.0) continue;
                var value = dbfs - (float)(6.0 * distance);
                if (value > spectrum[i]) spectrum[i] = value;
            }
        }

        return spectrum;
    }

    private static DemodResult RunDemodulator(Demodulator demod, byte[] rawIq, int blockSamples, bool swapIq = false, bool fmStereoEnabled = true, DcOffsetCorrection dcOffset = default)
    {
        var left = new List<float>();
        var right = new List<float>();
        var audioL = new float[8192];
        var audioR = new float[8192];
        var totalSamples = rawIq.Length / 2;
        var stereo = false;
        var signal = -120.0;

        for (var offset = 0; offset < totalSamples; offset += blockSamples)
        {
            var count = Math.Min(blockSamples, totalSamples - offset);
            var frames = demod.Process(
                rawIq.AsSpan(offset * 2, count * 2),
                0.0,
                audioL,
                audioR,
                out signal,
                out stereo,
                swapIq,
                fmStereoEnabled,
                dcOffset);
            for (var i = 0; i < frames; i++)
            {
                left.Add(audioL[i]);
                right.Add(audioR[i]);
            }
        }

        return new DemodResult(left.ToArray(), right.ToArray(), stereo, signal);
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

    private static double Rms(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        double sum = 0;
        for (var i = 0; i < a.Length; i++) sum += (a[i] - b[i]) * (a[i] - b[i]);
        return Math.Sqrt(sum / Math.Max(1, a.Length));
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
