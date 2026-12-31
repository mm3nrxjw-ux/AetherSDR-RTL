namespace AetherSdr.Core.Dsp;

public sealed class Biquad
{
    private double _b0, _b1, _b2, _a1, _a2;
    private double _z1, _z2;

    public static Biquad LowPass(double cutoffHz, double sampleRate, double q = 0.7071067811865476)
    {
        var biquad = new Biquad();
        biquad.SetLowPass(cutoffHz, sampleRate, q);
        return biquad;
    }

    public static Biquad HighPass(double cutoffHz, double sampleRate, double q = 0.7071067811865476)
    {
        var biquad = new Biquad();
        biquad.SetHighPass(cutoffHz, sampleRate, q);
        return biquad;
    }

    public static Biquad Notch(double centerHz, double sampleRate, double q = 8.0)
    {
        var biquad = new Biquad();
        biquad.SetNotch(centerHz, sampleRate, q);
        return biquad;
    }

    public void SetLowPass(double cutoffHz, double sampleRate, double q = 0.7071067811865476)
    {
        var (w0, cos, sin, alpha) = Prewarp(cutoffHz, sampleRate, q);
        var a0 = 1.0 + alpha;
        _b0 = ((1.0 - cos) * 0.5) / a0;
        _b1 = (1.0 - cos) / a0;
        _b2 = _b0;
        _a1 = (-2.0 * cos) / a0;
        _a2 = (1.0 - alpha) / a0;
        _ = w0;
    }

    public void SetHighPass(double cutoffHz, double sampleRate, double q = 0.7071067811865476)
    {
        var (_, cos, _, alpha) = Prewarp(cutoffHz, sampleRate, q);
        var a0 = 1.0 + alpha;
        _b0 = ((1.0 + cos) * 0.5) / a0;
        _b1 = -(1.0 + cos) / a0;
        _b2 = _b0;
        _a1 = (-2.0 * cos) / a0;
        _a2 = (1.0 - alpha) / a0;
    }

    public void SetNotch(double centerHz, double sampleRate, double q = 8.0)
    {
        var (_, cos, _, alpha) = Prewarp(centerHz, sampleRate, q);
        var a0 = 1.0 + alpha;
        _b0 = 1.0 / a0;
        _b1 = (-2.0 * cos) / a0;
        _b2 = 1.0 / a0;
        _a1 = (-2.0 * cos) / a0;
        _a2 = (1.0 - alpha) / a0;
    }

    public static Biquad Peaking(double centerHz, double sampleRate, double gainDb, double q = 1.4)
    {
        var biquad = new Biquad();
        biquad.SetPeaking(centerHz, sampleRate, gainDb, q);
        return biquad;
    }

    public void SetPeaking(double centerHz, double sampleRate, double gainDb, double q = 1.4)
    {
        var gain = double.IsFinite(gainDb) ? gainDb : 0.0;
        if (Math.Abs(gain) < 0.0001)
        {
            SetIdentity();
            return;
        }

        var (_, cos, _, alpha) = Prewarp(centerHz, sampleRate, Math.Max(q, 0.01));
        var a = Math.Pow(10.0, gain / 40.0);
        var a0 = 1.0 + alpha / a;
        _b0 = (1.0 + alpha * a) / a0;
        _b1 = (-2.0 * cos) / a0;
        _b2 = (1.0 - alpha * a) / a0;
        _a1 = (-2.0 * cos) / a0;
        _a2 = (1.0 - alpha / a) / a0;
    }

    public void SetIdentity()
    {
        _b0 = 1.0;
        _b1 = 0.0;
        _b2 = 0.0;
        _a1 = 0.0;
        _a2 = 0.0;
    }

    public void Reset() => _z1 = _z2 = 0.0;

    public float Process(float input)
    {
        var x = input;
        var y = _b0 * x + _z1;
        _z1 = _b1 * x - _a1 * y + _z2;
        _z2 = _b2 * x - _a2 * y;
        return (float)y;
    }

    private static (double W0, double Cos, double Sin, double Alpha) Prewarp(double frequencyHz, double sampleRate, double q)
    {
        var w0 = 2.0 * Math.PI * Math.Clamp(frequencyHz, 1.0, sampleRate * 0.499) / sampleRate;
        var cos = Math.Cos(w0);
        var sin = Math.Sin(w0);
        var alpha = sin / (2.0 * q);
        return (w0, cos, sin, alpha);
    }
}

public sealed class BiquadCascade
{
    private readonly Biquad[] _stages;

    public BiquadCascade(params Biquad[] stages)
    {
        _stages = stages;
    }

    public static BiquadCascade ButterworthLowPass(int order, double cutoffHz, double sampleRate)
    {
        if (order < 2 || order % 2 != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(order), "Butterworth order must be an even number >= 2.");
        }

        var stages = new Biquad[order / 2];
        for (var k = 0; k < stages.Length; k++)
        {
            var q = 1.0 / (2.0 * Math.Cos(Math.PI * (2 * k + 1) / (2.0 * order)));
            stages[k] = Biquad.LowPass(cutoffHz, sampleRate, q);
        }

        return new BiquadCascade(stages);
    }

    public static BiquadCascade ButterworthHighPass(int order, double cutoffHz, double sampleRate)
    {
        if (order < 2 || order % 2 != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(order), "Butterworth order must be an even number >= 2.");
        }

        var stages = new Biquad[order / 2];
        for (var k = 0; k < stages.Length; k++)
        {
            var q = 1.0 / (2.0 * Math.Cos(Math.PI * (2 * k + 1) / (2.0 * order)));
            stages[k] = Biquad.HighPass(cutoffHz, sampleRate, q);
        }

        return new BiquadCascade(stages);
    }

    public void Reset()
    {
        foreach (var stage in _stages)
        {
            stage.Reset();
        }
    }

    public float Process(float input)
    {
        var value = input;
        for (var i = 0; i < _stages.Length; i++)
        {
            value = _stages[i].Process(value);
        }

        return value;
    }
}

public sealed class OnePoleLowPass
{
    private readonly double _alpha;
    private double _state;

    public OnePoleLowPass(double cutoffHz, double sampleRate)
    {
        var dt = 1.0 / sampleRate;
        var rc = 1.0 / (2.0 * Math.PI * cutoffHz);
        _alpha = dt / (rc + dt);
    }

    public void Reset() => _state = 0.0;

    public float Process(float input)
    {
        _state += _alpha * (input - _state);
        return (float)_state;
    }
}
