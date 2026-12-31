using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class PpmCalibrationTests
{
    private const double TwoPi = 2.0 * Math.PI;

    private static float[] BuildSpectrum(int size, double sampleRate, double peakOffsetHz, float peakDb, float noiseDb)
    {
        var spectrum = new float[size];
        Array.Fill(spectrum, noiseDb);
        var binHz = sampleRate / size;
        var half = size / 2;
        var centerBin = half + peakOffsetHz / binHz;
        var first = Math.Max(0, (int)Math.Floor(centerBin) - 4);
        var last = Math.Min(size - 1, (int)Math.Ceiling(centerBin) + 4);
        for (var i = first; i <= last; i++)
        {
            var delta = i - centerBin;
            var db = peakDb - 3.0 * delta * delta;
            if (db > spectrum[i]) spectrum[i] = (float)db;
        }

        return spectrum;
    }

    private static byte ToByte(double value)
    {
        var clamped = Math.Clamp(value, -1.0, 1.0);
        return (byte)Math.Clamp((int)Math.Round(127.5 + clamped * 127.5), 0, 255);
    }

    [Fact]
    public void TryEstimate_HighCrystalError_ReturnsPositiveCorrection()
    {
        const int size = 65536;
        const double rate = 2_048_000.0;
        const double known = 433_920_000.0;
        const double hardwareCenter = 434_020_000.0;
        const double crystalPpm = 7.3;
        var errorHz = -hardwareCenter * crystalPpm / 1_000_000.0;
        var expectedOffset = known - hardwareCenter;
        var spectrum = BuildSpectrum(size, rate, expectedOffset + errorHz, -20f, -90f);

        var ok = PpmCalibrationEstimator.TryEstimate(
            spectrum, rate, known, hardwareCenter, 0.0, out var measurement);

        Assert.True(ok);
        Assert.InRange(measurement.EstimatedPpm, 7.25, 7.35);
        Assert.Equal(7, measurement.SuggestedPpm);
        Assert.Equal(expectedOffset, measurement.ExpectedOffsetHz, 3);
        Assert.InRange(measurement.MeasuredOffsetHz, expectedOffset + errorHz - 1.0, expectedOffset + errorHz + 1.0);
        Assert.InRange(measurement.FrequencyErrorHz, errorHz - 1.0, errorHz + 1.0);
        Assert.True(measurement.SnrDb > 60.0);
    }

    [Fact]
    public void TryEstimate_CurrentCorrectionResidual_ReturnsAbsoluteCorrection()
    {
        const int size = 65536;
        const double rate = 2_048_000.0;
        const double known = 100_000_000.0;
        const double hardwareCenter = 100_100_000.0;
        const double crystalPpm = -15.0;
        const double currentPpm = 7.0;
        var errorHz = -hardwareCenter * (crystalPpm - currentPpm) / 1_000_000.0;
        var expectedOffset = known - hardwareCenter;
        var spectrum = BuildSpectrum(size, rate, expectedOffset + errorHz, -15f, -85f);

        var ok = PpmCalibrationEstimator.TryEstimate(
            spectrum, rate, known, hardwareCenter, currentPpm, out var measurement);

        Assert.True(ok);
        Assert.InRange(measurement.EstimatedPpm, -15.05, -14.95);
        Assert.Equal(-15, measurement.SuggestedPpm);
        Assert.InRange(measurement.FrequencyErrorHz, errorHz - 1.0, errorHz + 1.0);
    }

    [Theory]
    [InlineData(150.0, 100)]
    [InlineData(-150.0, -100)]
    public void TryEstimate_ClampsSuggestedCorrectionToSliderRange(double crystalPpm, int expectedSuggested)
    {
        const int size = 65536;
        const double rate = 2_048_000.0;
        const double known = 1_000_000_000.0;
        const double hardwareCenter = 1_000_100_000.0;
        var errorHz = -hardwareCenter * crystalPpm / 1_000_000.0;
        var expectedOffset = known - hardwareCenter;
        var spectrum = BuildSpectrum(size, rate, expectedOffset + errorHz, -20f, -90f);

        var ok = PpmCalibrationEstimator.TryEstimate(
            spectrum, rate, known, hardwareCenter, 0.0, out var measurement);

        Assert.True(ok);
        Assert.InRange(measurement.EstimatedPpm, crystalPpm - 0.5, crystalPpm + 0.5);
        Assert.Equal(expectedSuggested, measurement.SuggestedPpm);
    }

    [Fact]
    public void TryEstimate_RejectsNoiseOnlyAndDcOnlySpectra()
    {
        const int size = 65536;
        const double rate = 2_048_000.0;
        const double known = 100_000_000.0;

        var noise = new float[size];
        Array.Fill(noise, -90f);
        Assert.False(PpmCalibrationEstimator.TryEstimate(noise, rate, known, 100_100_000.0, 0.0, out _));

        var dcOnly = new float[size];
        Array.Fill(dcOnly, -90f);
        dcOnly[size / 2] = -5f;
        Assert.False(PpmCalibrationEstimator.TryEstimate(dcOnly, rate, known, known, 0.0, out _));
    }

    [Fact]
    public void TryEstimate_RejectsWeakCarrierBelowMinimumSnr()
    {
        const int size = 65536;
        const double rate = 2_048_000.0;
        const double known = 100_000_000.0;
        const double hardwareCenter = 100_100_000.0;
        var spectrum = BuildSpectrum(size, rate, known - hardwareCenter, -80f, -90f);

        Assert.False(PpmCalibrationEstimator.TryEstimate(spectrum, rate, known, hardwareCenter, 0.0, out _));
    }

    [Fact]
    public void TryEstimate_RejectsInvalidInputs()
    {
        var spectrum = BuildSpectrum(65536, 2_048_000.0, -100_000.0, -20f, -90f);
        Assert.False(PpmCalibrationEstimator.TryEstimate(spectrum, 0.0, 100_000_000.0, 100_100_000.0, 0.0, out _));
        Assert.False(PpmCalibrationEstimator.TryEstimate(spectrum, double.NaN, 100_000_000.0, 100_100_000.0, 0.0, out _));
        Assert.False(PpmCalibrationEstimator.TryEstimate(spectrum, 2_048_000.0, 400_000.0, 500_000.0, 0.0, out _));
        Assert.False(PpmCalibrationEstimator.TryEstimate(spectrum, 2_048_000.0, 1_800_000_000.0, 1_800_100_000.0, 0.0, out _));
        Assert.False(PpmCalibrationEstimator.TryEstimate(spectrum, 2_048_000.0, 100_000_000.0, 0.0, 0.0, out _));
        Assert.False(PpmCalibrationEstimator.TryEstimate(spectrum, 2_048_000.0, 100_000_000.0, 100_100_000.0, double.NaN, out _));
        Assert.False(PpmCalibrationEstimator.TryEstimate(new float[8], 2_048_000.0, 100_000_000.0, 100_100_000.0, 0.0, out _));
    }

    [Fact]
    public void TryEstimate_ActualIqTone_EstimatesCorrection()
    {
        const int size = 32768;
        const double rate = 2_048_000.0;
        const double known = 433_920_000.0;
        const double hardwareCenter = 434_020_000.0;
        const double crystalPpm = 7.3;
        var errorHz = -hardwareCenter * crystalPpm / 1_000_000.0;
        var toneHz = known - hardwareCenter + errorHz;
        var raw = new byte[size * 2];
        var random = new Random(1234);
        for (var n = 0; n < size; n++)
        {
            var phase = TwoPi * toneHz * n / rate;
            var noiseI = (random.NextDouble() - 0.5) * 0.01;
            var noiseQ = (random.NextDouble() - 0.5) * 0.01;
            raw[n * 2] = ToByte(0.5 * Math.Cos(phase) + noiseI);
            raw[n * 2 + 1] = ToByte(0.5 * Math.Sin(phase) + noiseQ);
        }

        var analyzer = new SpectrumAnalyzer(size);
        var spectrum = new float[size];
        analyzer.Compute(raw, spectrum);

        var ok = PpmCalibrationEstimator.TryEstimate(
            spectrum, rate, known, hardwareCenter, 0.0, out var measurement);

        Assert.True(ok);
        Assert.InRange(measurement.EstimatedPpm, 7.0, 7.6);
        Assert.Equal(7, measurement.SuggestedPpm);
        Assert.True(measurement.SnrDb > 30.0);
    }

    [Fact]
    public void ClampPpm_RoundsAndClampsNonFiniteValues()
    {
        Assert.Equal(13, PpmCalibrationPolicy.ClampPpm(12.5));
        Assert.Equal(-13, PpmCalibrationPolicy.ClampPpm(-12.5));
        Assert.Equal(100, PpmCalibrationPolicy.ClampPpm(1000.0));
        Assert.Equal(-100, PpmCalibrationPolicy.ClampPpm(-1000.0));
        Assert.Equal(0, PpmCalibrationPolicy.ClampPpm(double.NaN));
        Assert.Equal(0, PpmCalibrationPolicy.ClampPpm(double.PositiveInfinity));
    }

    [Fact]
    public void SearchRadiusHz_ScalesWithCarrierAndCapsAtSampleRate()
    {
        Assert.Equal(21_000.0, PpmCalibrationPolicy.SearchRadiusHz(100_000_000.0, 2_048_000.0), 6);
        Assert.Equal(20_000.0, PpmCalibrationPolicy.SearchRadiusHz(500_000.0, 2_048_000.0), 6);
        Assert.Equal(4_500.0, PpmCalibrationPolicy.SearchRadiusHz(100_000_000.0, 10_000.0), 6);
        Assert.Equal(370_860.0, PpmCalibrationPolicy.SearchRadiusHz(1_766_000_000.0, 900_000.0), 6);
    }
}
