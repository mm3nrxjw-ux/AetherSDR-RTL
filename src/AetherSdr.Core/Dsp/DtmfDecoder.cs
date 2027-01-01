namespace AetherSdr.Core.Dsp;

public sealed class DtmfDecoder
{
    private static readonly double[] LowFrequencies = { 697.0, 770.0, 852.0, 941.0 };
    private static readonly double[] HighFrequencies = { 1209.0, 1336.0, 1477.0, 1633.0 };
    private static readonly char[,] Keys =
    {
        { '1', '2', '3', 'A' },
        { '4', '5', '6', 'B' },
        { '7', '8', '9', 'C' },
        { '*', '0', '#', 'D' },
    };

    private readonly double _sampleRate;
    private readonly int _frameSize;
    private readonly float[] _frame;
    private readonly double[] _lowCoefficients;
    private readonly double[] _highCoefficients;
    private int _frameCount;
    private char _candidate;
    private int _stableFrames;
    private int _gapFrames;
    private bool _emitted;

    public DtmfDecoder(double sampleRate = Demodulator.AudioSampleRate)
    {
        _sampleRate = sampleRate > 0 && double.IsFinite(sampleRate) ? sampleRate : Demodulator.AudioSampleRate;
        _frameSize = Math.Max(64, (int)Math.Round(_sampleRate * 0.020));
        _frame = new float[_frameSize];
        _lowCoefficients = LowFrequencies.Select(f => 2.0 * Math.Cos(2.0 * Math.PI * f / _sampleRate)).ToArray();
        _highCoefficients = HighFrequencies.Select(f => 2.0 * Math.Cos(2.0 * Math.PI * f / _sampleRate)).ToArray();
    }

    public string Digits { get; private set; } = string.Empty;

    public char LastDigit { get; private set; }

    public int MaxDigits { get; set; } = 32;

    public void Clear()
    {
        Digits = string.Empty;
        LastDigit = '\0';
        _candidate = '\0';
        _stableFrames = 0;
        _gapFrames = 0;
        _emitted = false;
        _frameCount = 0;
    }

    public IReadOnlyList<char> Process(ReadOnlySpan<float> samples)
    {
        List<char>? detected = null;
        for (var i = 0; i < samples.Length; i++)
        {
            _frame[_frameCount++] = samples[i];
            if (_frameCount < _frameSize) continue;
            var digit = DetectFrame();
            _frameCount = 0;
            if (digit != '\0')
            {
                _gapFrames = 0;
                if (digit == _candidate)
                {
                    _stableFrames++;
                }
                else
                {
                    _candidate = digit;
                    _stableFrames = 1;
                    _emitted = false;
                }

                if (!_emitted && _stableFrames >= 2)
                {
                    _emitted = true;
                    LastDigit = digit;
                    Digits = (Digits + digit);
                    if (Digits.Length > Math.Max(1, MaxDigits)) Digits = Digits[^Math.Max(1, MaxDigits)..];
                    detected ??= new List<char>();
                    detected.Add(digit);
                }
            }
            else
            {
                _gapFrames++;
                if (_gapFrames >= 2)
                {
                    _candidate = '\0';
                    _stableFrames = 0;
                    _emitted = false;
                }
            }
        }

        return detected ?? (IReadOnlyList<char>)Array.Empty<char>();
    }

    private char DetectFrame()
    {
        double energy = 0.0;
        for (var i = 0; i < _frameSize; i++) energy += _frame[i] * _frame[i];
        var rms = Math.Sqrt(energy / _frameSize);
        if (rms < 0.015) return '\0';

        var lowBest = 0;
        var lowBestPower = 0.0;
        var lowSecondPower = 0.0;
        for (var i = 0; i < LowFrequencies.Length; i++)
        {
            var power = GoertzelPower(_lowCoefficients[i]);
            if (power > lowBestPower)
            {
                lowSecondPower = lowBestPower;
                lowBestPower = power;
                lowBest = i;
            }
            else if (power > lowSecondPower)
            {
                lowSecondPower = power;
            }
        }

        var highBest = 0;
        var highBestPower = 0.0;
        var highSecondPower = 0.0;
        for (var i = 0; i < HighFrequencies.Length; i++)
        {
            var power = GoertzelPower(_highCoefficients[i]);
            if (power > highBestPower)
            {
                highSecondPower = highBestPower;
                highBestPower = power;
                highBest = i;
            }
            else if (power > highSecondPower)
            {
                highSecondPower = power;
            }
        }

        var lowAmplitude = 2.0 * Math.Sqrt(Math.Max(0.0, lowBestPower)) / _frameSize;
        var highAmplitude = 2.0 * Math.Sqrt(Math.Max(0.0, highBestPower)) / _frameSize;
        if (lowAmplitude < 0.04 || highAmplitude < 0.04) return '\0';
        if (lowAmplitude < 0.35 * rms || highAmplitude < 0.35 * rms) return '\0';
        if (lowBestPower < 2.0 * lowSecondPower || highBestPower < 2.0 * highSecondPower) return '\0';
        return Keys[lowBest, highBest];
    }

    private double GoertzelPower(double coefficient)
    {
        double s1 = 0.0, s2 = 0.0;
        for (var i = 0; i < _frameSize; i++)
        {
            var s0 = _frame[i] + coefficient * s1 - s2;
            s2 = s1;
            s1 = s0;
        }

        return s1 * s1 + s2 * s2 - coefficient * s1 * s2;
    }
}
