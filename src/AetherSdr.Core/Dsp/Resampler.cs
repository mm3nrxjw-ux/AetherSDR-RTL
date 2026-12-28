namespace AetherSdr.Core.Dsp;

/// <summary>Linear-interpolating resampler for arbitrary input/output rates.</summary>
public sealed class LinearResampler
{
    private readonly double _step;
    private double _nextPosition;
    private double _blockStart;
    private float _previous;

    public LinearResampler(double inputRate, double outputRate)
    {
        _step = inputRate / outputRate;
    }

    public void Reset()
    {
        _nextPosition = 0.0;
        _blockStart = 0.0;
        _previous = 0f;
    }

    public int Process(ReadOnlySpan<float> input, Span<float> output)
    {
        var n = input.Length;
        if (n == 0) return 0;

        var count = 0;
        var blockEnd = _blockStart + n;
        while (_nextPosition < blockEnd)
        {
            var relative = _nextPosition - _blockStart;
            var index = (int)relative;
            var fraction = (float)(relative - index);
            var a = index == 0 ? _previous : input[index - 1];
            var b = input[index];
            output[count++] = a + (b - a) * fraction;
            _nextPosition += _step;
        }

        _previous = input[n - 1];
        _blockStart = blockEnd;
        return count;
    }
}
