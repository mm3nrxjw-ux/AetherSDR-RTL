using System.Globalization;

namespace AetherSdr.Core.Dsp;

public static class AudioEqualizerPolicy
{
    public const int BandCount = 10;
    public const double MinGainDb = -12.0;
    public const double MaxGainDb = 12.0;
    public const double DefaultGainDb = 0.0;
    public const double BandQ = 1.4;
    public const string DefaultGainsText = "0,0,0,0,0,0,0,0,0,0";

    public static readonly double[] BandFrequenciesHz =
    {
        31.0, 62.0, 125.0, 250.0, 500.0, 1000.0, 2000.0, 4000.0, 8000.0, 16000.0,
    };

    private static readonly string[] BandShortLabels =
    {
        "31", "62", "125", "250", "500", "1k", "2k", "4k", "8k", "16k",
    };

    private static readonly string[] BandLongLabels =
    {
        "31 Hz", "62 Hz", "125 Hz", "250 Hz", "500 Hz", "1 kHz", "2 kHz", "4 kHz", "8 kHz", "16 kHz",
    };

    public static double[] CreateFlatGains() => new double[BandCount];

    public static double NormalizeGain(double gain) =>
        double.IsFinite(gain) ? Math.Clamp(gain, MinGainDb, MaxGainDb) : DefaultGainDb;

    public static double[] NormalizeGains(IEnumerable<double>? gains)
    {
        var result = CreateFlatGains();
        if (gains == null) return result;
        var index = 0;
        foreach (var gain in gains)
        {
            if (index >= BandCount) break;
            result[index++] = NormalizeGain(gain);
        }

        return result;
    }

    public static string FormatGains(IEnumerable<double>? gains)
    {
        var normalized = NormalizeGains(gains);
        return string.Join(",", normalized.Select(g => g.ToString("0.##", CultureInfo.InvariantCulture)));
    }

    public static double[] ParseGains(string? text)
    {
        var result = CreateFlatGains();
        if (string.IsNullOrWhiteSpace(text)) return result;
        var parts = text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < parts.Length && i < BandCount; i++)
        {
            if (double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var gain))
            {
                result[i] = NormalizeGain(gain);
            }
        }

        return result;
    }

    public static bool IsFlat(IEnumerable<double>? gains)
    {
        if (gains == null) return true;
        foreach (var gain in gains)
        {
            if (Math.Abs(NormalizeGain(gain)) > 0.001) return false;
        }

        return true;
    }

    public static int CountAdjusted(IEnumerable<double>? gains)
    {
        if (gains == null) return 0;
        var count = 0;
        foreach (var gain in gains)
        {
            if (Math.Abs(NormalizeGain(gain)) > 0.001) count++;
        }

        return count;
    }

    public static string BandLabel(int index) =>
        index >= 0 && index < BandShortLabels.Length ? BandShortLabels[index] : string.Empty;

    public static string BandFrequencyLabel(int index) =>
        index >= 0 && index < BandLongLabels.Length ? BandLongLabels[index] : string.Empty;

    public static string FormatGainValue(double gain)
    {
        gain = NormalizeGain(gain);
        return string.Create(CultureInfo.InvariantCulture, $"{gain:+0.0;-0.0;0.0}");
    }

    public static string FormatBandGain(double gain) => $"{FormatGainValue(gain)} dB";

    public static string FormatSummary(bool enabled, IEnumerable<double>? gains)
    {
        if (!enabled) return "Off";
        return IsFlat(gains) ? "Flat" : "Custom";
    }

    public static string FormatHint(bool enabled, IEnumerable<double>? gains)
    {
        if (!enabled) return "10-band graphic EQ off";
        var adjusted = CountAdjusted(gains);
        if (adjusted == 0) return "10-band graphic EQ · flat response";
        return string.Create(CultureInfo.InvariantCulture,
            $"10-band graphic EQ · {adjusted} band{(adjusted == 1 ? string.Empty : "s")} adjusted");
    }

    public static string FormatDiagnostics(bool enabled, IEnumerable<double>? gains)
    {
        if (!enabled) return "Off";
        var normalized = NormalizeGains(gains);
        if (IsFlat(normalized)) return "Flat (all bands 0.0 dB)";
        var parts = new List<string>();
        for (var i = 0; i < BandCount; i++)
        {
            if (Math.Abs(normalized[i]) > 0.001)
            {
                parts.Add($"{BandFrequencyLabel(i)} {FormatGainValue(normalized[i])} dB");
            }
        }

        return "On · " + string.Join(" · ", parts);
    }
}

/// <summary>
/// Ten-band stereo graphic equalizer using cascaded peaking biquads.
/// Bands are centered at 31 Hz through 16 kHz with +/-12 dB gain and a constant Q of 1.4.
/// </summary>
public sealed class AudioEqualizer
{
    private readonly double _sampleRate;
    private readonly Biquad[] _left = new Biquad[AudioEqualizerPolicy.BandCount];
    private readonly Biquad[] _right = new Biquad[AudioEqualizerPolicy.BandCount];
    private readonly double[] _gains = new double[AudioEqualizerPolicy.BandCount];
    private readonly bool[] _activeBands = new bool[AudioEqualizerPolicy.BandCount];
    private bool _enabled;

    public AudioEqualizer(double sampleRate = Demodulator.AudioSampleRate)
    {
        _sampleRate = double.IsFinite(sampleRate) && sampleRate > 0.0
            ? sampleRate
            : Demodulator.AudioSampleRate;
        for (var i = 0; i < AudioEqualizerPolicy.BandCount; i++)
        {
            _left[i] = new Biquad();
            _right[i] = new Biquad();
            _left[i].SetIdentity();
            _right[i].SetIdentity();
        }
    }

    public bool IsActive => _enabled;

    public void Configure(bool enabled, double[]? gains)
    {
        var anyActive = false;
        for (var i = 0; i < AudioEqualizerPolicy.BandCount; i++)
        {
            var gain = gains != null && i < gains.Length
                ? AudioEqualizerPolicy.NormalizeGain(gains[i])
                : AudioEqualizerPolicy.DefaultGainDb;
            if (Math.Abs(gain - _gains[i]) > 0.0001)
            {
                _gains[i] = gain;
                var frequency = AudioEqualizerPolicy.BandFrequenciesHz[i];
                _left[i].SetPeaking(frequency, _sampleRate, gain, AudioEqualizerPolicy.BandQ);
                _right[i].SetPeaking(frequency, _sampleRate, gain, AudioEqualizerPolicy.BandQ);
                if (Math.Abs(gain) < 0.0001)
                {
                    _left[i].Reset();
                    _right[i].Reset();
                }
            }

            _activeBands[i] = Math.Abs(_gains[i]) > 0.0001;
            if (_activeBands[i]) anyActive = true;
        }

        var active = enabled && anyActive;
        if (active != _enabled)
        {
            _enabled = active;
            Reset();
        }
    }

    public void Process(Span<float> left, Span<float> right, int frames)
    {
        if (!_enabled) return;
        var count = Math.Min(frames, Math.Min(left.Length, right.Length));
        for (var i = 0; i < count; i++)
        {
            var l = left[i];
            var r = right[i];
            for (var band = 0; band < AudioEqualizerPolicy.BandCount; band++)
            {
                if (!_activeBands[band]) continue;
                l = _left[band].Process(l);
                r = _right[band].Process(r);
            }

            left[i] = l;
            right[i] = r;
        }
    }

    public void Reset()
    {
        for (var i = 0; i < AudioEqualizerPolicy.BandCount; i++)
        {
            _left[i].Reset();
            _right[i].Reset();
        }
    }
}
