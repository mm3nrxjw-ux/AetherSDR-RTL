namespace AetherSdr.Core.Dsp;

public enum AgcMode
{
    Off,
    Fast,
    Medium,
    Slow,
}

/// <summary>Linked stereo audio AGC with selectable attack/release speed and a soft clamp.</summary>
public sealed class AudioAgc
{
    private double _gain = 1.0;

    public double TargetRms { get; set; } = 0.12;

    public double Gain => _gain;

    public void Reset() => _gain = 1.0;

    public void Process(Span<float> left, Span<float> right, int frames, bool active, AgcMode mode = AgcMode.Medium)
    {
        if (frames <= 0) return;

        if (mode == AgcMode.Off)
        {
            _gain = 1.0;
            return;
        }

        if (active)
        {
            double sum = 0.0;
            for (var i = 0; i < frames; i++)
            {
                sum += left[i] * left[i] + right[i] * right[i];
            }

            var rms = Math.Sqrt(sum / (2.0 * frames));
            if (rms > 1e-5)
            {
                var target = Math.Clamp(TargetRms / rms, 0.05, 40.0);
                var (attack, release) = mode switch
                {
                    AgcMode.Fast => (0.45, 0.12),
                    AgcMode.Slow => (0.12, 0.008),
                    _ => (0.25, 0.03),
                };
                var coefficient = target < _gain ? attack : release;
                _gain += (target - _gain) * coefficient;
            }
        }

        var gain = (float)_gain;
        for (var i = 0; i < frames; i++)
        {
            left[i] = Math.Clamp(left[i] * gain, -0.98f, 0.98f);
            right[i] = Math.Clamp(right[i] * gain, -0.98f, 0.98f);
        }
    }
}
