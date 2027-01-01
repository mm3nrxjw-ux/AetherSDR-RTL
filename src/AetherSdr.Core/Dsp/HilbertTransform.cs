namespace AetherSdr.Core.Dsp;

public sealed class HilbertTransform
{
    private readonly float[] _kernel;
    private readonly float[] _buffer;
    private int _position;

    public HilbertTransform(int length = 129)
    {
        var taps = Math.Max(5, length | 1);
        var center = taps / 2;
        _kernel = new float[taps];
        _buffer = new float[taps];
        for (var i = 0; i < taps; i++)
        {
            var offset = i - center;
            if ((offset & 1) == 0) continue;
            var window = 0.42 - 0.5 * Math.Cos(2.0 * Math.PI * i / (taps - 1)) + 0.08 * Math.Cos(4.0 * Math.PI * i / (taps - 1));
            _kernel[i] = (float)(2.0 / (Math.PI * offset) * window);
        }
    }

    public int DelaySamples => _kernel.Length / 2;

    public float Process(float sample, out float delayedSample)
    {
        var length = _kernel.Length;
        _buffer[_position] = sample;
        var sum = 0.0;
        var index = _position;
        for (var i = 0; i < length; i++)
        {
            sum += _kernel[i] * _buffer[index];
            index--;
            if (index < 0) index += length;
        }

        var delayedIndex = _position - DelaySamples;
        if (delayedIndex < 0) delayedIndex += length;
        delayedSample = _buffer[delayedIndex];
        _position++;
        if (_position >= length) _position = 0;
        return (float)sum;
    }

    public void Reset()
    {
        Array.Clear(_buffer);
        _position = 0;
    }
}
