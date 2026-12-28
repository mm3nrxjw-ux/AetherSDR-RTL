namespace AetherSdr.Core.Dsp;

public static class FirDesign
{
    public static float[] LowPass(double cutoffHz, double sampleRate, int taps)
    {
        if (taps < 3)
        {
            throw new ArgumentOutOfRangeException(nameof(taps));
        }

        var fc = Math.Clamp(cutoffHz / sampleRate, 1e-5, 0.499);
        var h = new float[taps];
        var middle = (taps - 1) / 2.0;
        double sum = 0.0;

        for (var n = 0; n < taps; n++)
        {
            var x = n - middle;
            var sinc = Math.Abs(x) < 1e-9 ? 1.0 : Math.Sin(2.0 * Math.PI * fc * x) / (2.0 * Math.PI * fc * x);
            var window = 0.42
                         - 0.5 * Math.Cos(2.0 * Math.PI * n / (taps - 1))
                         + 0.08 * Math.Cos(4.0 * Math.PI * n / (taps - 1));
            var value = 2.0 * fc * sinc * window;
            h[n] = (float)value;
            sum += value;
        }

        if (Math.Abs(sum) > 1e-12)
        {
            for (var n = 0; n < taps; n++)
            {
                h[n] = (float)(h[n] / sum);
            }
        }

        return h;
    }
}

/// <summary>Real FIR filter with a double-length history buffer for branch-free convolution.</summary>
public sealed class RealFir
{
    private readonly float[] _hRev;
    private readonly float[] _history;
    private readonly int _length;
    private int _pos;

    public RealFir(float[] taps)
    {
        _length = taps.Length;
        _hRev = new float[_length];
        for (var i = 0; i < _length; i++)
        {
            _hRev[i] = taps[_length - 1 - i];
        }

        _history = new float[_length * 2];
    }

    public void Reset()
    {
        Array.Clear(_history);
        _pos = 0;
    }

    public float Process(float input)
    {
        _history[_pos] = input;
        _history[_pos + _length] = input;
        _pos++;
        if (_pos == _length) _pos = 0;

        var sum = 0f;
        var h = _hRev;
        var hist = _history;
        var offset = _pos;
        for (var j = 0; j < _length; j++)
        {
            sum += h[j] * hist[offset + j];
        }

        return sum;
    }
}

/// <summary>Complex FIR low-pass filter (same real taps applied to I and Q).</summary>
public sealed class ComplexFir
{
    private readonly float[] _hRev;
    private readonly float[] _historyI;
    private readonly float[] _historyQ;
    private readonly int _length;
    private int _pos;

    public ComplexFir(float[] taps)
    {
        _length = taps.Length;
        _hRev = new float[_length];
        for (var i = 0; i < _length; i++)
        {
            _hRev[i] = taps[_length - 1 - i];
        }

        _historyI = new float[_length * 2];
        _historyQ = new float[_length * 2];
    }

    public void Reset()
    {
        Array.Clear(_historyI);
        Array.Clear(_historyQ);
        _pos = 0;
    }

    public void Process(float inputI, float inputQ, out float outputI, out float outputQ)
    {
        _historyI[_pos] = inputI;
        _historyI[_pos + _length] = inputI;
        _historyQ[_pos] = inputQ;
        _historyQ[_pos + _length] = inputQ;
        _pos++;
        if (_pos == _length) _pos = 0;

        var sumI = 0f;
        var sumQ = 0f;
        var h = _hRev;
        var histI = _historyI;
        var histQ = _historyQ;
        var offset = _pos;
        for (var j = 0; j < _length; j++)
        {
            var coeff = h[j];
            sumI += coeff * histI[offset + j];
            sumQ += coeff * histQ[offset + j];
        }

        outputI = sumI;
        outputQ = sumQ;
    }
}

/// <summary>Polyphase decimating FIR for complex IQ streams.</summary>
public sealed class PolyphaseDecimator
{
    private readonly float[] _hRev;
    private readonly float[] _historyI;
    private readonly float[] _historyQ;
    private readonly int _length;
    private readonly int _decimation;
    private int _pos;
    private int _phase;

    public PolyphaseDecimator(double cutoffHz, double inputRate, int decimation, int tapsPerPhase = 8)
    {
        if (decimation < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(decimation));
        }

        _decimation = decimation;
        _length = Math.Max(8, decimation * tapsPerPhase);
        var taps = FirDesign.LowPass(cutoffHz, inputRate, _length);
        _hRev = new float[_length];
        for (var i = 0; i < _length; i++)
        {
            _hRev[i] = taps[_length - 1 - i];
        }

        _historyI = new float[_length * 2];
        _historyQ = new float[_length * 2];
    }

    public int Decimation => _decimation;

    public void Reset()
    {
        Array.Clear(_historyI);
        Array.Clear(_historyQ);
        _pos = 0;
        _phase = 0;
    }

    public int Process(ReadOnlySpan<float> inputI, ReadOnlySpan<float> inputQ, Span<float> outputI, Span<float> outputQ)
    {
        var count = 0;
        var h = _hRev;
        var histI = _historyI;
        var histQ = _historyQ;
        var length = _length;
        var decimation = _decimation;

        for (var n = 0; n < inputI.Length; n++)
        {
            var i = inputI[n];
            var q = inputQ[n];
            histI[_pos] = i;
            histI[_pos + length] = i;
            histQ[_pos] = q;
            histQ[_pos + length] = q;
            _pos++;
            if (_pos == length) _pos = 0;

            _phase++;
            if (_phase < decimation) continue;
            _phase = 0;

            var sumI = 0f;
            var sumQ = 0f;
            var offset = _pos;
            for (var j = 0; j < length; j++)
            {
                var coeff = h[j];
                sumI += coeff * histI[offset + j];
                sumQ += coeff * histQ[offset + j];
            }

            outputI[count] = sumI;
            outputQ[count] = sumQ;
            count++;
        }

        return count;
    }
}

/// <summary>Polyphase decimating FIR for real audio streams.</summary>
public sealed class RealDecimator
{
    private readonly float[] _hRev;
    private readonly float[] _history;
    private readonly int _length;
    private readonly int _decimation;
    private int _pos;
    private int _phase;

    public RealDecimator(double cutoffHz, double inputRate, int decimation, int tapsPerPhase = 8)
    {
        if (decimation < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(decimation));
        }

        _decimation = decimation;
        _length = Math.Max(8, decimation * tapsPerPhase);
        var taps = FirDesign.LowPass(cutoffHz, inputRate, _length);
        _hRev = new float[_length];
        for (var i = 0; i < _length; i++)
        {
            _hRev[i] = taps[_length - 1 - i];
        }

        _history = new float[_length * 2];
    }

    public int Decimation => _decimation;

    public void Reset()
    {
        Array.Clear(_history);
        _pos = 0;
        _phase = 0;
    }

    public int Process(ReadOnlySpan<float> input, Span<float> output)
    {
        var count = 0;
        var h = _hRev;
        var hist = _history;
        var length = _length;
        var decimation = _decimation;

        for (var n = 0; n < input.Length; n++)
        {
            var x = input[n];
            hist[_pos] = x;
            hist[_pos + length] = x;
            _pos++;
            if (_pos == length) _pos = 0;

            _phase++;
            if (_phase < decimation) continue;
            _phase = 0;

            var sum = 0f;
            var offset = _pos;
            for (var j = 0; j < length; j++)
            {
                sum += h[j] * hist[offset + j];
            }

            output[count++] = sum;
        }

        return count;
    }
}
