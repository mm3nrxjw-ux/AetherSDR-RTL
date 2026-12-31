using AetherSdr.Core.Dsp;
using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Tests;

public class UpconverterPolicyTests
{
    [Fact]
    public void Defaults_Use125MHzAndAllowHfTargets()
    {
        Assert.Equal(125_000_000.0, UpconverterPolicy.DefaultLoHz);
        Assert.Equal(0.5, UpconverterPolicy.MinTargetFrequencyHzFor(125_000_000.0) / 1e6, 3);
        Assert.Equal(1641.0, UpconverterPolicy.MaxTargetFrequencyHzFor(125_000_000.0) / 1e6, 3);
        Assert.Equal("125.000", UpconverterPolicy.FormatLoMhz(UpconverterPolicy.DefaultLoHz));
    }

    [Fact]
    public void NormalizeLoHz_ClampsRangeRoundsTo1kHzAndHandlesNonFinite()
    {
        Assert.Equal(UpconverterPolicy.MinLoHz, UpconverterPolicy.NormalizeLoHz(1_000_000.0));
        Assert.Equal(UpconverterPolicy.MaxLoHz, UpconverterPolicy.NormalizeLoHz(9_000_000_000.0));
        Assert.Equal(125_000_000.0, UpconverterPolicy.NormalizeLoHz(double.NaN));
        Assert.Equal(125_001_000.0, UpconverterPolicy.NormalizeLoHz(125_000_600.0));
    }

    [Fact]
    public void TryParseLoMhz_ParsesPlainAndSuffixedValues()
    {
        Assert.True(UpconverterPolicy.TryParseLoMhz("125.000", out var hz));
        Assert.Equal(125_000_000.0, hz);
        Assert.True(UpconverterPolicy.TryParseLoMhz(" 100 MHz ", out hz));
        Assert.Equal(100_000_000.0, hz);
        Assert.False(UpconverterPolicy.TryParseLoMhz("9.999", out _));
        Assert.False(UpconverterPolicy.TryParseLoMhz("1500.001", out _));
        Assert.False(UpconverterPolicy.TryParseLoMhz("abc", out _));
        Assert.False(UpconverterPolicy.TryParseLoMhz("", out _));
    }

    [Fact]
    public void TargetRange_AccountsForTunerLimitsAndLo()
    {
        Assert.Equal(14.0, UpconverterPolicy.MinTargetFrequencyHzFor(10_000_000.0) / 1e6, 3);
        Assert.Equal(1756.0, UpconverterPolicy.MaxTargetFrequencyHzFor(10_000_000.0) / 1e6, 3);
        Assert.Equal(0.5, UpconverterPolicy.MinTargetFrequencyHzFor(1_500_000_000.0) / 1e6, 3);
        Assert.Equal(266.0, UpconverterPolicy.MaxTargetFrequencyHzFor(1_500_000_000.0) / 1e6, 3);
        Assert.Equal("0.500-1641.000 MHz", UpconverterPolicy.FormatRangeMHz(125_000_000.0));
    }

    [Fact]
    public void FrequencyConversion_AddsAndRemovesLoAndClampsHardware()
    {
        Assert.Equal(132_100_000.0, UpconverterPolicy.ToHardwareFrequencyHz(7_100_000.0, 125_000_000.0));
        Assert.Equal(7_100_000.0, UpconverterPolicy.FromHardwareFrequencyHz(132_100_000.0, 125_000_000.0));
        Assert.Equal(7_100_000.0, UpconverterPolicy.ClampTargetFrequencyHz(7_100_000.0, 125_000_000.0));
        Assert.Equal(1_641_000_000.0, UpconverterPolicy.ClampTargetFrequencyHz(1_700_000_000.0, 125_000_000.0));
        Assert.Equal(24_000_000u, UpconverterPolicy.ClampHardwareFrequencyHz(10_000_000.0));
        Assert.Equal(1_766_000_000u, UpconverterPolicy.ClampHardwareFrequencyHz(2_000_000_000.0));
    }

    [Fact]
    public void DifferenceMode_MapsLoMinusRfAndInvertsSpectrum()
    {
        Assert.Equal(UpconverterMode.Sum, UpconverterPolicy.NormalizeMode((UpconverterMode)99));
        Assert.True(UpconverterPolicy.InvertsSpectrum(UpconverterMode.Difference));
        Assert.False(UpconverterPolicy.InvertsSpectrum(UpconverterMode.Sum));
        Assert.Equal(117_900_000.0, UpconverterPolicy.ToHardwareFrequencyHz(7_100_000.0, 125_000_000.0, UpconverterMode.Difference));
        Assert.Equal(7_100_000.0, UpconverterPolicy.FromHardwareFrequencyHz(117_900_000.0, 125_000_000.0, UpconverterMode.Difference));
        Assert.Equal(0.5, UpconverterPolicy.MinTargetFrequencyHzFor(125_000_000.0, UpconverterMode.Difference) / 1e6, 3);
        Assert.Equal(101.0, UpconverterPolicy.MaxTargetFrequencyHzFor(125_000_000.0, UpconverterMode.Difference) / 1e6, 3);
        Assert.Equal("0.500-101.000 MHz", UpconverterPolicy.FormatRangeMHz(125_000_000.0, UpconverterMode.Difference));
        Assert.True(UpconverterPolicy.SupportsDifferenceMode(24_500_000.0));
        Assert.False(UpconverterPolicy.SupportsDifferenceMode(24_499_000.0));
        Assert.Equal(UpconverterMode.Sum, UpconverterPolicy.NormalizeModeForLo(10_000_000.0, UpconverterMode.Difference));
        Assert.Equal(UpconverterMode.Difference, UpconverterPolicy.NormalizeModeForLo(125_000_000.0, UpconverterMode.Difference));
        Assert.Equal("LO - RF (difference, inverted)", UpconverterPolicy.Label(UpconverterMode.Difference));
        Assert.Equal("LO + RF (sum)", UpconverterPolicy.Label(UpconverterMode.Sum));
    }

    [Fact]
    public void SpectrumAnalyzer_InvertSpectrum_MirrorsTone()
    {
        const int size = 4096;
        const double sampleRate = 2_048_000.0;
        const double toneHz = 100_000.0;
        var raw = new byte[size * 2];
        for (var n = 0; n < size; n++)
        {
            var phase = 2.0 * Math.PI * toneHz * n / sampleRate;
            raw[n * 2] = ToByte(0.9 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.9 * Math.Sin(phase));
        }

        var analyzer = new SpectrumAnalyzer(size);
        var spectrum = new float[size];
        analyzer.Compute(raw, spectrum, invertSpectrum: true);

        var expectedBin = size / 2 - (int)Math.Round(toneHz / (sampleRate / size));
        var peakBin = 0;
        for (var i = 1; i < size; i++)
        {
            if (spectrum[i] > spectrum[peakBin]) peakBin = i;
        }

        Assert.Equal(expectedBin, peakBin);
        Assert.InRange(spectrum[peakBin], -2.5f, 0.5f);
    }

    private static byte ToByte(double value) =>
        (byte)Math.Clamp((int)Math.Round(127.5 + value * 127.5), 0, 255);
}
