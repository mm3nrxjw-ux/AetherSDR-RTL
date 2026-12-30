namespace AetherSdr.Core.Dsp;

public static class FmNoiseReductionPolicy
{
    public const double DefaultPercent = 0.0;
    public const double MinPercent = 0.0;
    public const double MaxPercent = 100.0;

    public static double NormalizePercent(double percent) =>
        double.IsFinite(percent) ? Math.Clamp(percent, MinPercent, MaxPercent) : DefaultPercent;

    public static double ToStrength(double percent) => NormalizePercent(percent) / 100.0;
}

/// <summary>
/// FM audio noise reduction: a strength-controlled high-cut filter plus an adaptive impulse blanker.
/// Strength 0 bypasses the processor completely.
/// </summary>
public sealed class FmNoiseReduction
{
    private const double SampleRate = 48000.0;

    private double _strength = -1.0;
    private BiquadCascade? _lowPassL;
    private BiquadCascade? _lowPassR;
    private double _avgL;
    private double _avgR;
    private double _prevL;
    private double _prevR;

    public double Strength => Math.Max(0.0, _strength);

    public void Configure(double strength)
    {
        var normalized = double.IsFinite(strength) ? Math.Clamp(strength, 0.0, 1.0) : 0.0;
        if (Math.Abs(normalized - _strength) < 0.0005) return;
        _strength = normalized;
        if (_strength <= 0.0)
        {
            Reset();
            return;
        }

        var cutoff = 15000.0 - 12000.0 * _strength;
        _lowPassL = BiquadCascade.ButterworthLowPass(4, cutoff, SampleRate);
        _lowPassR = BiquadCascade.ButterworthLowPass(4, cutoff, SampleRate);
        _avgL = 0.0;
        _avgR = 0.0;
        _prevL = 0.0;
        _prevR = 0.0;
    }

    public void Reset()
    {
        _lowPassL?.Reset();
        _lowPassR?.Reset();
        _avgL = 0.0;
        _avgR = 0.0;
        _prevL = 0.0;
        _prevR = 0.0;
    }

    public void Process(Span<float> left, Span<float> right, int frames)
    {
        if (frames <= 0 || _strength <= 0.0) return;
        if (_lowPassL == null || _lowPassR == null) return;
        if (frames > left.Length) frames = left.Length;
        if (frames > right.Length) frames = right.Length;

        var diffFactor = 6.0 - 3.5 * _strength;
        for (var i = 0; i < frames; i++)
        {
            var l = Blank(left[i], ref _avgL, ref _prevL, diffFactor);
            var r = Blank(right[i], ref _avgR, ref _prevR, diffFactor);
            left[i] = _lowPassL.Process(l);
            right[i] = _lowPassR.Process(r);
        }
    }

    private static float Blank(float input, ref double avg, ref double prev, double diffFactor)
    {
        var abs = Math.Abs(input);
        var diff = Math.Abs(input - prev);
        var diffThreshold = Math.Max(0.2, avg * diffFactor);
        var spikeThreshold = Math.Max(0.25, avg * 2.5);
        var output = input;
        if (diff > diffThreshold && abs > spikeThreshold)
        {
            output = (float)prev;
        }

        avg += (Math.Abs(output) - avg) * 0.001;
        prev = output;
        return output;
    }
}
