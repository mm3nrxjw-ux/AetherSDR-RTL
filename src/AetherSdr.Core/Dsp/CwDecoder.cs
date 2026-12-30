using System.Text;

namespace AetherSdr.Core.Dsp;

public sealed record CwDecoderState(
    string Text,
    bool Keyed,
    bool SignalPresent,
    int CharactersDecoded,
    long Version)
{
    public static CwDecoderState Empty { get; } = new(string.Empty, false, false, 0, 0);
}

/// <summary>
/// Built-in Morse decoder. Detects keyed tones at the selected pitch with an adaptive envelope
/// threshold, measures marks and gaps against the configured WPM, and decodes standard Morse.
/// </summary>
public sealed class CwDecoder
{
    private const double TwoPi = 2.0 * Math.PI;
    private const double MinSignalEnvelope = 0.002;
    private const double ThresholdReferenceAmplitude = 0.25;
    private const double ToneFilterCutoffHz = 100.0;
    private const double PeakAttack = 0.08;
    private const double PeakRelease = 0.000015;
    private const double NoiseTrack = 0.00005;
    private const double KeyOffHysteresis = 0.6;

    private static readonly Dictionary<string, char> Morse = BuildMorseTable();

    private readonly double _sampleRate;
    private readonly BiquadCascade _toneI;
    private readonly BiquadCascade _toneQ;
    private readonly StringBuilder _text = new();

    private double _pitchHz = CwPolicy.DefaultPitchHz;
    private double _wpm = CwPolicy.DefaultWpm;
    private double _thresholdPercent = CwPolicy.DefaultThresholdPercent;
    private double _phaseStep;
    private double _phase;

    private double _peak;
    private double _noiseFloor;
    private bool _signalPresent;
    private bool _keyDown;
    private bool _overlongMark;
    private double _markSamples;
    private double _gapSamples;
    private bool _gapCharDone;
    private bool _gapWordDone;
    private string _symbol = string.Empty;
    private int _characters;
    private long _version;

    public CwDecoder(double sampleRate = 48000.0)
    {
        _sampleRate = sampleRate > 0 ? sampleRate : 48000.0;
        _toneI = BiquadCascade.ButterworthLowPass(4, ToneFilterCutoffHz, _sampleRate);
        _toneQ = BiquadCascade.ButterworthLowPass(4, ToneFilterCutoffHz, _sampleRate);
        _phaseStep = TwoPi * _pitchHz / _sampleRate;
    }

    public string Text => _text.ToString();

    public int CharactersDecoded => _characters;

    public double PitchHz => _pitchHz;

    public double Wpm => _wpm;

    public double ThresholdPercent => _thresholdPercent;

    public void Configure(double pitchHz, double wpm, double thresholdPercent)
    {
        _pitchHz = CwPolicy.NormalizePitchHz(pitchHz);
        _wpm = CwPolicy.NormalizeWpm(wpm);
        _thresholdPercent = CwPolicy.NormalizeThresholdPercent(thresholdPercent);
        _phaseStep = TwoPi * _pitchHz / _sampleRate;
    }

    public void Clear()
    {
        _text.Clear();
        _characters = 0;
        _version++;
        ResetSignal();
    }

    public void ResetSignal()
    {
        _toneI.Reset();
        _toneQ.Reset();
        _phase = 0.0;
        _peak = 0.0;
        _noiseFloor = 0.0;
        _signalPresent = false;
        _keyDown = false;
        _overlongMark = false;
        _markSamples = 0.0;
        _gapSamples = 0.0;
        _gapCharDone = false;
        _gapWordDone = false;
        _symbol = string.Empty;
    }

    public CwDecoderState Snapshot() =>
        new(_text.ToString(), _keyDown, _signalPresent, _characters, _version);

    public void Process(ReadOnlySpan<float> audio, int frames)
    {
        if (frames <= 0) return;
        if (frames > audio.Length) frames = audio.Length;

        var dotSamples = Math.Max(1.0, 1.2 / _wpm * _sampleRate);
        var thresholdFraction = _thresholdPercent / 100.0;
        var phase = _phase;
        var phaseStep = _phaseStep;
        var peak = _peak;
        var noiseFloor = _noiseFloor;
        var keyDown = _keyDown;
        var signalPresent = _signalPresent;

        for (var n = 0; n < frames; n++)
        {
            var (sin, cos) = Math.SinCos(phase);
            phase += phaseStep;
            if (phase >= TwoPi) phase -= TwoPi;

            var sample = audio[n];
            var filteredI = _toneI.Process((float)(sample * cos));
            var filteredQ = _toneQ.Process((float)(sample * sin));
            var envelope = 2.0 * Math.Sqrt(filteredI * filteredI + filteredQ * filteredQ);

            if (envelope > peak)
            {
                peak += (envelope - peak) * PeakAttack;
            }
            else
            {
                peak += (envelope - peak) * PeakRelease;
            }

            if (!keyDown)
            {
                noiseFloor += (envelope - noiseFloor) * NoiseTrack;
            }

            var signalGate = Math.Max(noiseFloor * 2.0, MinSignalEnvelope);
            var threshold = Math.Max(signalGate, thresholdFraction * ThresholdReferenceAmplitude);
            signalPresent = peak > threshold;

            var nextKeyDown = keyDown;
            if (!keyDown)
            {
                if (signalPresent && envelope > threshold)
                {
                    nextKeyDown = true;
                }
            }
            else if (!signalPresent || envelope < threshold * KeyOffHysteresis)
            {
                nextKeyDown = false;
            }

            if (nextKeyDown && !keyDown)
            {
                if (!_gapWordDone && _gapSamples >= 5.0 * dotSamples)
                {
                    AddSpace();
                }
                else if (!_gapCharDone && _gapSamples >= 2.0 * dotSamples)
                {
                    FlushSymbol();
                }

                _gapSamples = 0.0;
                _markSamples = 0.0;
                _gapCharDone = false;
                _gapWordDone = false;
                _overlongMark = false;
                keyDown = true;
            }
            else if (!nextKeyDown && keyDown)
            {
                if (!_overlongMark)
                {
                    AppendMorse(_markSamples < 2.0 * dotSamples ? "." : "-");
                }

                _markSamples = 0.0;
                _gapSamples = 0.0;
                _gapCharDone = false;
                _gapWordDone = false;
                _overlongMark = false;
                keyDown = false;
            }
            else if (keyDown)
            {
                _markSamples += 1.0;
                if (_markSamples > 4.5 * dotSamples)
                {
                    _overlongMark = true;
                }
            }
            else
            {
                _gapSamples += 1.0;
                if (!_gapCharDone && _gapSamples >= 2.0 * dotSamples)
                {
                    FlushSymbol();
                    _gapCharDone = true;
                }

                if (!_gapWordDone && _gapSamples >= 5.0 * dotSamples)
                {
                    AddSpace();
                    _gapWordDone = true;
                }
            }
        }

        _phase = phase;
        _peak = peak;
        _noiseFloor = noiseFloor;
        _keyDown = keyDown;
        _signalPresent = signalPresent;
    }

    private void AppendMorse(string element)
    {
        if (_symbol.Length < 12)
        {
            _symbol += element;
        }
    }

    private void FlushSymbol()
    {
        if (_symbol.Length == 0) return;
        if (Morse.TryGetValue(_symbol, out var character))
        {
            _text.Append(character);
            _characters++;
        }
        else
        {
            _text.Append('?');
        }

        _symbol = string.Empty;
        _version++;
    }

    private void AddSpace()
    {
        if (_text.Length == 0 || _text[^1] == ' ') return;
        _text.Append(' ');
        _version++;
    }

    private static Dictionary<string, char> BuildMorseTable()
    {
        var table = new Dictionary<string, char>(StringComparer.Ordinal)
        {
            [".-"] = 'A', ["-..."] = 'B', ["-.-."] = 'C', ["-.."] = 'D', ["."] = 'E',
            ["..-."] = 'F', ["--."] = 'G', ["...."] = 'H', [".."] = 'I', [".---"] = 'J',
            ["-.-"] = 'K', [".-.."] = 'L', ["--"] = 'M', ["-."] = 'N', ["---"] = 'O',
            [".--."] = 'P', ["--.-"] = 'Q', [".-."] = 'R', ["..."] = 'S', ["-"] = 'T',
            ["..-"] = 'U', ["...-"] = 'V', [".--"] = 'W', ["-..-"] = 'X', ["-.--"] = 'Y',
            ["--.."] = 'Z',
            ["-----"] = '0', [".----"] = '1', ["..---"] = '2', ["...--"] = '3', ["....-"] = '4',
            ["....."] = '5', ["-...."] = '6', ["--..."] = '7', ["---.."] = '8', ["----."] = '9',
            [".-.-.-"] = '.', ["--..--"] = ',', ["..--.."] = '?', ["-..-."] = '/', ["-...-"] = '=',
            [".-.-."] = '+', ["-....-"] = '-', ["---..."] = ':', [".----."] = '\'', ["-.--."] = '(',
            ["-.--.-"] = ')', [".-..-."] = '"', [".--.-."] = '@', ["-.-.--"] = '!', [".-..."] = '&',
            ["-.-.-."] = ';', ["..--.-"] = '_', ["...-..-"] = '$',
        };
        return table;
    }
}
