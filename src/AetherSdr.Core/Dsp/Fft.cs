namespace AetherSdr.Core.Dsp;

/// <summary>
/// Fixed-size radix-2 FFT spectrum analyser for interleaved unsigned 8-bit RTL-SDR IQ data.
/// Output is fft-shifted (index 0 = -Fs/2, index N/2 = DC) and expressed in dBFS where a
/// full-scale complex tone reads 0 dBFS.
/// </summary>
public sealed class SpectrumAnalyzer
{
    private readonly int _size;
    private readonly FftWindow _windowType;
    private readonly float[] _window;
    private readonly float[] _re;
    private readonly float[] _im;
    private readonly int[] _bitReverse;
    private readonly float[] _cos;
    private readonly float[] _sin;
    private readonly float _normalisation;

    public SpectrumAnalyzer(int size = FftPolicy.DefaultSize, FftWindow window = FftWindow.Hann)
    {
        if (size < 16 || (size & (size - 1)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(size), "FFT size must be a power of two >= 16.");
        }

        _size = size;
        _windowType = FftPolicy.NormalizeWindow(window);
        _window = FftPolicy.CreateWindow(_windowType, size);
        _re = new float[size];
        _im = new float[size];
        _bitReverse = new int[size];
        _cos = new float[size / 2];
        _sin = new float[size / 2];

        var coherentGain = 0.0;
        for (var n = 0; n < size; n++)
        {
            coherentGain += _window[n];
        }

        if (coherentGain < 1e-9) coherentGain = 1.0;

        var bits = (int)Math.Log2(size);
        for (var i = 0; i < size; i++)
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

        for (var i = 0; i < size / 2; i++)
        {
            var angle = -2.0 * Math.PI * i / size;
            _cos[i] = (float)Math.Cos(angle);
            _sin[i] = (float)Math.Sin(angle);
        }

        _normalisation = (float)(1.0 / (coherentGain * coherentGain));
    }

    public int Size => _size;

    public FftWindow Window => _windowType;

    public void Compute(ReadOnlySpan<byte> rawIq, Span<float> powerDb, bool swapIq = false, DcOffsetCorrection dcOffset = default, IqImbalanceCorrection iqImbalance = default, bool invertSpectrum = false)
    {
        if (powerDb.Length < _size)
        {
            throw new ArgumentException("Destination is smaller than the FFT size.", nameof(powerDb));
        }

        ComputePower(rawIq, powerDb, swapIq, dcOffset, iqImbalance, invertSpectrum);
        for (var i = 0; i < _size; i++)
        {
            var db = 10f * MathF.Log10(powerDb[i] + 1e-20f);
            if (db < -140f) db = -140f;
            if (db > 12f) db = 12f;
            powerDb[i] = db;
        }
    }

    public void ComputePower(ReadOnlySpan<byte> rawIq, Span<float> power, bool swapIq = false, DcOffsetCorrection dcOffset = default, IqImbalanceCorrection iqImbalance = default, bool invertSpectrum = false)
    {
        if (power.Length < _size)
        {
            throw new ArgumentException("Destination is smaller than the FFT size.", nameof(power));
        }

        if (rawIq.Length < _size * 2)
        {
            throw new ArgumentException("IQ input is shorter than the FFT size.", nameof(rawIq));
        }

        var start = rawIq.Length - _size * 2;
        var iOffset = swapIq ? 1 : 0;
        var qOffset = swapIq ? 0 : 1;
        var iCorrection = swapIq ? dcOffset.QOffset : dcOffset.IOffset;
        var qCorrection = swapIq ? dcOffset.IOffset : dcOffset.QOffset;
        var correctIq = iqImbalance.Active;
        var qGain = iqImbalance.QGain;
        var cross = iqImbalance.Cross;
        for (var n = 0; n < _size; n++)
        {
            var idx = start + n * 2;
            var i = (rawIq[idx + iOffset] - 127.5f - (float)iCorrection) * (1f / 127.5f);
            var q = (rawIq[idx + qOffset] - 127.5f - (float)qCorrection) * (1f / 127.5f);
            if (correctIq) q = q * qGain - i * cross;
            if (invertSpectrum) q = -q;
            var w = _window[n];
            _re[n] = i * w;
            _im[n] = q * w;
        }

        for (var i = 0; i < _size; i++)
        {
            var j = _bitReverse[i];
            if (j > i)
            {
                (_re[i], _re[j]) = (_re[j], _re[i]);
                (_im[i], _im[j]) = (_im[j], _im[i]);
            }
        }

        for (var length = 2; length <= _size; length <<= 1)
        {
            var half = length >> 1;
            var step = _size / length;
            for (var block = 0; block < _size; block += length)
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

        var halfSize = _size / 2;
        for (var k = 0; k < _size; k++)
        {
            var magnitudeSquared = _re[k] * _re[k] + _im[k] * _im[k];
            var normalized = magnitudeSquared * _normalisation;
            var shifted = k < halfSize ? k + halfSize : k - halfSize;
            power[shifted] = normalized;
        }
    }
}
