using System.Globalization;

namespace AetherSdr.Core.Dsp;

public enum AdaptiveFilterMode
{
    Lms,
    Rls,
}

public static class AdaptiveFilterPolicy
{
    public const double DefaultStrength = 50.0;
    public const double MinStrength = 0.0;
    public const double MaxStrength = 100.0;

    public static double NormalizeStrength(double strength) =>
        double.IsFinite(strength) ? Math.Clamp(strength, MinStrength, MaxStrength) : DefaultStrength;

    public static AdaptiveFilterMode NormalizeMode(AdaptiveFilterMode mode) =>
        Enum.IsDefined(typeof(AdaptiveFilterMode), mode) ? mode : AdaptiveFilterMode.Lms;

    public static string Label(AdaptiveFilterMode mode) =>
        NormalizeMode(mode) == AdaptiveFilterMode.Rls ? "RLS" : "LMS";

    public static string FormatSummary(bool enabled, AdaptiveFilterMode mode, double strength)
    {
        strength = NormalizeStrength(strength);
        return enabled
            ? string.Create(CultureInfo.InvariantCulture, $"{Label(mode)} · {strength:0}%")
            : "Off";
    }

    public static string FormatHint(bool enabled, AdaptiveFilterMode mode, double strength)
    {
        if (!enabled) return "Adaptive noise filter off";
        strength = NormalizeStrength(strength);
        return string.Create(CultureInfo.InvariantCulture,
            $"{Label(mode)} adaptive filter · {strength:0}% strength");
    }
}

/// <summary>
/// Stereo predictive adaptive interference canceller for persistent narrowband interference.
/// Each channel predicts the current sample from past samples and subtracts the prediction.
/// Supports normalized LMS and recursive least squares (RLS) adaptation.
/// </summary>
public sealed class AdaptiveNoiseFilter
{
    public const int Taps = 16;
    private const float Regularization = 1e-6f;
    private const double RlsRegularization = 1e-9;
    private const double RlsInitialDiagonal = 1.0;

    private sealed class ChannelState
    {
        public readonly float[] History = new float[Taps];
        public readonly float[] LmsWeights = new float[Taps];
        public readonly float[] Reference = new float[Taps];
        public readonly double[] RlsWeights = new double[Taps];
        public readonly double[] RlsInverse = new double[Taps * Taps];
        public readonly double[] RlsGain = new double[Taps];
        public readonly double[] RlsProduct = new double[Taps];
        public int HistoryIndex;

        public void Reset()
        {
            Array.Clear(History);
            Array.Clear(LmsWeights);
            Array.Clear(Reference);
            Array.Clear(RlsWeights);
            Array.Clear(RlsInverse);
            Array.Clear(RlsGain);
            Array.Clear(RlsProduct);
            for (var i = 0; i < Taps; i++)
            {
                RlsInverse[i * Taps + i] = RlsInitialDiagonal;
            }

            HistoryIndex = 0;
        }
    }

    private readonly ChannelState _left = new();
    private readonly ChannelState _right = new();
    private bool _enabled;
    private AdaptiveFilterMode _mode = AdaptiveFilterMode.Lms;
    private float _strength = (float)(AdaptiveFilterPolicy.DefaultStrength / 100.0);

    public AdaptiveNoiseFilter()
    {
        _left.Reset();
        _right.Reset();
    }

    public bool IsActive => _enabled;

    public void Configure(bool enabled, AdaptiveFilterMode mode, double strength)
    {
        var normalizedStrength = AdaptiveFilterPolicy.NormalizeStrength(strength);
        mode = AdaptiveFilterPolicy.NormalizeMode(mode);
        var active = enabled && normalizedStrength > 0.001;
        if (active != _enabled || (active && mode != _mode))
        {
            _enabled = active;
            Reset();
        }

        _mode = mode;
        _strength = (float)(normalizedStrength / 100.0);
    }

    public void Process(Span<float> left, Span<float> right, int frames)
    {
        if (!_enabled) return;
        var count = Math.Min(frames, Math.Min(left.Length, right.Length));
        for (var i = 0; i < count; i++)
        {
            left[i] = ProcessSample(_left, left[i]);
            right[i] = ProcessSample(_right, right[i]);
        }
    }

    public void Reset()
    {
        _left.Reset();
        _right.Reset();
    }

    private float ProcessSample(ChannelState state, float input)
    {
        var historyIndex = state.HistoryIndex;
        for (var k = 0; k < Taps; k++)
        {
            historyIndex--;
            if (historyIndex < 0) historyIndex += Taps;
            state.Reference[k] = state.History[historyIndex];
        }

        float output;
        if (_mode == AdaptiveFilterMode.Lms)
        {
            var prediction = 0f;
            for (var k = 0; k < Taps; k++)
            {
                prediction += state.LmsWeights[k] * state.Reference[k];
            }

            var error = input - prediction;
            AdaptLms(state, error);
            output = error;
        }
        else
        {
            var prediction = 0.0;
            for (var k = 0; k < Taps; k++)
            {
                prediction += state.RlsWeights[k] * state.Reference[k];
            }

            var error = input - prediction;
            AdaptRls(state, error);
            output = (float)error;
        }

        state.History[state.HistoryIndex] = input;
        state.HistoryIndex++;
        if (state.HistoryIndex >= Taps) state.HistoryIndex = 0;
        return output;
    }

    private void AdaptLms(ChannelState state, float error)
    {
        var power = Regularization;
        for (var k = 0; k < Taps; k++)
        {
            power += state.Reference[k] * state.Reference[k];
        }

        var mu = 0.002f + 0.05f * _strength;
        var step = mu * error / power;
        for (var k = 0; k < Taps; k++)
        {
            state.LmsWeights[k] += step * state.Reference[k];
        }
    }

    private void AdaptRls(ChannelState state, double error)
    {
        var p = state.RlsInverse;
        for (var row = 0; row < Taps; row++)
        {
            var sum = 0.0;
            var offset = row * Taps;
            for (var col = 0; col < Taps; col++)
            {
                sum += p[offset + col] * state.Reference[col];
            }

            state.RlsProduct[row] = sum;
        }

        var denominator = RlsRegularization;
        for (var k = 0; k < Taps; k++)
        {
            denominator += state.Reference[k] * state.RlsProduct[k];
        }

        var lambda = 0.9995 - 0.002 * _strength;
        denominator += lambda;
        var inverseDenominator = 1.0 / denominator;
        for (var k = 0; k < Taps; k++)
        {
            state.RlsGain[k] = state.RlsProduct[k] * inverseDenominator;
        }

        for (var k = 0; k < Taps; k++)
        {
            state.RlsWeights[k] += state.RlsGain[k] * error;
        }

        var inverseLambda = 1.0 / lambda;
        for (var row = 0; row < Taps; row++)
        {
            var rowOffset = row * Taps;
            var gainRow = state.RlsGain[row];
            for (var col = 0; col < Taps; col++)
            {
                p[rowOffset + col] = (p[rowOffset + col] - gainRow * state.RlsProduct[col]) * inverseLambda;
            }
        }

        for (var row = 0; row < Taps; row++)
        {
            p[row * Taps + row] = Math.Max(p[row * Taps + row], RlsRegularization);
            for (var col = row + 1; col < Taps; col++)
            {
                var average = 0.5 * (p[row * Taps + col] + p[col * Taps + row]);
                p[row * Taps + col] = average;
                p[col * Taps + row] = average;
            }
        }
    }
}
