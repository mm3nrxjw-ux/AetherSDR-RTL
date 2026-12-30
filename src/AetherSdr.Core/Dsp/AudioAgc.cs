namespace AetherSdr.Core.Dsp;

public enum AgcMode
{
    Off,
    Fast,
    Medium,
    Slow,
}

public sealed record AgcSettings(double TargetRms, double AttackMs, double ReleaseMs, double DecayMs);

public static class AgcPolicy
{
    public const double DefaultTargetPercent = 12.0;
    public const double MinTargetPercent = 1.0;
    public const double MaxTargetPercent = 50.0;
    public const double MinAttackMs = 1.0;
    public const double MaxAttackMs = 1000.0;
    public const double MinReleaseMs = 10.0;
    public const double MaxReleaseMs = 5000.0;
    public const double MinDecayMs = 10.0;
    public const double MaxDecayMs = 10000.0;

    public static double NormalizeTargetPercent(double percent) =>
        double.IsFinite(percent) ? Math.Clamp(percent, MinTargetPercent, MaxTargetPercent) : DefaultTargetPercent;

    public static double NormalizeTargetRms(double rms) =>
        double.IsFinite(rms) ? Math.Clamp(rms, MinTargetPercent / 100.0, MaxTargetPercent / 100.0) : DefaultTargetPercent / 100.0;

    public static double NormalizeAttackMs(double ms) =>
        double.IsFinite(ms) ? Math.Clamp(ms, MinAttackMs, MaxAttackMs) : 25.0;

    public static double NormalizeReleaseMs(double ms) =>
        double.IsFinite(ms) ? Math.Clamp(ms, MinReleaseMs, MaxReleaseMs) : 300.0;

    public static double NormalizeDecayMs(double ms) =>
        double.IsFinite(ms) ? Math.Clamp(ms, MinDecayMs, MaxDecayMs) : 500.0;

    public static AgcSettings Preset(AgcMode mode) => mode switch
    {
        AgcMode.Fast => new AgcSettings(DefaultTargetPercent / 100.0, 10.0, 80.0, 150.0),
        AgcMode.Slow => new AgcSettings(DefaultTargetPercent / 100.0, 80.0, 1200.0, 2000.0),
        _ => new AgcSettings(DefaultTargetPercent / 100.0, 25.0, 300.0, 500.0),
    };

    public static AgcSettings Normalize(double targetPercent, double attackMs, double releaseMs, double decayMs) =>
        new(NormalizeTargetPercent(targetPercent) / 100.0,
            NormalizeAttackMs(attackMs),
            NormalizeReleaseMs(releaseMs),
            NormalizeDecayMs(decayMs));
}

/// <summary>Linked stereo audio AGC with configurable target, attack, release, and decay plus a soft clamp.</summary>
public sealed class AudioAgc
{
    private const double SampleRate = 48000.0;
    private double _gain = 1.0;

    public double TargetRms { get; set; } = AgcPolicy.DefaultTargetPercent / 100.0;

    public double? AttackMs { get; set; }

    public double? ReleaseMs { get; set; }

    public double? DecayMs { get; set; }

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

        var preset = AgcPolicy.Preset(mode);
        var targetRms = AgcPolicy.NormalizeTargetRms(TargetRms);
        var attackMs = AgcPolicy.NormalizeAttackMs(AttackMs ?? preset.AttackMs);
        var releaseMs = AgcPolicy.NormalizeReleaseMs(ReleaseMs ?? preset.ReleaseMs);
        var decayMs = AgcPolicy.NormalizeDecayMs(DecayMs ?? preset.DecayMs);
        var blockSeconds = frames / SampleRate;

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
                var target = Math.Clamp(targetRms / rms, 0.05, 40.0);
                var coefficient = target < _gain
                    ? Coefficient(blockSeconds, attackMs)
                    : Coefficient(blockSeconds, releaseMs);
                _gain += (target - _gain) * coefficient;
            }
            else
            {
                _gain += (1.0 - _gain) * Coefficient(blockSeconds, decayMs);
            }
        }
        else
        {
            _gain += (1.0 - _gain) * Coefficient(blockSeconds, decayMs);
        }

        var gain = (float)_gain;
        for (var i = 0; i < frames; i++)
        {
            left[i] = Math.Clamp(left[i] * gain, -0.98f, 0.98f);
            right[i] = Math.Clamp(right[i] * gain, -0.98f, 0.98f);
        }
    }

    private static double Coefficient(double blockSeconds, double timeConstantMs)
    {
        var tau = Math.Max(0.001, timeConstantMs / 1000.0);
        return Math.Clamp(1.0 - Math.Exp(-blockSeconds / tau), 0.0, 1.0);
    }
}
