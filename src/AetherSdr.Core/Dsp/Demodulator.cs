namespace AetherSdr.Core.Dsp;

public enum DemodMode
{
    WFM,
    NFM,
    AM,
    USB,
    LSB,
    CW,
}

/// <summary>
/// Full receive chain: VFO mixing, two-stage polyphase decimation, channel filtering,
/// mode-specific demodulation, audio filtering and resampling to 48 kHz stereo.
/// </summary>
public sealed class Demodulator
{
    public const int AudioSampleRate = 48000;
    private const double TwoPi = 2.0 * Math.PI;
    private const double NarrowIntermediateRate = 32000.0;
    private const double WideIntermediateRate = 256000.0;
    private const double AudioDecimatedRate = 64000.0;
    private const double DefaultSsbCarrierOffset = 1500.0;

    private static readonly float[] CosTable = BuildCosTable();
    private static readonly float[] SinTable = BuildSinTable();

    private readonly DemodMode _mode;
    private readonly double _bandwidthHz;
    private readonly double _sampleRate;
    private readonly double _ssbOffsetHz;
    private readonly double _cwPitchHz;
    private readonly double _cwBandwidthHz;
    private readonly bool _ssbPassband;
    private readonly double _ssbLowCutHz;
    private readonly double _ssbHighCutHz;
    private readonly double _ssbPassbandCenterHz;
    private readonly double _ssbPassbandWidthHz;
    private readonly int _d1;
    private readonly int _d2;
    private readonly int _d3;
    private readonly double _rate1;
    private readonly double _rate2;
    private readonly double _rate3;

    private readonly PolyphaseDecimator _decimator1;
    private readonly PolyphaseDecimator _decimator2;
    private readonly float[] _mixI;
    private readonly float[] _mixQ;
    private readonly float[] _stage1I;
    private readonly float[] _stage1Q;
    private readonly float[] _stage2I;
    private readonly float[] _stage2Q;
    private readonly float[] _channelI;
    private readonly float[] _channelQ;
    private readonly float[] _demodL;
    private readonly float[] _demodR;
    private readonly float[] _demodMono;
    private readonly float[] _decimatedL;
    private readonly float[] _decimatedR;
    private readonly float[] _subAudio;
    private int _subAudioCount;

    private readonly FmStereoDecoder? _fmStereo;
    private readonly RealDecimator? _audioDecimatorL;
    private readonly RealDecimator? _audioDecimatorR;
    private readonly ComplexFir? _channelFilter;
    private readonly ComplexFir? _ssbFilter;
    private readonly BiquadCascade? _audioLowPass;
    private readonly BiquadCascade? _audioHighPass;
    private readonly LinearResampler _resamplerL;
    private readonly LinearResampler? _resamplerR;
    private readonly AmDetectorMode _amDetector;
    private readonly HilbertTransform? _amHilbert;
    private readonly float[]? _amInPhaseDelay;
    private int _amInPhaseDelayPosition;

    private uint _ncoPhase;
    private double _amPllPhase;
    private double _amPllFrequency;
    private double _ssbPhase;
    private double _previousI;
    private double _previousQ;
    private bool _hasPrevious;

    public Demodulator(
        double sampleRate,
        DemodMode mode,
        double bandwidthHz,
        int maxBlockSamples = 32768,
        double ssbOffsetHz = DefaultSsbCarrierOffset,
        FmDeEmphasisMode fmDeEmphasis = FmDeEmphasisMode.Us50,
        double cwPitchHz = CwPolicy.DefaultPitchHz,
        double? ssbLowCutHz = null,
        double? ssbHighCutHz = null,
        AmDetectorMode amDetector = AmDetectorMode.Envelope)
    {
        _sampleRate = sampleRate;
        _mode = mode;
        _amDetector = mode == DemodMode.AM ? amDetector : AmDetectorMode.Envelope;
        _cwPitchHz = CwPolicy.NormalizePitchHz(cwPitchHz);
        _cwBandwidthHz = CwPolicy.NormalizeBandwidthHz(bandwidthHz);
        _ssbPassband = mode is DemodMode.USB or DemodMode.LSB && ssbLowCutHz.HasValue && ssbHighCutHz.HasValue;
        if (_ssbPassband)
        {
            var normalized = SsbPassbandPolicy.Normalize(ssbLowCutHz!.Value, ssbHighCutHz!.Value);
            _ssbLowCutHz = normalized.LowCutHz;
            _ssbHighCutHz = normalized.HighCutHz;
            _ssbPassbandCenterHz = (_ssbLowCutHz + _ssbHighCutHz) * 0.5;
            _ssbPassbandWidthHz = _ssbHighCutHz - _ssbLowCutHz;
        }

        _bandwidthHz = mode == DemodMode.CW
            ? _cwBandwidthHz
            : _ssbPassband ? _ssbPassbandWidthHz : bandwidthHz;
        _ssbOffsetHz = Math.Clamp(ssbOffsetHz, 100.0, 10000.0);

        _d1 = Math.Max(1, (int)Math.Round(sampleRate / 512000.0));
        _rate1 = sampleRate / _d1;
        _decimator1 = new PolyphaseDecimator(0.42 * _rate1, sampleRate, _d1);

        if (mode == DemodMode.WFM)
        {
            _d2 = Math.Max(1, (int)Math.Round(_rate1 / WideIntermediateRate));
            _rate2 = _rate1 / _d2;
            var stage2Cutoff = Math.Min(bandwidthHz * 0.5 + 10000.0, 0.42 * _rate2);
            _decimator2 = new PolyphaseDecimator(stage2Cutoff, _rate1, _d2);

            _d3 = Math.Max(1, (int)Math.Round(_rate2 / AudioDecimatedRate));
            _rate3 = _rate2 / _d3;
            _fmStereo = new FmStereoDecoder(_rate2, fmDeEmphasis);
            _audioDecimatorL = new RealDecimator(15000.0, _rate2, _d3);
            _audioDecimatorR = new RealDecimator(15000.0, _rate2, _d3);
            _resamplerL = new LinearResampler(_rate3, AudioSampleRate);
            _resamplerR = new LinearResampler(_rate3, AudioSampleRate);
        }
        else
        {
            _d2 = Math.Max(1, (int)Math.Round(_rate1 / NarrowIntermediateRate));
            _rate2 = _rate1 / _d2;
            _decimator2 = new PolyphaseDecimator(0.42 * _rate2, _rate1, _d2);

            _d3 = 1;
            _rate3 = _rate2;

            if (mode is DemodMode.NFM or DemodMode.AM)
            {
                var channelCutoff = Math.Max(1000.0, bandwidthHz * 0.5);
                _channelFilter = new ComplexFir(FirDesign.LowPass(channelCutoff, _rate2, 129));
                if (_amDetector != AmDetectorMode.Envelope)
                {
                    _amHilbert = new HilbertTransform(129);
                    _amInPhaseDelay = new float[_amHilbert.DelaySamples];
                }
            }
            else if (mode == DemodMode.CW)
            {
                var cwCutoff = Math.Max(25.0, _cwBandwidthHz * 0.5);
                _ssbFilter = new ComplexFir(FirDesign.LowPass(cwCutoff, _rate2, 2049));
            }
            else if (_ssbPassband)
            {
                var ssbCutoff = Math.Max(50.0, _ssbPassbandWidthHz * 0.5);
                _ssbFilter = new ComplexFir(FirDesign.LowPass(ssbCutoff, _rate2, 1025));
            }
            else
            {
                var sidebandCutoff = Math.Max(500.0, bandwidthHz * 0.5);
                _ssbFilter = new ComplexFir(FirDesign.LowPass(sidebandCutoff, _rate2, 257));
            }

            var audioCutoff = mode switch
            {
                DemodMode.NFM => Math.Min(4500.0, bandwidthHz * 0.5),
                DemodMode.AM => Math.Min(4500.0, bandwidthHz * 0.5),
                DemodMode.CW => Math.Max(500.0, Math.Min(4500.0, _cwPitchHz + _cwBandwidthHz * 0.5 + 400.0)),
                _ when _ssbPassband && mode is DemodMode.USB or DemodMode.LSB => Math.Clamp(_ssbHighCutHz + 400.0, 500.0, 6500.0),
                _ => Math.Min(3500.0, bandwidthHz * 0.5 + 300.0),
            };
            var highPassCutoff = mode switch
            {
                DemodMode.NFM => 250.0,
                DemodMode.AM => 100.0,
                DemodMode.CW => Math.Clamp(_cwPitchHz - _cwBandwidthHz * 0.5 - 400.0, 60.0, 500.0),
                _ when _ssbPassband && mode is DemodMode.USB or DemodMode.LSB => Math.Clamp(_ssbLowCutHz * 0.5, 50.0, 200.0),
                _ => 200.0,
            };

            _audioLowPass = BiquadCascade.ButterworthLowPass(4, Math.Max(800.0, audioCutoff), _rate2);
            _audioHighPass = BiquadCascade.ButterworthHighPass(2, highPassCutoff, _rate2);
            _resamplerL = new LinearResampler(_rate2, AudioSampleRate);
        }

        _mixI = new float[maxBlockSamples];
        _mixQ = new float[maxBlockSamples];
        var stage1Size = maxBlockSamples / _d1 + 8;
        _stage1I = new float[stage1Size];
        _stage1Q = new float[stage1Size];
        var stage2Size = stage1Size / _d2 + 8;
        _stage2I = new float[stage2Size];
        _stage2Q = new float[stage2Size];
        _channelI = new float[stage2Size];
        _channelQ = new float[stage2Size];
        _demodL = new float[stage2Size];
        _demodR = new float[stage2Size];
        _demodMono = new float[stage2Size];
        var decimatedSize = stage2Size / _d3 + 8;
        _decimatedL = new float[decimatedSize];
        _decimatedR = new float[decimatedSize];
        _subAudio = new float[stage2Size];
    }

    public DemodMode Mode => _mode;

    public double BandwidthHz => _bandwidthHz;

    public double CwPitchHz => _cwPitchHz;

    public double CwBandwidthHz => _cwBandwidthHz;

    public bool UsesSsbPassband => _ssbPassband;

    public double SsbLowCutHz => _ssbLowCutHz;

    public double SsbHighCutHz => _ssbHighCutHz;

    public ReadOnlySpan<float> SubAudio => _subAudio.AsSpan(0, _subAudioCount);

    public int SubAudioCount => _subAudioCount;

    public double SubAudioSampleRate => _rate2;

    public RdsState RdsState => _fmStereo?.RdsState ?? RdsState.Empty;

    public void ConfigureFmStereo(double pilotLockThreshold, double maxStereoBlend) =>
        _fmStereo?.Configure(pilotLockThreshold, maxStereoBlend);

    public int Process(
        ReadOnlySpan<byte> rawIq,
        double vfoOffsetHz,
        Span<float> audioL,
        Span<float> audioR,
        out double signalDbfs,
        out bool stereoLocked,
        bool swapIq = false,
        bool fmStereoEnabled = true,
        DcOffsetCorrection dcOffset = default,
        IqImbalanceCorrection iqImbalance = default,
        bool invertSpectrum = false)
    {
        var samples = rawIq.Length / 2;
        if (samples == 0)
        {
            signalDbfs = -120.0;
            stereoLocked = false;
            return 0;
        }

        if (samples > _mixI.Length)
        {
            throw new ArgumentException("IQ block exceeds the demodulator's maximum block size.", nameof(rawIq));
        }

        var clampedOffset = Math.Clamp(vfoOffsetHz, -0.49 * _sampleRate, 0.49 * _sampleRate);
        var phaseStep = unchecked((uint)(long)Math.Round(clampedOffset / _sampleRate * 4294967296.0));
        var phase = _ncoPhase;
        const float scale = 1f / 127.5f;

        var manualI = (float)dcOffset.IOffset;
        var manualQ = (float)dcOffset.QOffset;
        var correctIq = iqImbalance.Active;
        var qGain = iqImbalance.QGain;
        var cross = iqImbalance.Cross;
        if (swapIq)
        {
            for (var n = 0; n < samples; n++)
            {
                var idx = phase >> 20;
                var c = CosTable[idx];
                var s = SinTable[idx];
                var i = (rawIq[n * 2 + 1] - 127.5f - manualQ) * scale;
                var q = (rawIq[n * 2] - 127.5f - manualI) * scale;
                if (correctIq) q = q * qGain - i * cross;
                if (invertSpectrum) q = -q;
                _mixI[n] = i * c + q * s;
                _mixQ[n] = q * c - i * s;
                phase += phaseStep;
            }
        }
        else
        {
            for (var n = 0; n < samples; n++)
            {
                var idx = phase >> 20;
                var c = CosTable[idx];
                var s = SinTable[idx];
                var i = (rawIq[n * 2] - 127.5f - manualI) * scale;
                var q = (rawIq[n * 2 + 1] - 127.5f - manualQ) * scale;
                if (correctIq) q = q * qGain - i * cross;
                if (invertSpectrum) q = -q;
                _mixI[n] = i * c + q * s;
                _mixQ[n] = q * c - i * s;
                phase += phaseStep;
            }
        }

        _ncoPhase = phase;

        var n1 = _decimator1.Process(_mixI.AsSpan(0, samples), _mixQ.AsSpan(0, samples), _stage1I, _stage1Q);
        var n2 = _decimator2.Process(_stage1I.AsSpan(0, n1), _stage1Q.AsSpan(0, n1), _stage2I, _stage2Q);
        if (n2 == 0)
        {
            signalDbfs = -120.0;
            stereoLocked = false;
            return 0;
        }

        if (_mode == DemodMode.WFM)
        {
            return ProcessWideband(n2, audioL, audioR, fmStereoEnabled, out signalDbfs, out stereoLocked);
        }

        return ProcessNarrowband(n2, audioL, audioR, out signalDbfs, out stereoLocked);
    }

    private int ProcessWideband(int count, Span<float> audioL, Span<float> audioR, bool fmStereoEnabled, out double signalDbfs, out bool stereoLocked)
    {
        _subAudioCount = 0;
        double power = 0.0;
        for (var n = 0; n < count; n++)
        {
            var i = _stage2I[n];
            var q = _stage2Q[n];
            power += i * i + q * q;
        }

        signalDbfs = 10.0 * Math.Log10(power / count + 1e-12);
        _fmStereo!.Process(_stage2I.AsSpan(0, count), _stage2Q.AsSpan(0, count), _demodL, _demodR, fmStereoEnabled);
        stereoLocked = _fmStereo.StereoLocked;

        var n3L = _audioDecimatorL!.Process(_demodL.AsSpan(0, count), _decimatedL);
        var n3R = _audioDecimatorR!.Process(_demodR.AsSpan(0, count), _decimatedR);
        var n3 = Math.Min(n3L, n3R);
        if (n3 == 0) return 0;

        var framesL = _resamplerL.Process(_decimatedL.AsSpan(0, n3), audioL);
        var framesR = _resamplerR!.Process(_decimatedR.AsSpan(0, n3), audioR);
        return Math.Min(framesL, framesR);
    }

    private int ProcessNarrowband(int count, Span<float> audioL, Span<float> audioR, out double signalDbfs, out bool stereoLocked)
    {
        _subAudioCount = 0;
        stereoLocked = false;

        if (_mode == DemodMode.CW)
        {
            var step = -TwoPi * _cwPitchHz / _rate2;
            var phase = _ssbPhase;
            for (var n = 0; n < count; n++)
            {
                var c = (float)Math.Cos(phase);
                var s = (float)Math.Sin(phase);
                var i = _stage2I[n];
                var q = _stage2Q[n];
                var shiftedI = i * c - q * s;
                var shiftedQ = i * s + q * c;
                _ssbFilter!.Process(shiftedI, shiftedQ, out var filteredI, out var filteredQ);
                _channelI[n] = filteredI;
                _channelQ[n] = filteredQ;
                _demodMono[n] = filteredI * c + filteredQ * s;
                phase += step;
                if (phase >= TwoPi) phase -= TwoPi;
                else if (phase < 0.0) phase += TwoPi;
            }

            _ssbPhase = phase;
        }
        else if (_ssbPassband && _mode is DemodMode.USB or DemodMode.LSB)
        {
            var signedCenter = _mode == DemodMode.USB ? _ssbPassbandCenterHz : -_ssbPassbandCenterHz;
            var step = -TwoPi * signedCenter / _rate2;
            var phase = _ssbPhase;
            for (var n = 0; n < count; n++)
            {
                var c = (float)Math.Cos(phase);
                var s = (float)Math.Sin(phase);
                var i = _stage2I[n];
                var q = _stage2Q[n];
                var shiftedI = i * c - q * s;
                var shiftedQ = i * s + q * c;
                _ssbFilter!.Process(shiftedI, shiftedQ, out var filteredI, out var filteredQ);
                _channelI[n] = filteredI;
                _channelQ[n] = filteredQ;
                _demodMono[n] = filteredI * c + filteredQ * s;
                phase += step;
                if (phase >= TwoPi) phase -= TwoPi;
                else if (phase < 0.0) phase += TwoPi;
            }

            _ssbPhase = phase;
        }
        else if (_mode is DemodMode.USB or DemodMode.LSB)
        {
            var step = (_mode == DemodMode.USB ? -TwoPi : TwoPi) * _ssbOffsetHz / _rate2;
            var phase = _ssbPhase;
            for (var n = 0; n < count; n++)
            {
                var c = (float)Math.Cos(phase);
                var s = (float)Math.Sin(phase);
                var i = _stage2I[n];
                var q = _stage2Q[n];
                var shiftedI = i * c - q * s;
                var shiftedQ = i * s + q * c;
                _ssbFilter!.Process(shiftedI, shiftedQ, out _channelI[n], out _channelQ[n]);
                phase += step;
                if (phase >= TwoPi) phase -= TwoPi;
                else if (phase < 0.0) phase += TwoPi;
            }

            _ssbPhase = phase;
        }
        else
        {
            for (var n = 0; n < count; n++)
            {
                _channelFilter!.Process(_stage2I[n], _stage2Q[n], out _channelI[n], out _channelQ[n]);
            }
        }

        double power = 0.0;
        for (var n = 0; n < count; n++)
        {
            var i = _channelI[n];
            var q = _channelQ[n];
            power += i * i + q * q;
        }

        signalDbfs = 10.0 * Math.Log10(power / count + 1e-12);

        switch (_mode)
        {
            case DemodMode.NFM:
            {
                var scale = _rate2 / (TwoPi * 5000.0);
                for (var n = 0; n < count; n++)
                {
                    var i = _channelI[n];
                    var q = _channelQ[n];
                    double audio = 0.0;
                    if (_hasPrevious)
                    {
                        var real = i * _previousI + q * _previousQ;
                        var imag = q * _previousI - i * _previousQ;
                        audio = Math.Atan2(imag, real) * scale;
                    }
                    else
                    {
                        _hasPrevious = true;
                    }

                    _previousI = i;
                    _previousQ = q;
                    _subAudio[n] = (float)audio;
                    var filtered = _audioLowPass!.Process(_audioHighPass!.Process((float)audio));
                    _demodMono[n] = filtered;
                }

                _subAudioCount = count;
                break;
            }
            case DemodMode.AM:
            {
                if (_amDetector == AmDetectorMode.Envelope)
                {
                    for (var n = 0; n < count; n++)
                    {
                        var i = _channelI[n];
                        var q = _channelQ[n];
                        var envelope = MathF.Sqrt(i * i + q * q);
                        _demodMono[n] = _audioLowPass!.Process(_audioHighPass!.Process(envelope));
                    }
                }
                else
                {
                    var pllPhase = _amPllPhase;
                    var pllFrequency = _amPllFrequency;
                    for (var n = 0; n < count; n++)
                    {
                        var i = _channelI[n];
                        var q = _channelQ[n];
                        var c = Math.Cos(pllPhase);
                        var s = Math.Sin(pllPhase);
                        var inPhase = (float)(i * c + q * s);
                        var quad = (float)(q * c - i * s);
                        if (Math.Abs(inPhase) > 0.01f)
                        {
                            var error = Math.Atan2(quad, inPhase);
                            pllFrequency = Math.Clamp(pllFrequency + 0.0008 * error, -0.25, 0.25);
                            pllPhase += pllFrequency + 0.018 * error;
                            if (pllPhase >= TwoPi) pllPhase -= TwoPi;
                            else if (pllPhase < 0.0) pllPhase += TwoPi;
                        }

                        var hilbert = _amHilbert!.Process(quad, out _);
                        var delayedInPhase = _amInPhaseDelay![_amInPhaseDelayPosition];
                        _amInPhaseDelay[_amInPhaseDelayPosition] = inPhase;
                        _amInPhaseDelayPosition++;
                        if (_amInPhaseDelayPosition >= _amInPhaseDelay.Length) _amInPhaseDelayPosition = 0;
                        var audio = _amDetector switch
                        {
                            AmDetectorMode.SynchronousUpper => 0.5f * (delayedInPhase - hilbert),
                            AmDetectorMode.SynchronousLower => 0.5f * (delayedInPhase + hilbert),
                            _ => delayedInPhase,
                        };
                        _demodMono[n] = _audioLowPass!.Process(_audioHighPass!.Process(audio));
                    }

                    _amPllPhase = pllPhase;
                    _amPllFrequency = pllFrequency;
                }

                break;
            }
            case DemodMode.CW:
            {
                for (var n = 0; n < count; n++)
                {
                    _demodMono[n] = _audioLowPass!.Process(_audioHighPass!.Process(_demodMono[n]));
                }

                break;
            }
            case DemodMode.USB:
            case DemodMode.LSB:
            {
                if (_ssbPassband)
                {
                    for (var n = 0; n < count; n++)
                    {
                        _demodMono[n] = _audioLowPass!.Process(_audioHighPass!.Process(_demodMono[n]));
                    }
                }
                else
                {
                    for (var n = 0; n < count; n++)
                    {
                        _demodMono[n] = _audioLowPass!.Process(_audioHighPass!.Process(_channelI[n]));
                    }
                }

                break;
            }
            default:
            {
                for (var n = 0; n < count; n++)
                {
                    _demodMono[n] = _audioLowPass!.Process(_audioHighPass!.Process(_channelI[n]));
                }

                break;
            }
        }

        var frames = _resamplerL.Process(_demodMono.AsSpan(0, count), audioL);
        audioL.Slice(0, frames).CopyTo(audioR);
        return frames;
    }

    private static float[] BuildCosTable()
    {
        var table = new float[4096];
        for (var i = 0; i < table.Length; i++)
        {
            table[i] = (float)Math.Cos(TwoPi * i / table.Length);
        }

        return table;
    }

    private static float[] BuildSinTable()
    {
        var table = new float[4096];
        for (var i = 0; i < table.Length; i++)
        {
            table[i] = (float)Math.Sin(TwoPi * i / table.Length);
        }

        return table;
    }
}
