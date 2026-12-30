using System.Text;
using AetherSdr.Core.Dsp;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class CwTests
{
    private const double SampleRate = 48000.0;
    private const double TwoPi = 2.0 * Math.PI;

    private static readonly Dictionary<char, string> Morse = new()
    {
        ['A'] = ".-", ['B'] = "-...", ['C'] = "-.-.", ['D'] = "-..", ['E'] = ".",
        ['F'] = "..-.", ['G'] = "--.", ['H'] = "....", ['I'] = "..", ['J'] = ".---",
        ['K'] = "-.-", ['L'] = ".-..", ['M'] = "--", ['N'] = "-.", ['O'] = "---",
        ['P'] = ".--.", ['Q'] = "--.-", ['R'] = ".-.", ['S'] = "...", ['T'] = "-",
        ['U'] = "..-", ['V'] = "...-", ['W'] = ".--", ['X'] = "-..-", ['Y'] = "-.--",
        ['Z'] = "--..",
        ['0'] = "-----", ['1'] = ".----", ['2'] = "..---", ['3'] = "...--", ['4'] = "....-",
        ['5'] = ".....", ['6'] = "-....", ['7'] = "--...", ['8'] = "---..", ['9'] = "----.",
        ['?'] = "..--..", ['/'] = "-..-.", ['.'] = ".-.-.-", [','] = "--..--", ['='] = "-...-",
        ['+'] = ".-.-.", ['-'] = "-....-", [':'] = "---...",
    };

    [Fact]
    public void CwPolicy_NormalizesRanges()
    {
        Assert.Equal(CwPolicy.DefaultPitchHz, CwPolicy.NormalizePitchHz(double.NaN));
        Assert.Equal(CwPolicy.MinPitchHz, CwPolicy.NormalizePitchHz(10));
        Assert.Equal(CwPolicy.MaxPitchHz, CwPolicy.NormalizePitchHz(5000));
        Assert.Equal(CwPolicy.DefaultBandwidthHz, CwPolicy.NormalizeBandwidthHz(double.NaN));
        Assert.Equal(CwPolicy.MinBandwidthHz, CwPolicy.NormalizeBandwidthHz(0));
        Assert.Equal(CwPolicy.MinBandwidthHz, CwPolicy.NormalizeBandwidthHz(10));
        Assert.Equal(CwPolicy.MaxBandwidthHz, CwPolicy.NormalizeBandwidthHz(9000));
        Assert.Equal(CwPolicy.DefaultWpm, CwPolicy.NormalizeWpm(double.NaN));
        Assert.Equal(CwPolicy.MinWpm, CwPolicy.NormalizeWpm(1));
        Assert.Equal(CwPolicy.MaxWpm, CwPolicy.NormalizeWpm(200));
        Assert.Equal(CwPolicy.DefaultThresholdPercent, CwPolicy.NormalizeThresholdPercent(double.NaN));
        Assert.Equal(CwPolicy.MinThresholdPercent, CwPolicy.NormalizeThresholdPercent(0));
        Assert.Equal(CwPolicy.MaxThresholdPercent, CwPolicy.NormalizeThresholdPercent(100));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(20)]
    [InlineData(35)]
    public void CwDecoder_DecodesMorseAtConfiguredWpm(double wpm)
    {
        var audio = BuildMorseAudio("CQ TEST", wpm, 700.0, 0.6);
        var decoder = new CwDecoder();
        decoder.Configure(700.0, wpm, 35.0);
        ProcessChunks(decoder, audio);

        Assert.Equal("CQ TEST", decoder.Text.Trim());
        Assert.Equal(6, decoder.CharactersDecoded);
    }

    [Fact]
    public void CwDecoder_DecodesNumbersAndPunctuation()
    {
        var audio = BuildMorseAudio("73?", 20.0, 700.0, 0.6);
        var decoder = new CwDecoder();
        decoder.Configure(700.0, 20.0, 35.0);
        ProcessChunks(decoder, audio);

        Assert.Equal("73?", decoder.Text.Trim());
        Assert.Equal(3, decoder.CharactersDecoded);
    }

    [Fact]
    public void CwDecoder_RejectsOffPitchTone()
    {
        var audio = BuildMorseAudio("TEST", 20.0, 1000.0, 0.6);
        var decoder = new CwDecoder();
        decoder.Configure(700.0, 20.0, 35.0);
        ProcessChunks(decoder, audio);

        Assert.Equal(string.Empty, decoder.Text.Trim());
        Assert.Equal(0, decoder.CharactersDecoded);
    }

    [Fact]
    public void CwDecoder_ThresholdAdjustsSensitivity()
    {
        var audio = BuildMorseAudio("E", 20.0, 700.0, 0.05);

        var high = new CwDecoder();
        high.Configure(700.0, 20.0, 95.0);
        ProcessChunks(high, audio);
        Assert.Equal(string.Empty, high.Text.Trim());

        var low = new CwDecoder();
        low.Configure(700.0, 20.0, 5.0);
        ProcessChunks(low, audio);
        Assert.Equal("E", low.Text.Trim());
    }

    [Fact]
    public void CwDecoder_ResetSignalPreservesTextAndClearRemovesIt()
    {
        var audio = BuildMorseAudio("E", 20.0, 700.0, 0.6);
        var decoder = new CwDecoder();
        decoder.Configure(700.0, 20.0, 35.0);
        ProcessChunks(decoder, audio);
        Assert.Equal("E", decoder.Text.Trim());

        decoder.ResetSignal();
        Assert.Equal("E", decoder.Text.Trim());
        Assert.Equal(1, decoder.CharactersDecoded);

        decoder.Clear();
        Assert.Equal(string.Empty, decoder.Text);
        Assert.Equal(0, decoder.CharactersDecoded);
    }

    [Fact]
    public void BandPlanStore_SupportsCwBandwidth()
    {
        Assert.Equal(300.0, BandPlanStore.DefaultBandwidthHz(DemodMode.CW));
        Assert.Equal(50.0, BandPlanStore.NormalizeBandwidthHz(DemodMode.CW, 10));
        Assert.Equal(2000.0, BandPlanStore.NormalizeBandwidthHz(DemodMode.CW, 5000));
        Assert.Equal(450.0, BandPlanStore.NormalizeBandwidthHz(DemodMode.CW, 450));
    }

    [Fact]
    public void Settings_RoundTripCwConfiguration()
    {
        var settings = new AppSettings
        {
            CwPitchHz = 850.0,
            CwBandwidthHz = 450.0,
            CwDecoderEnabled = false,
            CwDecoderWpm = 28.0,
            CwDecoderThresholdPercent = 60.0,
        };

        var ini = IniSettings.Write(settings);
        Assert.Contains("CwPitchHz=850", ini);
        Assert.Contains("CwBandwidthHz=450", ini);
        Assert.Contains("CwDecoderEnabled=false", ini);
        Assert.Contains("CwDecoderWpm=28", ini);
        Assert.Contains("CwDecoderThresholdPercent=60", ini);
        var fromIni = IniSettings.Parse(ini);
        Assert.Equal(850.0, fromIni.CwPitchHz);
        Assert.Equal(450.0, fromIni.CwBandwidthHz);
        Assert.False(fromIni.CwDecoderEnabled);
        Assert.Equal(28.0, fromIni.CwDecoderWpm);
        Assert.Equal(60.0, fromIni.CwDecoderThresholdPercent);

        var json = SettingsStore.ToJson(settings);
        var fromJson = SettingsStore.FromJson(json);
        Assert.Equal(850.0, fromJson.CwPitchHz);
        Assert.Equal(450.0, fromJson.CwBandwidthHz);
        Assert.False(fromJson.CwDecoderEnabled);
        Assert.Equal(28.0, fromJson.CwDecoderWpm);
        Assert.Equal(60.0, fromJson.CwDecoderThresholdPercent);
    }

    [Fact]
    public void Demodulator_CW_RecoversSelectedPitch()
    {
        const double rate = 2_048_000.0;
        const double pitch = 700.0;
        var raw = BuildContinuousIq(pitch, rate, 0.8);
        var demod = new Demodulator(rate, DemodMode.CW, 300.0, 32768, 1500.0, FmDeEmphasisMode.Us50, pitch);
        var result = RunDemodulator(demod, raw, 16384);
        var steady = result.Skip(48000 / 4).ToArray();

        var tone = ToneMagnitude(steady, pitch, SampleRate);
        Assert.True(tone > 0.1, $"CW tone at pitch too weak: {tone:F4}");
        Assert.True(tone > 5.0 * ToneMagnitude(steady, pitch * 2.0, SampleRate));
    }

    [Fact]
    public void Demodulator_CW_CustomPitchAndBandwidth()
    {
        const double rate = 2_048_000.0;
        const double pitch = 1000.0;
        var raw = BuildContinuousIq(pitch, rate, 0.8);
        var demod = new Demodulator(rate, DemodMode.CW, 400.0, 32768, 1500.0, FmDeEmphasisMode.Us50, pitch);
        var result = RunDemodulator(demod, raw, 16384);
        var steady = result.Skip(48000 / 4).ToArray();

        var tone = ToneMagnitude(steady, pitch, SampleRate);
        Assert.True(tone > 0.1, $"CW tone at custom pitch too weak: {tone:F4}");
    }

    [Fact]
    public void Demodulator_CW_RejectsSignalOutsidePassband()
    {
        const double rate = 2_048_000.0;
        const double pitch = 700.0;
        var raw = BuildKeyedIq("T", 20.0, pitch + 600.0, rate, 0.8);
        var demod = new Demodulator(rate, DemodMode.CW, 200.0, 32768, 1500.0, FmDeEmphasisMode.Us50, pitch);
        var result = RunDemodulator(demod, raw, 16384);
        var steady = result.Skip(48000 / 2).ToArray();

        Assert.True(Rms(steady) < 0.02, $"Out-of-passband CW signal leaked: RMS={Rms(steady):F4}");
    }

    [Fact]
    public void Demodulator_CW_DecodesMorseEndToEnd()
    {
        const double rate = 2_048_000.0;
        const double pitch = 700.0;
        const double wpm = 20.0;
        var raw = BuildKeyedIq("CQ", wpm, pitch, rate, 0.8);
        var demod = new Demodulator(rate, DemodMode.CW, 300.0, 32768, 1500.0, FmDeEmphasisMode.Us50, pitch);
        var audio = RunDemodulator(demod, raw, 16384);

        var decoder = new CwDecoder();
        decoder.Configure(pitch, wpm, 35.0);
        var span = audio.AsSpan();
        for (var offset = 0; offset < span.Length; offset += 512)
        {
            var count = Math.Min(512, span.Length - offset);
            decoder.Process(span.Slice(offset, count), count);
        }

        Assert.Equal("CQ", decoder.Text.Trim());
    }

    private static void ProcessChunks(CwDecoder decoder, float[] audio)
    {
        var span = audio.AsSpan();
        for (var offset = 0; offset < span.Length; offset += 256)
        {
            var count = Math.Min(256, span.Length - offset);
            decoder.Process(span.Slice(offset, count), count);
        }
    }

    private static byte[] BuildContinuousIq(double toneHz, double rate, double amplitude, double seconds = 0.8)
    {
        var samples = (int)(rate * seconds);
        var raw = new byte[samples * 2];
        for (var n = 0; n < samples; n++)
        {
            var phase = TwoPi * toneHz * n / rate;
            raw[n * 2] = ToByte(amplitude * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(amplitude * Math.Sin(phase));
        }

        return raw;
    }

    private static float[] BuildMorseAudio(string message, double wpm, double toneHz, double amplitude)
    {
        var (marks, totalSeconds) = BuildMarks(message, wpm);
        var samples = new float[(int)Math.Ceiling(totalSeconds * SampleRate)];
        foreach (var (start, end) in marks)
        {
            var first = (int)Math.Round(start * SampleRate);
            var last = Math.Min(samples.Length, (int)Math.Round(end * SampleRate));
            var count = last - first;
            if (count <= 0) continue;
            var ramp = Math.Min((int)(0.003 * SampleRate), count / 2);
            for (var n = 0; n < count; n++)
            {
                var env = 1.0;
                if (ramp > 0)
                {
                    env = Math.Min(1.0, Math.Min(n, count - 1 - n) / (double)ramp);
                }

                var t = n / SampleRate;
                samples[first + n] += (float)(amplitude * env * Math.Sin(TwoPi * toneHz * t));
            }
        }

        return samples;
    }

    private static byte[] BuildKeyedIq(string message, double wpm, double toneHz, double rate, double amplitude)
    {
        var (marks, totalSeconds) = BuildMarks(message, wpm);
        var samples = (int)Math.Ceiling(totalSeconds * rate);
        var raw = new byte[samples * 2];
        for (var n = 0; n < samples; n++)
        {
            raw[n * 2] = ToByte(0.0);
            raw[n * 2 + 1] = ToByte(0.0);
        }

        foreach (var (start, end) in marks)
        {
            var first = (int)Math.Round(start * rate);
            var last = Math.Min(samples, (int)Math.Round(end * rate));
            var count = last - first;
            if (count <= 0) continue;
            var ramp = Math.Min((int)(0.003 * rate), count / 2);
            for (var n = 0; n < count; n++)
            {
                var env = 1.0;
                if (ramp > 0)
                {
                    env = Math.Min(1.0, Math.Min(n, count - 1 - n) / (double)ramp);
                }

                var phase = TwoPi * toneHz * n / rate;
                var gain = amplitude * env;
                raw[(first + n) * 2] = ToByte(gain * Math.Cos(phase));
                raw[(first + n) * 2 + 1] = ToByte(gain * Math.Sin(phase));
            }
        }

        return raw;
    }

    private static (List<(double Start, double End)> Marks, double TotalSeconds) BuildMarks(string message, double wpm)
    {
        var dot = 1.2 / wpm;
        var marks = new List<(double Start, double End)>();
        var t = 4.0 * dot;
        for (var i = 0; i < message.Length; i++)
        {
            var c = char.ToUpperInvariant(message[i]);
            if (c == ' ')
            {
                t += 7.0 * dot;
                continue;
            }

            if (i > 0 && message[i - 1] != ' ')
            {
                t += 3.0 * dot;
            }

            if (!Morse.TryGetValue(c, out var code)) continue;
            for (var j = 0; j < code.Length; j++)
            {
                var duration = code[j] == '.' ? dot : 3.0 * dot;
                marks.Add((t, t + duration));
                t += duration;
                if (j < code.Length - 1) t += dot;
            }
        }

        t += 8.0 * dot;
        return (marks, t);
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
            var frames = demod.Process(
                rawIq.AsSpan(offset * 2, count * 2),
                0.0,
                audioL,
                audioR,
                out _,
                out _);
            for (var i = 0; i < frames; i++)
            {
                output.Add(audioL[i]);
            }
        }

        return output.ToArray();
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
