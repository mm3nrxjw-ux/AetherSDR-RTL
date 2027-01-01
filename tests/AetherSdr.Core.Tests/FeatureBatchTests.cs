using AetherSdr.Core.Dsp;
using AetherSdr.Core.Engine;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class FeatureBatchTests
{
    private const double TwoPi = 2.0 * Math.PI;

    [Fact]
    public void ToastDurationPolicy_DefaultsClampsAndFormats()
    {
        Assert.Equal(3000, ToastDurationPolicy.DefaultMs);
        Assert.Equal(1000, ToastDurationPolicy.Normalize(0));
        Assert.Equal(1000, ToastDurationPolicy.Normalize(-500));
        Assert.Equal(15000, ToastDurationPolicy.Normalize(99999));
        Assert.Equal(4500, ToastDurationPolicy.Normalize(4500));
        Assert.Equal("3 s", ToastDurationPolicy.FormatSummary(3000));
        Assert.Equal("1.5 s", ToastDurationPolicy.FormatSummary(1500));
        Assert.Equal("15 s", ToastDurationPolicy.FormatSummary(15000));
        Assert.Equal(ToastDurationPolicy.DefaultMs, new AppSettings().ToastDurationMs);
        Assert.True(new AppSettings().WaterfallTimeAxis);
        Assert.Equal(AmDetectorMode.Envelope, new AppSettings().AmDetector);
    }

    [Fact]
    public void IniSettings_RoundTripsNewBatchSettings()
    {
        var settings = new AppSettings
        {
            AmDetector = AmDetectorMode.SynchronousLower,
            ToastDurationMs = 6000,
            WaterfallTimeAxis = false,
        };

        var ini = IniSettings.Write(settings);
        var loaded = IniSettings.Parse(ini);

        Assert.Equal(AmDetectorMode.SynchronousLower, loaded.AmDetector);
        Assert.Equal(6000, loaded.ToastDurationMs);
        Assert.False(loaded.WaterfallTimeAxis);
        Assert.Contains("[Receiver]", ini);
        Assert.Contains("[Display]", ini);
        Assert.Contains("AmDetector=", ini);
        Assert.Contains("ToastDurationMs=6000", ini);
        Assert.Contains("WaterfallTimeAxis=false", ini);
    }

    [Fact]
    public void SpectrumDisplayPolicy_FormatsWaterfallAges()
    {
        Assert.Equal("0 s", SpectrumDisplayPolicy.FormatWaterfallAge(0));
        Assert.Equal("0 s", SpectrumDisplayPolicy.FormatWaterfallAge(-2));
        Assert.Equal("0 s", SpectrumDisplayPolicy.FormatWaterfallAge(double.NaN));
        Assert.Equal("-5 s", SpectrumDisplayPolicy.FormatWaterfallAge(5));
        Assert.Equal("-1:30", SpectrumDisplayPolicy.FormatWaterfallAge(90));
        Assert.Equal("-1:00:05", SpectrumDisplayPolicy.FormatWaterfallAge(3605));
        Assert.Equal(12.0, SpectrumDisplayPolicy.WaterfallAgeSeconds(1.0, 360, 30.0));
        Assert.Equal(0.0, SpectrumDisplayPolicy.WaterfallAgeSeconds(-1.0, 360, 30.0));
        Assert.Equal(12.0, SpectrumDisplayPolicy.WaterfallAgeSeconds(2.0, 360, 30.0));
        Assert.Equal(360 / 60.0, SpectrumDisplayPolicy.WaterfallAgeSeconds(1.0, 360, 60.0));
    }

    [Fact]
    public void SignalHistoryLog_FormatsHeaderRowAndPath()
    {
        var timestamp = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var row = new SignalHistoryRow(
            timestamp,
            12.34,
            27_781_250.0,
            "NFM",
            12_500.0,
            -42.5,
            "S9+10",
            -73.2);

        var line = SignalHistoryLog.FormatRow(row);
        Assert.Equal("2026-01-02 03:04:05,12.3,27.781250,NFM,12500,-42.5,S9+10,-73.2", line);
        Assert.Equal("Timestamp,ElapsedSeconds,FrequencyMHz,Mode,BandwidthHz,SignalDbfs,SignalSPoints,SignalDbm", SignalHistoryLog.Header);
        Assert.Equal(8, SignalHistoryLog.Header.Split(',').Length);
        Assert.Equal(8, line.Split(',').Length);

        var path = SignalHistoryLog.CreateDefaultPath(@"C:\Users\test\Documents", timestamp);
        Assert.Equal(@"C:\Users\test\Documents\Logs\signal-history-20260102-030405.csv", path);
    }

    [Fact]
    public void DtmfDecoder_DecodesAllKeysWithGaps()
    {
        var decoder = new DtmfDecoder();
        const string expected = "123A456B789C*0#D";
        var audio = BuildDtmfSequence(expected);
        var detected = decoder.Process(audio);
        Assert.Equal(expected, string.Concat(detected));
        Assert.Equal(expected, decoder.Digits);
        Assert.Equal('D', decoder.LastDigit);
    }

    [Fact]
    public void DtmfDecoder_IgnoresNoiseAndClears()
    {
        var decoder = new DtmfDecoder();
        var random = new Random(12345);
        var noise = new float[48000];
        for (var i = 0; i < noise.Length; i++) noise[i] = (float)(random.NextDouble() * 0.8 - 0.4);
        Assert.Empty(decoder.Process(noise));
        Assert.Equal(string.Empty, decoder.Digits);

        decoder.Process(BuildDtmfSequence("5"));
        Assert.Equal("5", decoder.Digits);
        decoder.Clear();
        Assert.Equal(string.Empty, decoder.Digits);
        Assert.Equal('\0', decoder.LastDigit);
        Assert.Empty(decoder.Process(new float[48000]));
    }

    [Fact]
    public void DtmfDecoder_TruncatesToMaxDigits()
    {
        var decoder = new DtmfDecoder { MaxDigits = 3 };
        decoder.Process(BuildDtmfSequence("12345"));
        Assert.Equal("345", decoder.Digits);
        Assert.Equal('5', decoder.LastDigit);
    }

    [Fact]
    public void AmDetectorPolicy_LabelsAllModes()
    {
        Assert.Equal("Envelope", AmDetectorPolicy.Label(AmDetectorMode.Envelope));
        Assert.Equal("Synchronous (both sidebands)", AmDetectorPolicy.Label(AmDetectorMode.SynchronousBoth));
        Assert.Equal("Synchronous upper sideband", AmDetectorPolicy.Label(AmDetectorMode.SynchronousUpper));
        Assert.Equal("Synchronous lower sideband", AmDetectorPolicy.Label(AmDetectorMode.SynchronousLower));
        Assert.Equal(AmDetectorMode.Envelope, new SdrStartOptions().AmDetector);
    }

    [Fact]
    public void Demodulator_SynchronousAm_RecoversBothSidebands()
    {
        var raw = BuildAmIq(sideband: 0);
        var envelope = RunAm(raw, AmDetectorMode.Envelope);
        var both = RunAm(raw, AmDetectorMode.SynchronousBoth);
        var upper = RunAm(raw, AmDetectorMode.SynchronousUpper);
        var lower = RunAm(raw, AmDetectorMode.SynchronousLower);

        var envelopeTone = ToneMagnitude(envelope, 1000.0);
        var bothTone = ToneMagnitude(both, 1000.0);
        var upperTone = ToneMagnitude(upper, 1000.0);
        var lowerTone = ToneMagnitude(lower, 1000.0);

        Assert.True(envelopeTone > 0.08, $"Envelope AM tone too weak: {envelopeTone:F3}");
        Assert.True(bothTone > 0.08, $"Synchronous both tone too weak: {bothTone:F3}");
        Assert.True(upperTone > 0.04, $"Synchronous upper tone too weak: {upperTone:F3}");
        Assert.True(lowerTone > 0.04, $"Synchronous lower tone too weak: {lowerTone:F3}");
        Assert.True(upperTone > 0.8 * envelopeTone || upperTone > 0.1, $"Upper tone weak: {upperTone:F3}");
        Assert.True(lowerTone > 0.8 * envelopeTone || lowerTone > 0.1, $"Lower tone weak: {lowerTone:F3}");
    }

    [Fact]
    public void Demodulator_SynchronousAm_LocksOffsetCarrier()
    {
        var raw = BuildAmIq(sideband: 0, carrierOffsetHz: 500.0);
        var both = ToneMagnitude(RunAm(raw, AmDetectorMode.SynchronousBoth), 1000.0);
        var envelope = ToneMagnitude(RunAm(raw, AmDetectorMode.Envelope), 1000.0);
        Assert.True(both > 0.08, $"Offset-carrier synchronous tone too weak: {both:F3}");
        Assert.True(both > 0.5 * envelope, $"Offset-carrier synchronous tone lost: both={both:F3}, envelope={envelope:F3}");
    }

    [Fact]
    public void Demodulator_SynchronousAm_UpperSidebandRejectsLowerSideband()
    {
        var raw = BuildAmIq(sideband: +1);
        var upper = ToneMagnitude(RunAm(raw, AmDetectorMode.SynchronousUpper), 1000.0);
        var lower = ToneMagnitude(RunAm(raw, AmDetectorMode.SynchronousLower), 1000.0);
        var both = ToneMagnitude(RunAm(raw, AmDetectorMode.SynchronousBoth), 1000.0);

        Assert.True(upper > 0.08, $"Upper sideband tone too weak: {upper:F3}");
        Assert.True(both > 0.08, $"Both-sideband tone too weak: {both:F3}");
        Assert.True(lower < 0.25 * upper, $"Lower sideband not rejected: lower={lower:F3}, upper={upper:F3}");
    }

    [Fact]
    public void Demodulator_SynchronousAm_LowerSidebandRejectsUpperSideband()
    {
        var raw = BuildAmIq(sideband: -1);
        var upper = ToneMagnitude(RunAm(raw, AmDetectorMode.SynchronousUpper), 1000.0);
        var lower = ToneMagnitude(RunAm(raw, AmDetectorMode.SynchronousLower), 1000.0);
        var both = ToneMagnitude(RunAm(raw, AmDetectorMode.SynchronousBoth), 1000.0);

        Assert.True(lower > 0.08, $"Lower sideband tone too weak: {lower:F3}");
        Assert.True(both > 0.08, $"Both-sideband tone too weak: {both:F3}");
        Assert.True(upper < 0.25 * lower, $"Upper sideband not rejected: upper={upper:F3}, lower={lower:F3}");
    }

    private static float[] BuildDtmfSequence(string digits)
    {
        var samples = new List<float>();
        foreach (var digit in digits)
        {
            var (low, high) = DtmfFrequencies(digit);
            AppendTone(samples, low, high, 0.12, 0.3);
            samples.AddRange(new float[3840]);
        }

        return samples.ToArray();
    }

    private static (double Low, double High) DtmfFrequencies(char digit) => digit switch
    {
        '1' => (697.0, 1209.0),
        '2' => (697.0, 1336.0),
        '3' => (697.0, 1477.0),
        'A' => (697.0, 1633.0),
        '4' => (770.0, 1209.0),
        '5' => (770.0, 1336.0),
        '6' => (770.0, 1477.0),
        'B' => (770.0, 1633.0),
        '7' => (852.0, 1209.0),
        '8' => (852.0, 1336.0),
        '9' => (852.0, 1477.0),
        'C' => (852.0, 1633.0),
        '*' => (941.0, 1209.0),
        '0' => (941.0, 1336.0),
        '#' => (941.0, 1477.0),
        'D' => (941.0, 1633.0),
        _ => throw new ArgumentOutOfRangeException(nameof(digit)),
    };

    private static void AppendTone(List<float> samples, double low, double high, double seconds, double amplitude)
    {
        var count = (int)Math.Round(Demodulator.AudioSampleRate * seconds);
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)Demodulator.AudioSampleRate;
            samples.Add((float)(amplitude * (Math.Sin(TwoPi * low * t) + Math.Sin(TwoPi * high * t))));
        }
    }

    private static byte[] BuildAmIq(int sideband, double carrierOffsetHz = 0.0)
    {
        const double rate = 2_048_000.0;
        const double toneHz = 1000.0;
        const double seconds = 0.7;
        const double carrier = 0.5;
        const double modulation = 0.25;
        var samples = (int)(rate * seconds);
        var raw = new byte[samples * 2];
        for (var n = 0; n < samples; n++)
        {
            var t = n / rate;
            var basebandI = carrier + modulation * Math.Cos(TwoPi * toneHz * t);
            var basebandQ = sideband switch
            {
                > 0 => modulation * Math.Sin(TwoPi * toneHz * t),
                < 0 => -modulation * Math.Sin(TwoPi * toneHz * t),
                _ => 0.0,
            };
            var carrierPhase = TwoPi * carrierOffsetHz * t;
            var c = Math.Cos(carrierPhase);
            var s = Math.Sin(carrierPhase);
            var i = basebandI * c - basebandQ * s;
            var q = basebandI * s + basebandQ * c;
            raw[n * 2] = ToByte(i);
            raw[n * 2 + 1] = ToByte(q);
        }

        return raw;
    }

    private static float[] RunAm(byte[] rawIq, AmDetectorMode detector)
    {
        const int blockSamples = 16384;
        var demod = new Demodulator(2_048_000.0, DemodMode.AM, 10000.0, amDetector: detector);
        var audioL = new float[8192];
        var audioR = new float[8192];
        var output = new List<float>();
        var total = rawIq.Length / 2;
        for (var offset = 0; offset < total; offset += blockSamples)
        {
            var count = Math.Min(blockSamples, total - offset);
            var frames = demod.Process(rawIq.AsSpan(offset * 2, count * 2), 0.0, audioL, audioR, out _, out _);
            for (var i = 0; i < frames; i++) output.Add(audioL[i]);
        }

        return output.Skip(48000 / 4).ToArray();
    }

    private static double ToneMagnitude(ReadOnlySpan<float> samples, double frequencyHz)
    {
        double re = 0.0, im = 0.0;
        for (var i = 0; i < samples.Length; i++)
        {
            var phase = TwoPi * frequencyHz * i / Demodulator.AudioSampleRate;
            re += samples[i] * Math.Cos(phase);
            im += samples[i] * Math.Sin(phase);
        }

        return 2.0 * Math.Sqrt(re * re + im * im) / Math.Max(1, samples.Length);
    }

    private static byte ToByte(double value)
    {
        var clamped = Math.Clamp(value, -1.0, 1.0);
        return (byte)Math.Clamp((int)Math.Round(127.5 + clamped * 127.5), 0, 255);
    }
}
