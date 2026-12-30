namespace AetherSdr.Core.Dsp;

public enum FmDeEmphasisMode
{
    Off,
    Us50,
    Us75,
}

/// <summary>
/// Broadcast FM demodulator with 19 kHz pilot PLL and DSB-SC stereo matrix.
/// Input is complex baseband at the channel rate; output is stereo MPX-decoded audio at the same rate.
/// Also recovers the 57 kHz RDS/RBDS subcarrier from the composite baseband.
/// </summary>
public sealed class FmStereoDecoder
{
    private const double TwoPi = 2.0 * Math.PI;
    private const double PilotFrequency = 19000.0;
    private const double NominalDeviation = 75000.0;
    private const double StereoBlendRampWidth = 0.025;

    private readonly double _rate;
    private readonly BiquadCascade _pilotLowPassI;
    private readonly BiquadCascade _pilotLowPassQ;
    private readonly Biquad _pilotNotch;
    private readonly BiquadCascade _monoLowPass;
    private readonly BiquadCascade _differenceLowPass;
    private readonly OnePoleLowPass? _deEmphasisL;
    private readonly OnePoleLowPass? _deEmphasisR;
    private readonly RdsDecoder _rdsDecoder;
    private readonly double _kp;
    private readonly double _ki;
    private readonly double _nominalPilotStep;
    private readonly double _minPilotStep;
    private readonly double _maxPilotStep;

    private double _pilotPhase;
    private double _pilotStep;
    private double _pilotAmplitude;
    private double _stereoBlend;
    private double _previousI;
    private double _previousQ;
    private bool _hasPrevious;

    public FmStereoDecoder(double rate, FmDeEmphasisMode deEmphasis = FmDeEmphasisMode.Us50)
    {
        _rate = rate;
        _pilotLowPassI = BiquadCascade.ButterworthLowPass(4, 200.0, rate);
        _pilotLowPassQ = BiquadCascade.ButterworthLowPass(4, 200.0, rate);
        _pilotNotch = Biquad.Notch(PilotFrequency, rate, 8.0);
        _monoLowPass = BiquadCascade.ButterworthLowPass(4, 15000.0, rate);
        _differenceLowPass = BiquadCascade.ButterworthLowPass(4, 15000.0, rate);
        _rdsDecoder = new RdsDecoder(rate);

        var deEmphasisMicroseconds = deEmphasis switch
        {
            FmDeEmphasisMode.Us75 => 75.0,
            FmDeEmphasisMode.Us50 => 50.0,
            _ => 0.0,
        };
        if (deEmphasisMicroseconds > 0.0)
        {
            var deEmphasisCutoff = 1.0 / (TwoPi * deEmphasisMicroseconds * 1e-6);
            _deEmphasisL = new OnePoleLowPass(deEmphasisCutoff, rate);
            _deEmphasisR = new OnePoleLowPass(deEmphasisCutoff, rate);
        }

        var naturalFrequency = TwoPi * 25.0 / rate;
        _kp = 2.0 * 0.7071067811865476 * naturalFrequency;
        _ki = naturalFrequency * naturalFrequency;
        _nominalPilotStep = TwoPi * PilotFrequency / rate;
        _minPilotStep = _nominalPilotStep * 0.95;
        _maxPilotStep = _nominalPilotStep * 1.05;
        _pilotStep = _nominalPilotStep;
    }

    public bool StereoLocked { get; private set; }

    public double StereoBlend => _stereoBlend;

    public double PilotPhase => _pilotPhase;

    public double PilotAmplitude => _pilotAmplitude;

    public double PilotLockThreshold { get; set; } = 0.015;

    public double MaxStereoBlend { get; set; } = 1.0;

    public RdsState RdsState => _rdsDecoder.State;

    public void Configure(double pilotLockThreshold, double maxStereoBlend)
    {
        PilotLockThreshold = Math.Clamp(pilotLockThreshold, 0.001, 0.2);
        MaxStereoBlend = Math.Clamp(maxStereoBlend, 0.0, 1.0);
    }

    public void Process(ReadOnlySpan<float> inputI, ReadOnlySpan<float> inputQ, Span<float> outputL, Span<float> outputR, bool stereoEnabled = true)
    {
        var count = inputI.Length;
        var scale = _rate / (TwoPi * NominalDeviation);
        var threshold = Math.Clamp(PilotLockThreshold, 0.001, 0.2);
        var maxBlend = Math.Clamp(MaxStereoBlend, 0.0, 1.0);

        for (var n = 0; n < count; n++)
        {
            var i = inputI[n];
            var q = inputQ[n];

            double mpx = 0.0;
            if (_hasPrevious)
            {
                var real = i * _previousI + q * _previousQ;
                var imag = q * _previousI - i * _previousQ;
                mpx = Math.Atan2(imag, real) * scale;
            }
            else
            {
                _hasPrevious = true;
            }

            _previousI = i;
            _previousQ = q;

            var samplePilotPhase = _pilotPhase;
            var cosPilot = Math.Cos(samplePilotPhase);
            var sinPilot = Math.Sin(samplePilotPhase);
            var mixI = _pilotLowPassI.Process((float)(mpx * cosPilot));
            var mixQ = _pilotLowPassQ.Process((float)(-mpx * sinPilot));
            var error = Math.Atan2(mixQ, mixI);

            _pilotStep += _ki * error;
            if (_pilotStep < _minPilotStep) _pilotStep = _minPilotStep;
            if (_pilotStep > _maxPilotStep) _pilotStep = _maxPilotStep;
            _pilotPhase += _pilotStep + _kp * error;
            if (_pilotPhase >= TwoPi) _pilotPhase -= TwoPi;
            else if (_pilotPhase < 0.0) _pilotPhase += TwoPi;

            _rdsDecoder.ProcessSample((float)(mpx * Math.Cos(3.0 * samplePilotPhase)));

            var clean = _pilotNotch.Process((float)mpx);
            var mono = _monoLowPass.Process(clean);

            if (!stereoEnabled)
            {
                _stereoBlend = 0.0;
                _pilotAmplitude = 0.0;
                StereoLocked = false;
                outputL[n] = _deEmphasisL != null ? _deEmphasisL.Process(mono) : mono;
                outputR[n] = _deEmphasisR != null ? _deEmphasisR.Process(mono) : mono;
                continue;
            }

            var amplitude = Math.Sqrt(mixI * mixI + mixQ * mixQ);
            _pilotAmplitude += (amplitude - _pilotAmplitude) * 0.0005;
            var targetBlend = Math.Clamp((_pilotAmplitude - threshold) / StereoBlendRampWidth, 0.0, 1.0) * maxBlend;
            _stereoBlend += (targetBlend - _stereoBlend) * 0.001;
            StereoLocked = _stereoBlend > 0.5;

            var cosSubcarrier = (float)Math.Cos(2.0 * samplePilotPhase);
            var difference = _differenceLowPass.Process(clean * cosSubcarrier) * 20f;

            var left = (mono + difference) * 0.5f;
            var right = (mono - difference) * 0.5f;
            var blend = (float)_stereoBlend;
            left = mono + blend * (left - mono);
            right = mono + blend * (right - mono);

            outputL[n] = _deEmphasisL != null ? _deEmphasisL.Process(left) : left;
            outputR[n] = _deEmphasisR != null ? _deEmphasisR.Process(right) : right;
        }
    }
}
