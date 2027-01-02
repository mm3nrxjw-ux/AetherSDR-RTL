using System.Globalization;

namespace AetherSdr.Core.Dsp;

public static class DcsCodec
{
    private const uint Generator = 0xAE3u;
    private const int FixedBits = 0b100;

    public static bool TryParseCode(string? text, out int code)
    {
        code = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var trimmed = text.Trim();
        if (trimmed.Length is < 1 or > 3) return false;
        foreach (var ch in trimmed)
        {
            if (ch is < '0' or > '7') return false;
        }

        try
        {
            code = Convert.ToInt32(trimmed, 8);
            return code is >= 0 and < 512;
        }
        catch
        {
            return false;
        }
    }

    public static int ParseCode(string? text) =>
        TryParseCode(text, out var code) ? code : ParseCode("023");

    public static string FormatCode(int code)
    {
        var normalized = Math.Clamp(code, 0, 511);
        return Convert.ToString(normalized, 8).PadLeft(3, '0');
    }

    public static bool IsStandardCode(int code) =>
        Array.IndexOf(ToneSquelchPolicy.DcsCodes, FormatCode(code)) >= 0;

    public static uint EncodeWord(int code)
    {
        var clamped = Math.Clamp(code, 0, 511);
        var data = ((uint)clamped << 3) | (uint)FixedBits;
        var reg = data << 11;
        for (var i = 22; i >= 11; i--)
        {
            if (((reg >> i) & 1u) != 0) reg ^= Generator << (i - 11);
        }

        return (data << 11) | (reg & 0x7FFu);
    }

    public static bool TryDecodeWord(uint word, out int code)
    {
        code = 0;
        if ((word & ~0x7FFFFFu) != 0) return false;
        var reg = word;
        for (var i = 22; i >= 11; i--)
        {
            if (((reg >> i) & 1u) != 0) reg ^= Generator << (i - 11);
        }

        if ((reg & 0x7FFu) != 0) return false;
        var data = (word >> 11) & 0xFFFu;
        if ((data & 0x7u) != (uint)FixedBits) return false;
        code = (int)(data >> 3);
        return true;
    }
}

public sealed class CtcssDcsDecoder
{
    private const double DcsBitRate = 134.4;
    private const int DcsBitCount = 23;
    private const int DcsWordCount = 46;

    private double _sampleRate;
    private float[] _ctcssBuffer = Array.Empty<float>();
    private int _ctcssCount;
    private int _ctcssWindow;
    private int _ctcssHop;
    private float[] _dcsBuffer = Array.Empty<float>();
    private int _dcsCount;
    private int _dcsWindow;
    private int _dcsHop;

    private double _ctcssCandidate;
    private int _ctcssCandidateHits;
    private int _ctcssMisses;
    private int _dcsCandidate;
    private int _dcsCandidateHits;
    private int _dcsMisses;

    public double DetectedCtcssHz { get; private set; }
    public string DetectedDcsCode { get; private set; } = string.Empty;
    public bool DetectedDcsInverted { get; private set; }
    public bool HasTone => DetectedCtcssHz > 0;
    public bool HasDcs => DetectedDcsCode.Length > 0;
    public double SampleRate => _sampleRate;

    public void Reset()
    {
        DetectedCtcssHz = 0;
        DetectedDcsCode = string.Empty;
        DetectedDcsInverted = false;
        _ctcssCount = 0;
        _dcsCount = 0;
        _ctcssCandidate = 0;
        _ctcssCandidateHits = 0;
        _ctcssMisses = 0;
        _dcsCandidate = 0;
        _dcsCandidateHits = 0;
        _dcsMisses = 0;
    }

    public void Process(ReadOnlySpan<float> samples, double sampleRate)
    {
        if (samples.Length == 0 || !double.IsFinite(sampleRate) || sampleRate < 4000) return;
        if (Math.Abs(sampleRate - _sampleRate) > 1.0)
        {
            _sampleRate = sampleRate;
            _ctcssWindow = Math.Max(1024, (int)Math.Round(sampleRate * 0.5));
            _ctcssHop = Math.Max(256, _ctcssWindow / 2);
            _ctcssBuffer = new float[_ctcssWindow];
            _dcsWindow = Math.Max(2048, (int)Math.Round(sampleRate * 0.5));
            _dcsHop = Math.Max(512, _dcsWindow / 2);
            _dcsBuffer = new float[_dcsWindow];
            Reset();
        }

        for (var i = 0; i < samples.Length; i++)
        {
            var sample = samples[i];
            if (!float.IsFinite(sample)) sample = 0f;

            _ctcssBuffer[_ctcssCount++] = sample;
            if (_ctcssCount >= _ctcssWindow)
            {
                AnalyzeCtcss(_ctcssBuffer.AsSpan(0, _ctcssWindow));
                Array.Copy(_ctcssBuffer, _ctcssHop, _ctcssBuffer, 0, _ctcssWindow - _ctcssHop);
                _ctcssCount = _ctcssWindow - _ctcssHop;
            }

            _dcsBuffer[_dcsCount++] = sample;
            if (_dcsCount >= _dcsWindow)
            {
                AnalyzeDcs(_dcsBuffer.AsSpan(0, _dcsWindow));
                Array.Copy(_dcsBuffer, _dcsHop, _dcsBuffer, 0, _dcsWindow - _dcsHop);
                _dcsCount = _dcsWindow - _dcsHop;
            }
        }
    }

    private void AnalyzeCtcss(ReadOnlySpan<float> frame)
    {
        if (DetectedDcsCode.Length > 0) return;
        var length = frame.Length;
        var mean = 0.0;
        for (var i = 0; i < length; i++) mean += frame[i];
        mean /= length;
        var sumSquares = 0.0;
        for (var i = 0; i < length; i++)
        {
            var value = frame[i] - mean;
            sumSquares += value * value;
        }

        var rms = Math.Sqrt(sumSquares / length);
        if (rms < 0.0005)
        {
            RegisterCtcssMiss();
            return;
        }

        var bestTone = 0.0;
        var bestAmplitude = 0.0;
        var secondAmplitude = 0.0;
        var tones = ToneSquelchPolicy.CtcssTones;
        for (var toneIndex = 0; toneIndex < tones.Length; toneIndex++)
        {
            var tone = tones[toneIndex];
            var amplitude = HannToneAmplitude(frame, mean, tone, _sampleRate);
            if (amplitude > bestAmplitude)
            {
                secondAmplitude = bestAmplitude;
                bestAmplitude = amplitude;
                bestTone = tone;
            }
            else if (amplitude > secondAmplitude)
            {
                secondAmplitude = amplitude;
            }
        }

        var threshold = Math.Max(0.006, rms * 0.12);
        var ratio = secondAmplitude > 0.000001 ? bestAmplitude / secondAmplitude : bestAmplitude / 0.000001;
        if (bestAmplitude < threshold || ratio < 1.35)
        {
            RegisterCtcssMiss();
            return;
        }

        if (_ctcssCandidate > 0 && ToneSquelchPolicy.MatchesCtcss(bestTone, _ctcssCandidate))
        {
            _ctcssCandidateHits++;
        }
        else
        {
            _ctcssCandidate = bestTone;
            _ctcssCandidateHits = 1;
        }

        _ctcssMisses = 0;
        if (_ctcssCandidateHits >= 2)
        {
            DetectedCtcssHz = _ctcssCandidate;
            DetectedDcsCode = string.Empty;
            DetectedDcsInverted = false;
        }
    }

    private void RegisterCtcssMiss()
    {
        _ctcssCandidateHits = 0;
        if (DetectedCtcssHz <= 0) return;
        _ctcssMisses++;
        if (_ctcssMisses >= 2)
        {
            DetectedCtcssHz = 0;
            _ctcssMisses = 0;
            _ctcssCandidate = 0;
        }
    }

    private static double HannToneAmplitude(ReadOnlySpan<float> frame, double mean, double toneHz, double sampleRate)
    {
        var length = frame.Length;
        if (length < 16) return 0;
        var coefficient = 2.0 * Math.Cos(2.0 * Math.PI * toneHz / sampleRate);
        var s1 = 0.0;
        var s2 = 0.0;
        for (var i = 0; i < length; i++)
        {
            var window = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * i / (length - 1));
            var value = (frame[i] - mean) * window;
            var s0 = value + coefficient * s1 - s2;
            s2 = s1;
            s1 = s0;
        }

        var power = s1 * s1 + s2 * s2 - coefficient * s1 * s2;
        if (power < 0) power = 0;
        return 4.0 * Math.Sqrt(power) / length;
    }

    private void AnalyzeDcs(ReadOnlySpan<float> frame)
    {
        var rate = _sampleRate;
        var bitSamples = rate / DcsBitRate;
        if (bitSamples < 8 || frame.Length < (int)(bitSamples * (DcsWordCount + 1)))
        {
            RegisterDcsMiss();
            return;
        }

        var filtered = new float[frame.Length];
        var lowPass = BiquadCascade.ButterworthLowPass(2, 300.0, rate);
        for (var i = 0; i < frame.Length; i++) filtered[i] = lowPass.Process(frame[i]);

        const int offsets = 8;
        const int phases = 8;
        var bestScore = 0.0;
        var bestCode = -1;
        var bestInverted = false;
        var startLimit = Math.Max(1, (int)Math.Round(bitSamples));
        var projectedBits = new uint[DcsWordCount];

        for (var offsetIndex = 0; offsetIndex < offsets; offsetIndex++)
        {
            var start = (int)Math.Round(offsetIndex * bitSamples / offsets);
            if (start >= startLimit) start = startLimit - 1;
            var availableBits = (int)((frame.Length - start) / bitSamples);
            if (availableBits < DcsWordCount) continue;
            var complexRe = new double[availableBits];
            var complexIm = new double[availableBits];
            for (var bit = 0; bit < availableBits; bit++)
            {
                var bitStart = start + bit * bitSamples;
                var sampleStart = (int)Math.Round(bitStart);
                var sampleEnd = Math.Min(frame.Length, (int)Math.Round(bitStart + bitSamples));
                double re = 0;
                double im = 0;
                for (var n = sampleStart; n < sampleEnd; n++)
                {
                    var phase = 2.0 * Math.PI * DcsBitRate * n / rate;
                    var value = filtered[n];
                    re += value * Math.Cos(phase);
                    im -= value * Math.Sin(phase);
                }

                complexRe[bit] = re;
                complexIm[bit] = im;
            }

            for (var phaseIndex = 0; phaseIndex < phases; phaseIndex++)
            {
                var carrierPhase = Math.PI * phaseIndex / phases;
                var cos = Math.Cos(carrierPhase);
                var sin = Math.Sin(carrierPhase);
                var projections = new double[availableBits];
                for (var bit = 0; bit < availableBits; bit++)
                {
                    projections[bit] = complexRe[bit] * cos + complexIm[bit] * sin;
                }

                for (var startBit = 0; startBit <= availableBits - DcsWordCount; startBit++)
                {
                    double score = 0;
                    for (var bit = 0; bit < DcsWordCount; bit++)
                    {
                        score += Math.Abs(projections[startBit + bit]);
                    }

                    if (score <= bestScore) continue;
                    for (var invert = 0; invert < 2; invert++)
                    {
                        for (var bit = 0; bit < DcsWordCount; bit++)
                        {
                            var projection = projections[startBit + bit];
                            var one = projection >= 0;
                            if (invert == 1) one = !one;
                            projectedBits[bit] = one ? 1u : 0u;
                        }

                        uint first = 0;
                        uint second = 0;
                        for (var bit = 0; bit < DcsBitCount; bit++)
                        {
                            first = (first << 1) | projectedBits[bit];
                            second = (second << 1) | projectedBits[bit + DcsBitCount];
                        }

                        if (!DcsCodec.TryDecodeWord(first, out var code1)) continue;
                        if (!DcsCodec.TryDecodeWord(second, out var code2)) continue;
                        if (code1 != code2) continue;
                        if (!DcsCodec.IsStandardCode(code1)) continue;
                        bestScore = score;
                        bestCode = code1;
                        bestInverted = invert == 1;
                        break;
                    }
                }
            }
        }

        if (bestCode >= 0)
        {
            if (_dcsCandidate == bestCode)
            {
                _dcsCandidateHits++;
            }
            else
            {
                _dcsCandidate = bestCode;
                _dcsCandidateHits = 1;
            }

            _dcsMisses = 0;
            if (_dcsCandidateHits >= 2)
            {
                DetectedDcsCode = DcsCodec.FormatCode(bestCode);
                DetectedDcsInverted = bestInverted;
                DetectedCtcssHz = 0;
                _ctcssCandidate = 0;
                _ctcssCandidateHits = 0;
            }
        }
        else
        {
            RegisterDcsMiss();
        }
    }

    private void RegisterDcsMiss()
    {
        _dcsCandidateHits = 0;
        if (DetectedDcsCode.Length == 0) return;
        _dcsMisses++;
        if (_dcsMisses >= 2)
        {
            DetectedDcsCode = string.Empty;
            DetectedDcsInverted = false;
            _dcsMisses = 0;
            _dcsCandidate = 0;
        }
    }
}
