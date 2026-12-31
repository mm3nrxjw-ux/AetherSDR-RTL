namespace AetherSdr.Core.Dsp;

public sealed class NoiseBlanker
{
    private float _envelope;
    private int _blankRemaining;
    private float _holdL;
    private float _holdR;

    public void Process(Span<float> left, Span<float> right, int frames, double level)
    {
        var aggressiveness = Math.Clamp(level, 0.0, 100.0) / 100.0;
        var thresholdFactor = 4.0 - aggressiveness * 3.0;
        for (var i = 0; i < frames; i++)
        {
            var l = left[i];
            var r = right[i];
            var peak = Math.Max(Math.Abs(l), Math.Abs(r));
            if (_blankRemaining > 0)
            {
                left[i] = _holdL;
                right[i] = _holdR;
                _blankRemaining--;
                continue;
            }

            if (_envelope > 0.0005f && peak > _envelope * thresholdFactor)
            {
                _blankRemaining = 6;
                left[i] = _holdL;
                right[i] = _holdR;
                continue;
            }

            _holdL = l;
            _holdR = r;
            var coefficient = peak > _envelope ? 0.02f : 0.0005f;
            _envelope += (peak - _envelope) * coefficient;
        }
    }

    public void Reset()
    {
        _envelope = 0f;
        _blankRemaining = 0;
        _holdL = 0f;
        _holdR = 0f;
    }
}

public sealed class AnlLimiter
{
    private float _gain = 1f;

    public void Process(Span<float> left, Span<float> right, int frames, double level)
    {
        var aggressiveness = Math.Clamp(level, 0.0, 100.0) / 100.0;
        var threshold = 0.9 - aggressiveness * 0.8;
        for (var i = 0; i < frames; i++)
        {
            var l = left[i];
            var r = right[i];
            var peak = Math.Max(Math.Abs(l), Math.Abs(r));
            var target = peak > threshold ? (float)(threshold / peak) : 1f;
            _gain += (target - _gain) * (target < _gain ? 0.5f : 0.001f);
            left[i] = l * _gain;
            right[i] = r * _gain;
        }
    }

    public void Reset()
    {
        _gain = 1f;
    }
}

public sealed class AutoNotch
{
    private const int FftSize = 1024;
    private readonly double _sampleRate;
    private readonly float[] _window = new float[FftSize];
    private readonly float[] _re = new float[FftSize];
    private readonly float[] _im = new float[FftSize];
    private readonly int[] _bitReverse = new int[FftSize];
    private readonly float[] _cos = new float[FftSize / 2];
    private readonly float[] _sin = new float[FftSize / 2];
    private readonly float[] _buffer = new float[FftSize];
    private readonly Biquad _notchL;
    private readonly Biquad _notchR;
    private int _bufferIndex;
    private double _notchFrequencyHz = 1000.0;
    private bool _active;
    private int _noToneCount;

    public AutoNotch(double sampleRate)
    {
        _sampleRate = sampleRate;
        _notchL = Biquad.Notch(_notchFrequencyHz, sampleRate, 8.0);
        _notchR = Biquad.Notch(_notchFrequencyHz, sampleRate, 8.0);
        for (var n = 0; n < FftSize; n++)
        {
            _window[n] = 0.5f - 0.5f * MathF.Cos(2f * MathF.PI * n / FftSize);
        }

        var bits = (int)Math.Log2(FftSize);
        for (var i = 0; i < FftSize; i++)
        {
            var value = i;
            var reversed = 0;
            for (var b = 0; b < bits; b++)
            {
                reversed = (reversed << 1) | (value & 1);
                value >>= 1;
            }

            _bitReverse[i] = reversed;
        }

        for (var i = 0; i < FftSize / 2; i++)
        {
            var angle = -2.0 * Math.PI * i / FftSize;
            _cos[i] = (float)Math.Cos(angle);
            _sin[i] = (float)Math.Sin(angle);
        }
    }

    public double NotchFrequencyHz => _notchFrequencyHz;

    public bool IsActive => _active;

    public void Process(Span<float> left, Span<float> right, int frames, double level)
    {
        var depth = (float)(Math.Clamp(level, 0.0, 100.0) / 100.0);
        if (depth <= 0.001f) return;

        for (var i = 0; i < frames; i++)
        {
            _buffer[_bufferIndex++] = (left[i] + right[i]) * 0.5f;
            if (_bufferIndex >= FftSize)
            {
                Analyze();
                _bufferIndex = 0;
            }

            if (_active)
            {
                var l = left[i];
                var r = right[i];
                left[i] = l + (_notchL.Process(l) - l) * depth;
                right[i] = r + (_notchR.Process(r) - r) * depth;
            }
        }
    }

    public void Reset()
    {
        _bufferIndex = 0;
        _active = false;
        _noToneCount = 0;
        _notchFrequencyHz = 1000.0;
        _notchL.SetNotch(_notchFrequencyHz, _sampleRate, 8.0);
        _notchR.SetNotch(_notchFrequencyHz, _sampleRate, 8.0);
        _notchL.Reset();
        _notchR.Reset();
    }

    private void Analyze()
    {
        for (var n = 0; n < FftSize; n++)
        {
            _re[n] = _buffer[n] * _window[n];
            _im[n] = 0f;
        }

        for (var i = 0; i < FftSize; i++)
        {
            var j = _bitReverse[i];
            if (j > i)
            {
                (_re[i], _re[j]) = (_re[j], _re[i]);
                (_im[i], _im[j]) = (_im[j], _im[i]);
            }
        }

        for (var length = 2; length <= FftSize; length <<= 1)
        {
            var half = length >> 1;
            var step = FftSize / length;
            for (var block = 0; block < FftSize; block += length)
            {
                for (var k = 0; k < half; k++)
                {
                    var twiddle = k * step;
                    var wr = _cos[twiddle];
                    var wi = _sin[twiddle];
                    var a = block + k;
                    var b = a + half;
                    var tr = _re[b] * wr - _im[b] * wi;
                    var ti = _re[b] * wi + _im[b] * wr;
                    _re[b] = _re[a] - tr;
                    _im[b] = _im[a] - ti;
                    _re[a] += tr;
                    _im[a] += ti;
                }
            }
        }

        var minBin = Math.Max(1, (int)(300.0 * FftSize / _sampleRate));
        var maxBin = Math.Min(FftSize / 2 - 1, (int)(4000.0 * FftSize / _sampleRate));
        var maxMagnitude = 0.0;
        var maxIndex = minBin;
        var sum = 0.0;
        for (var k = minBin; k <= maxBin; k++)
        {
            var magnitude = Math.Sqrt(_re[k] * _re[k] + _im[k] * _im[k]);
            sum += magnitude;
            if (magnitude > maxMagnitude)
            {
                maxMagnitude = magnitude;
                maxIndex = k;
            }
        }

        var average = sum / Math.Max(1, maxBin - minBin + 1);
        if (maxMagnitude > average * 2.5 && maxMagnitude > 0.002)
        {
            var frequency = maxIndex * _sampleRate / FftSize;
            if (Math.Abs(frequency - _notchFrequencyHz) > 15.0)
            {
                _notchFrequencyHz = frequency;
                _notchL.SetNotch(_notchFrequencyHz, _sampleRate, 8.0);
                _notchR.SetNotch(_notchFrequencyHz, _sampleRate, 8.0);
            }

            _active = true;
            _noToneCount = 0;
        }
        else
        {
            _noToneCount++;
            if (_noToneCount > 8)
            {
                _active = false;
            }
        }
    }
}

public sealed class NoiseReductionChain
{
    private readonly NoiseBlanker _nb = new();
    private readonly AnlLimiter _anl = new();
    private readonly Biquad _notchL = Biquad.Notch(1000.0, Demodulator.AudioSampleRate, 8.0);
    private readonly Biquad _notchR = Biquad.Notch(1000.0, Demodulator.AudioSampleRate, 8.0);
    private readonly AutoNotch _autoNotch = new(Demodulator.AudioSampleRate);
    private readonly SpectralNoiseReducer _spectralNr = new();
    private readonly AdaptiveNoiseFilter _adaptiveFilter = new();
    private bool _nbEnabled;
    private double _nbLevel = 50.0;
    private bool _anlEnabled;
    private double _anlLevel = 50.0;
    private bool _notchEnabled;
    private double _notchFrequencyHz = 1000.0;
    private bool _autoNotchEnabled;
    private double _autoNotchLevel = 50.0;
    private bool _spectralNrEnabled;
    private SpectralNoiseReductionMode _spectralNrMode = SpectralNoiseReductionMode.Wiener;
    private double _spectralNrStrength = SpectralNoiseReductionPolicy.DefaultStrength;
    private bool _adaptiveFilterEnabled;
    private AdaptiveFilterMode _adaptiveFilterMode = AdaptiveFilterMode.Lms;
    private double _adaptiveFilterStrength = AdaptiveFilterPolicy.DefaultStrength;

    public void Configure(
        bool nbEnabled,
        double nbLevel,
        bool anlEnabled,
        double anlLevel,
        bool notchEnabled,
        double notchFrequencyHz,
        bool autoNotchEnabled,
        double autoNotchLevel,
        bool spectralNrEnabled = false,
        SpectralNoiseReductionMode spectralNrMode = SpectralNoiseReductionMode.Wiener,
        double spectralNrStrength = SpectralNoiseReductionPolicy.DefaultStrength,
        bool adaptiveFilterEnabled = false,
        AdaptiveFilterMode adaptiveFilterMode = AdaptiveFilterMode.Lms,
        double adaptiveFilterStrength = AdaptiveFilterPolicy.DefaultStrength)
    {
        _nbEnabled = nbEnabled;
        _nbLevel = nbLevel;
        _anlEnabled = anlEnabled;
        _anlLevel = anlLevel;
        _notchEnabled = notchEnabled;
        var frequency = Math.Clamp(notchFrequencyHz, 50.0, 5000.0);
        if (Math.Abs(frequency - _notchFrequencyHz) > 0.5)
        {
            _notchFrequencyHz = frequency;
            _notchL.SetNotch(frequency, Demodulator.AudioSampleRate, 8.0);
            _notchR.SetNotch(frequency, Demodulator.AudioSampleRate, 8.0);
        }

        _autoNotchEnabled = autoNotchEnabled;
        _autoNotchLevel = autoNotchLevel;
        _spectralNrEnabled = spectralNrEnabled;
        _spectralNrMode = SpectralNoiseReductionPolicy.NormalizeMode(spectralNrMode);
        _spectralNrStrength = SpectralNoiseReductionPolicy.NormalizeStrength(spectralNrStrength);
        _spectralNr.Configure(_spectralNrEnabled, _spectralNrMode, _spectralNrStrength);
        _adaptiveFilterEnabled = adaptiveFilterEnabled;
        _adaptiveFilterMode = AdaptiveFilterPolicy.NormalizeMode(adaptiveFilterMode);
        _adaptiveFilterStrength = AdaptiveFilterPolicy.NormalizeStrength(adaptiveFilterStrength);
        _adaptiveFilter.Configure(_adaptiveFilterEnabled, _adaptiveFilterMode, _adaptiveFilterStrength);
    }

    public void Process(Span<float> left, Span<float> right, int frames)
    {
        if (_nbEnabled) _nb.Process(left, right, frames, _nbLevel);
        if (_anlEnabled) _anl.Process(left, right, frames, _anlLevel);
        if (_notchEnabled)
        {
            for (var i = 0; i < frames; i++)
            {
                left[i] = _notchL.Process(left[i]);
                right[i] = _notchR.Process(right[i]);
            }
        }

        if (_autoNotchEnabled) _autoNotch.Process(left, right, frames, _autoNotchLevel);
        if (_adaptiveFilterEnabled) _adaptiveFilter.Process(left, right, frames);
        if (_spectralNrEnabled) _spectralNr.Process(left, right, frames);
    }

    public void Reset()
    {
        _nb.Reset();
        _anl.Reset();
        _notchL.Reset();
        _notchR.Reset();
        _autoNotch.Reset();
        _adaptiveFilter.Reset();
        _spectralNr.Reset();
    }
}
