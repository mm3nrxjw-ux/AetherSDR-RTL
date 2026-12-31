using System.Globalization;

namespace AetherSdr.Core.Dsp;

public enum SpectralNoiseReductionMode
{
    Wiener,
    SpectralSubtraction,
}

public static class SpectralNoiseReductionPolicy
{
    public const double DefaultStrength = 50.0;
    public const double MinStrength = 0.0;
    public const double MaxStrength = 100.0;

    public static double NormalizeStrength(double strength) =>
        double.IsFinite(strength) ? Math.Clamp(strength, MinStrength, MaxStrength) : DefaultStrength;

    public static SpectralNoiseReductionMode NormalizeMode(SpectralNoiseReductionMode mode) =>
        Enum.IsDefined(typeof(SpectralNoiseReductionMode), mode) ? mode : SpectralNoiseReductionMode.Wiener;

    public static string Label(SpectralNoiseReductionMode mode) =>
        NormalizeMode(mode) == SpectralNoiseReductionMode.SpectralSubtraction ? "Spectral subtraction" : "Wiener";

    public static string FormatSummary(bool enabled, SpectralNoiseReductionMode mode, double strength)
    {
        strength = NormalizeStrength(strength);
        return enabled
            ? string.Create(CultureInfo.InvariantCulture, $"{Label(mode)} · {strength:0}%")
            : "Off";
    }

    public static string FormatHint(bool enabled, SpectralNoiseReductionMode mode, double strength)
    {
        if (!enabled) return "Frequency-domain noise reduction off";
        strength = NormalizeStrength(strength);
        return string.Create(CultureInfo.InvariantCulture,
            $"{Label(mode)} spectral noise reduction · {strength:0}% strength");
    }
}

/// <summary>
/// Stereo STFT spectral noise reducer with an adaptive per-bin noise estimate.
/// Uses a 1024-point Hann window and 75% overlap-add (256-sample hop).
/// </summary>
public sealed class SpectralNoiseReducer
{
    public const int FftSize = 1024;
    public const int HopSize = 256;
    private const int BinCount = FftSize / 2 + 1;
    private const float OverlapNormalization = 1.5f;
    private const float NoiseFloor = 1e-12f;
    private const double MedianToMean = 0.6931471805599453;

    private sealed class ChannelState
    {
        public readonly float[] Analysis = new float[FftSize];
        public readonly float[] Overlap = new float[FftSize];
        public readonly float[] Pending = new float[HopSize];
        public readonly float[] OutputQueue = new float[HopSize];
        public readonly float[] NoisePower = new float[BinCount];
        public readonly float[] Power = new float[BinCount];
        public readonly float[] RawGain = new float[BinCount];
        public readonly float[] PreviousGain = new float[BinCount];
        public int PendingCount;
        public int OutputIndex;
        public int OutputCount;
        public bool NoiseInitialized;

        public ChannelState()
        {
            Array.Fill(PreviousGain, 1f);
        }

        public void Reset()
        {
            Array.Clear(Analysis);
            Array.Clear(Overlap);
            Array.Clear(Pending);
            Array.Clear(OutputQueue);
            Array.Clear(NoisePower);
            Array.Clear(Power);
            Array.Clear(RawGain);
            Array.Fill(PreviousGain, 1f);
            PendingCount = 0;
            OutputIndex = 0;
            OutputCount = 0;
            NoiseInitialized = false;
        }
    }

    private readonly ChannelState _left = new();
    private readonly ChannelState _right = new();
    private readonly float[] _window;
    private readonly int[] _bitReverse = new int[FftSize];
    private readonly float[] _cos = new float[FftSize / 2];
    private readonly float[] _sin = new float[FftSize / 2];
    private readonly float[] _re = new float[FftSize];
    private readonly float[] _im = new float[FftSize];
    private bool _enabled;
    private SpectralNoiseReductionMode _mode = SpectralNoiseReductionMode.Wiener;
    private float _strength = (float)(SpectralNoiseReductionPolicy.DefaultStrength / 100.0);

    public SpectralNoiseReducer()
    {
        _window = FftPolicy.CreateWindow(FftWindow.Hann, FftSize);
        var bits = (int)Math.Log2(FftSize);
        for (var i = 0; i < FftSize; i++)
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

        for (var i = 0; i < FftSize / 2; i++)
        {
            var angle = -2.0 * Math.PI * i / FftSize;
            _cos[i] = (float)Math.Cos(angle);
            _sin[i] = (float)Math.Sin(angle);
        }
    }

    public bool IsActive => _enabled;

    public void Configure(bool enabled, SpectralNoiseReductionMode mode, double strength)
    {
        var normalizedStrength = SpectralNoiseReductionPolicy.NormalizeStrength(strength);
        var active = enabled && normalizedStrength > 0.001;
        if (active != _enabled)
        {
            _enabled = active;
            Reset();
        }

        _mode = SpectralNoiseReductionPolicy.NormalizeMode(mode);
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
        float output;
        if (state.OutputIndex < state.OutputCount)
        {
            output = state.OutputQueue[state.OutputIndex++];
            if (state.OutputIndex >= state.OutputCount)
            {
                state.OutputIndex = 0;
                state.OutputCount = 0;
            }
        }
        else
        {
            output = 0f;
        }

        state.Pending[state.PendingCount++] = input;
        if (state.PendingCount >= HopSize)
        {
            ProcessFrame(state);
            state.PendingCount = 0;
        }

        return output;
    }

    private void ProcessFrame(ChannelState state)
    {
        Array.Copy(state.Analysis, HopSize, state.Analysis, 0, FftSize - HopSize);
        Array.Copy(state.Pending, 0, state.Analysis, FftSize - HopSize, HopSize);

        for (var n = 0; n < FftSize; n++)
        {
            var windowed = state.Analysis[n] * _window[n];
            _re[n] = windowed;
            _im[n] = 0f;
        }

        Transform(_re, _im, inverse: false);
        for (var k = 0; k < BinCount; k++)
        {
            state.Power[k] = _re[k] * _re[k] + _im[k] * _im[k];
        }

        UpdateNoiseProfile(state);

        var strength = _strength;
        var floorDb = 6f + 24f * strength;
        var floorGain = MathF.Pow(10f, -floorDb / 20f);
        var alpha = _mode == SpectralNoiseReductionMode.Wiener
            ? 0.75f + 1.75f * strength
            : 0.75f + 2.25f * strength;

        for (var k = 0; k < BinCount; k++)
        {
            var noise = state.NoisePower[k] * alpha + NoiseFloor;
            var ratio = MathF.Max(state.Power[k] / noise, 1e-6f);
            var gain = _mode == SpectralNoiseReductionMode.Wiener
                ? 1f - 1f / ratio
                : MathF.Sqrt(MathF.Max(0f, 1f - 1f / ratio));
            if (gain < floorGain) gain = floorGain;
            if (gain > 1f) gain = 1f;
            state.RawGain[k] = gain;
        }

        for (var k = 0; k < BinCount; k++)
        {
            var previousBin = k > 0 ? state.RawGain[k - 1] : state.RawGain[k];
            var nextBin = k < BinCount - 1 ? state.RawGain[k + 1] : state.RawGain[k];
            var smoothed = (previousBin + 2f * state.RawGain[k] + nextBin) * 0.25f;
            var gain = 0.5f * state.PreviousGain[k] + 0.5f * smoothed;
            state.PreviousGain[k] = gain;
            _re[k] *= gain;
            _im[k] *= gain;
            if (k > 0 && k < BinCount - 1)
            {
                var mirror = FftSize - k;
                _re[mirror] *= gain;
                _im[mirror] *= gain;
            }
        }

        Transform(_re, _im, inverse: true);

        for (var n = 0; n < FftSize; n++)
        {
            state.Overlap[n] += _re[n] * _window[n];
        }

        for (var j = 0; j < HopSize; j++)
        {
            state.OutputQueue[j] = state.Overlap[j] * (1f / OverlapNormalization);
        }

        Array.Copy(state.Overlap, HopSize, state.Overlap, 0, FftSize - HopSize);
        Array.Clear(state.Overlap, FftSize - HopSize, HopSize);
        state.OutputIndex = 0;
        state.OutputCount = HopSize;
    }

    private static void UpdateNoiseProfile(ChannelState state)
    {
        if (!state.NoiseInitialized)
        {
            Array.Copy(state.Power, state.RawGain, BinCount);
            Array.Sort(state.RawGain);
            var median = state.RawGain[BinCount / 2];
            var floor = (float)Math.Max(NoiseFloor, median / MedianToMean);
            Array.Fill(state.NoisePower, floor);
            state.NoiseInitialized = true;
            return;
        }

        for (var k = 0; k < BinCount; k++)
        {
            var power = state.Power[k];
            var noise = state.NoisePower[k];
            var rate = power < noise
                ? 0.2f
                : power < noise * 8f
                    ? 0.02f
                    : 0.0005f;
            noise += (power - noise) * rate;
            if (noise < NoiseFloor) noise = NoiseFloor;
            state.NoisePower[k] = noise;
        }
    }

    private void Transform(float[] re, float[] im, bool inverse)
    {
        for (var i = 0; i < FftSize; i++)
        {
            var j = _bitReverse[i];
            if (j > i)
            {
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
        }

        for (var length = 2; length <= FftSize; length <<= 1)
        {
            var half = length >> 1;
            var step = FftSize / length;
            for (var block = 0; block < FftSize; block += length)
            {
                for (var k = 0; k < half; k++)
                {
                    var twiddle = k * step;
                    var wr = _cos[twiddle];
                    var wi = inverse ? -_sin[twiddle] : _sin[twiddle];
                    var a = block + k;
                    var b = a + half;
                    var tr = re[b] * wr - im[b] * wi;
                    var ti = re[b] * wi + im[b] * wr;
                    re[b] = re[a] - tr;
                    im[b] = im[a] - ti;
                    re[a] += tr;
                    im[a] += ti;
                }
            }
        }

        if (!inverse) return;
        var scale = 1f / FftSize;
        for (var i = 0; i < FftSize; i++)
        {
            re[i] *= scale;
            im[i] *= scale;
        }
    }
}
