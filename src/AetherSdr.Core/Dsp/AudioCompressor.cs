namespace AetherSdr.Core.Dsp;

/// <summary>Linked stereo feed-forward compressor/limiter with adjustable threshold, ratio, attack, and release.</summary>
public sealed class AudioCompressor
{
    private readonly double _sampleRate;
    private bool _enabled;
    private double _thresholdDb = -18.0;
    private double _ratio = 4.0;
    private double _attackCoeff;
    private double _releaseCoeff;
    private double _envelope;

    public AudioCompressor(double sampleRate = 48000.0)
    {
        _sampleRate = sampleRate > 0 ? sampleRate : 48000.0;
        Configure(false, -18.0, 4.0, 10.0, 150.0);
    }

    public double GainReductionDb { get; private set; }

    public void Reset()
    {
        _envelope = 0.0;
        GainReductionDb = 0.0;
    }

    public void Configure(bool enabled, double thresholdDb, double ratio, double attackMs, double releaseMs)
    {
        _enabled = enabled;
        _thresholdDb = Math.Clamp(thresholdDb, -60.0, 0.0);
        _ratio = Math.Clamp(ratio, 1.0, 20.0);
        var attack = Math.Clamp(attackMs, 0.1, 100.0);
        var release = Math.Clamp(releaseMs, 10.0, 1000.0);
        _attackCoeff = Math.Exp(-1.0 / (attack * 0.001 * _sampleRate));
        _releaseCoeff = Math.Exp(-1.0 / (release * 0.001 * _sampleRate));
        if (!_enabled)
        {
            _envelope = 0.0;
            GainReductionDb = 0.0;
        }
    }

    public void Process(Span<float> left, Span<float> right, int frames)
    {
        if (!_enabled || frames <= 0) return;

        var threshold = _thresholdDb;
        var ratio = _ratio;
        var lastGainReduction = 0.0;
        for (var i = 0; i < frames; i++)
        {
            var detector = Math.Max(Math.Abs(left[i]), Math.Abs(right[i]));
            var coefficient = detector > _envelope ? _attackCoeff : _releaseCoeff;
            _envelope = coefficient * _envelope + (1.0 - coefficient) * detector;

            var levelDb = 20.0 * Math.Log10(Math.Max(_envelope, 1e-6));
            var gainDb = 0.0;
            if (levelDb > threshold && ratio > 1.0)
            {
                var over = levelDb - threshold;
                var outputDb = threshold + over / ratio;
                gainDb = outputDb - levelDb;
            }

            lastGainReduction = gainDb;
            var gain = (float)Math.Pow(10.0, gainDb / 20.0);
            left[i] *= gain;
            right[i] *= gain;
        }

        GainReductionDb = lastGainReduction;
    }
}
