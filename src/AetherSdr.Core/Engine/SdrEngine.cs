using System.Diagnostics;
using AetherSdr.Core.Dsp;
using AetherSdr.Core.Receivers;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace AetherSdr.Core.Engine;

/// <summary>
/// Owns the selected SDR receiver backend, DSP thread, audio output and audio recorder.
/// All public control methods are safe to call from the UI thread.
/// </summary>
public sealed class SdrEngine : IDisposable
{
    public const uint TunerMinFrequencyHz = 24_000_000;
    public const uint DirectSamplingMinFrequencyHz = 500_000;
    public const uint MaxFrequencyHz = 1_766_000_000;
    public const int FftSize = FftPolicy.DefaultSize;
    public const int MaxFftSize = FftPolicy.MaxSize;
    public const int AudioSampleRate = Demodulator.AudioSampleRate;

    private const int BlockBytes = 32768;
    private const int MaxBlockSamples = BlockBytes / 2;
    private const int RingCapacity = 4 * 1024 * 1024;
    private const int AutoTuneFftSize = 32768;
    private const int AutoTuneSnapshotBytes = AutoTuneFftSize * 2;
    private const int FftHistoryCapacityBytes = FftPolicy.MaxSize * FftPolicy.MaxAveraging * 2;

    private readonly ByteRingBuffer _ring = new(RingCapacity);
    private readonly AutoResetEvent _dataEvent = new(false);
    private readonly object _controlLock = new();
    private readonly object _tuneLock = new();
    private readonly object _configLock = new();
    private readonly object _statusLock = new();
    private readonly object _spectrumLock = new();
    private readonly object _audioLock = new();
    private readonly object _recordLock = new();
    private readonly object _snapshotLock = new();
    private readonly object _autoTuneLock = new();

    private readonly byte[] _rawBlock = new byte[BlockBytes];
    private readonly byte[] _iqSnapshot = new byte[AutoTuneSnapshotBytes];
    private int _iqSnapshotFilled;
    private SpectrumAnalyzer? _autoTuneAnalyzer;
    private float[]? _autoTuneSpectrum;
    private readonly float[] _audioL = new float[8192];
    private readonly float[] _audioR = new float[8192];
    private readonly short[] _pcm = new short[8192 * 2];
    private readonly byte[] _pcmBytes = new byte[8192 * 4];
    private readonly byte[] _fftHistory = new byte[FftHistoryCapacityBytes];
    private readonly byte[] _fftInputScratch = new byte[FftHistoryCapacityBytes];
    private readonly float[] _fftScratch = new float[FftPolicy.MaxSize];
    private readonly float[] _fftPowerScratch = new float[FftPolicy.MaxSize];
    private readonly float[] _latestSpectrum = new float[FftPolicy.MaxSize];
    private SpectrumAnalyzer _analyzer = new(FftPolicy.DefaultSize, FftWindow.Hann);
    private int _fftSize = FftPolicy.DefaultSize;
    private FftWindow _fftWindow = FftWindow.Hann;
    private int _fftAveraging = FftPolicy.DefaultAveraging;
    private int _fftOverlapPercent = FftPolicy.DefaultOverlapPercent;
    private int _fftHistoryWrite;
    private int _fftHistoryCount;
    private readonly AudioAgc _agc = new();
    private readonly AudioEqualizer _equalizer = new(Demodulator.AudioSampleRate);
    private readonly AudioCompressor _compressor = new(Demodulator.AudioSampleRate);
    private readonly NoiseReductionChain _noiseReduction = new();
    private readonly FmNoiseReduction _fmNoiseReduction = new();
    private readonly CwDecoder _cwDecoder = new(Demodulator.AudioSampleRate);
    private readonly DtmfDecoder _dtmfDecoder = new(Demodulator.AudioSampleRate);

    private ISdrReceiver? _receiver;
    private Thread? _dspThread;
    private volatile bool _running;

    private long _spectrumVersion;
    private long _lastFftTicks;
    private long _lastAutoModeTicks;
    private Demodulator? _demodulator;
    private int _demodulatorConfigVersion = -1;
    private uint _demodulatorRate;

    private double _centerFrequency = 100_000_000;
    private double _vfoFrequency = 100_000_000;
    private double _vfoOffset;

    private uint _sampleRate = 2048000;
    private uint _actualSampleRate = 2048000;
    private bool _sampleRateFallback;
    private DemodMode _mode = DemodMode.WFM;
    private AmDetectorMode _amDetector = AmDetectorMode.Envelope;
    private string _dtmfDigits = string.Empty;
    private bool _dtmfClearRequested;
    private readonly CtcssDcsDecoder _toneDecoder = new();
    private SquelchMode _squelchMode = SquelchMode.Level;
    private double _ctcssToneHz = 100.0;
    private string _dcsCode = "023";
    private DcsPolarity _dcsPolarity = DcsPolarity.Normal;
    private double _detectedCtcssHz;
    private string _detectedDcsCode = string.Empty;
    private bool _detectedDcsInverted;
    private bool _toneDecoderWasActive;
    private double _bandwidthHz = 200000;
    private double _squelchDb = -100;
    private double _volume = 0.7;
    private bool _muted;
    private bool _swapIq;
    private bool _iqImbalanceEnabled;
    private double _iqImbalanceAmplitudeDb = IqImbalancePolicy.DefaultAmplitudeDb;
    private double _iqImbalancePhaseDeg = IqImbalancePolicy.DefaultPhaseDeg;
    private DcOffsetMode _dcOffsetMode = DcOffsetMode.Off;
    private double _dcOffsetManualI;
    private double _dcOffsetManualQ;
    private double _dcOffsetAppliedI;
    private double _dcOffsetAppliedQ;
    private readonly DcOffsetCorrector _dcOffsetCorrector = new();
    private bool _fmStereoEnabled = true;
    private FmDeEmphasisMode _fmDeEmphasis = FmDeEmphasisMode.Us50;
    private double _fmPilotLockThresholdPercent = FmStereoPolicy.DefaultPilotLockThresholdPercent;
    private double _fmStereoBlendPercent = FmStereoPolicy.DefaultStereoBlendPercent;
    private double _fmNoiseReductionPercent = FmNoiseReductionPolicy.DefaultPercent;
    private double _ssbOffsetHz = 1500.0;
    private double _ssbLowCutHz = SsbPassbandPolicy.DefaultLowCutHz;
    private double _ssbHighCutHz = SsbPassbandPolicy.DefaultHighCutHz;
    private double _cwPitchHz = CwPolicy.DefaultPitchHz;
    private bool _cwDecoderEnabled = true;
    private double _cwDecoderWpm = CwPolicy.DefaultWpm;
    private double _cwDecoderThresholdPercent = CwPolicy.DefaultThresholdPercent;
    private bool _cwDecoderActive;
    private bool _cwClearRequested;
    private bool _autoModeEnabled;
    private AgcMode _agcMode = AgcMode.Medium;
    private double _agcTargetLevelPercent = AgcPolicy.DefaultTargetPercent;
    private double _agcAttackMs = 25.0;
    private double _agcReleaseMs = 300.0;
    private double _agcDecayMs = 500.0;
    private bool _compressorEnabled;
    private double _compressorThresholdDb = -18.0;
    private double _compressorRatio = 4.0;
    private double _compressorAttackMs = 10.0;
    private double _compressorReleaseMs = 150.0;
    private bool _nbEnabled;
    private double _nbLevel = 50.0;
    private bool _anlEnabled;
    private double _anlLevel = 50.0;
    private bool _notchEnabled;
    private double _notchFrequencyHz = 1000.0;
    private bool _autoNotchEnabled;
    private double _autoNotchLevel = 50.0;
    private bool _spectralNrEnabled;
    private SpectralNoiseReductionMode _spectralNrMode = SpectralNoiseReductionMode.Wiener;
    private double _spectralNrStrength = SpectralNoiseReductionPolicy.DefaultStrength;
    private bool _adaptiveFilterEnabled;
    private AdaptiveFilterMode _adaptiveFilterMode = AdaptiveFilterMode.Lms;
    private double _adaptiveFilterStrength = AdaptiveFilterPolicy.DefaultStrength;
    private bool _equalizerEnabled;
    private double[] _equalizerGains = AudioEqualizerPolicy.CreateFlatGains();
    private int _configVersion;

    private double _signalDbfs = -120;
    private bool _stereoLocked;
    private RdsState _rdsState = RdsState.Empty;
    private CwDecoderState _cwState = CwDecoderState.Empty;
    private float _audioPeak;
    private double _squelchGain = 1.0;

    private string _deviceName = "RTL-SDR";
    private string _tunerName = "Unknown tuner";
    private string? _lastError;
    private bool _biasTeeSupported;
    private bool _biasTeeOn;
    private bool _gainAuto = true;
    private int _gainTenthDb = 300;
    private bool _gainStagesSupported;
    private GainStage[] _gainStages = Array.Empty<GainStage>();
    private int[] _builtInTunerGainsTenthDb = Array.Empty<int>();
    private bool _r82xxGainStagesSupported;
    private int _r82xxLnaIndex;
    private int _r82xxMixerIndex;
    private int _r82xxVgaIndex = R82xxGainPolicy.VgaAgcIndex;
    private bool _usbTransferSupported;
    private int _usbBufferCount = RtlUsbBufferPolicy.DefaultBufferCount;
    private int _usbBufferSizeKb = RtlUsbBufferPolicy.DefaultBufferSizeKb;
    private bool _tunerFilterBandwidthSupported;
    private TunerFilterBandwidthMode _tunerFilterBandwidth = TunerFilterBandwidthMode.Auto;
    private int _ppm;
    private DspThreadPriority _dspThreadPriority = DspThreadPriority.Normal;
    private int _dspThreadAffinityCore = -1;
    private DspThreadPriority _activeDspThreadPriority = DspThreadPriority.Normal;
    private int _activeDspThreadAffinityCore = -1;
    private long _lastDataTickMs;
    private long _lastDspTickMs;
    private bool _rtlAgc;
    private bool _rtlAgcSupported = true;
    private bool _rtlAgcTuningSupported;
    private int _rtlAgcThreshold = RtlAgcTuningPolicy.DefaultThreshold;
    private int _rtlAgcAttack = RtlAgcTuningPolicy.DefaultAttack;
    private int _rtlAgcDecay = RtlAgcTuningPolicy.DefaultDecay;
    private DirectSamplingMode _directSamplingMode = DirectSamplingMode.Off;
    private bool _directSamplingSupported;
    private bool _clockSourceSupported;
    private string[] _clockSources = Array.Empty<string>();
    private string _clockSource = "Internal";
    private bool _timeSourceSupported;
    private string[] _timeSources = Array.Empty<string>();
    private string _timeSource = "Internal";
    private bool _antennaSupported;
    private string[] _antennas = Array.Empty<string>();
    private string _antenna = string.Empty;
    private bool _offsetTuningEnabled;
    private double _offsetTuningHz = 500_000.0;
    private bool _upconverterSupported;
    private bool _upconverterEnabled;
    private double _upconverterLoHz = UpconverterPolicy.DefaultLoHz;
    private UpconverterMode _upconverterMode = UpconverterMode.Sum;
    private double _hardwareCenterFrequency;
    private bool _sensorsSupported;
    private bool _gpioSupported;
    private string[] _streamArgs = Array.Empty<string>();
    private string _receiverModelId = SdrReceiverCatalog.Default.Id;
    private int[] _tunerGainsTenthDb = Array.Empty<int>();

    private WasapiOut? _wasapiOut;
    private MMDevice? _wasapiDevice;
    private BufferedWaveProvider? _audioProvider;
    private bool _audioAvailable;
    private string? _audioError;
    private string? _audioDeviceId;
    private bool _audioExclusiveMode;
    private int _audioLatencyMs = AudioOutputPolicy.SharedLatencyMs;
    private int _audioJitterBufferMs = AudioOutputPolicy.SharedBufferMs;
    private int _audioOutputSampleRate = AudioOutputPolicy.DefaultSampleRateHz;
    private AudioChannelMode _audioChannelMode = AudioChannelMode.Stereo;
    private AudioChannelMapping _audioChannelMapping = AudioChannelMapping.Stereo;
    private bool _audioExclusiveActive;
    private bool _audioExclusiveFallback;
    private string? _audioFallbackReason;
    private AudioOutputResampler? _audioResampler;

    private IRecordingEncoder? _recorder;
    private string? _recordPath;
    private string? _recordBasePath;
    private RecordingMetadata? _recordMetadata;
    private RecordingFormat _recordFormat = RecordingFormat.Wav;
    private RecordingSplitMode _recordSplitMode = RecordingSplitMode.None;
    private int _recordSplitDurationSeconds = RecordingSplitPolicy.DefaultDurationSeconds;
    private int _recordSplitSizeMb = RecordingSplitPolicy.DefaultSizeMb;
    private long _recordBytesWritten;
    private int _recordSegmentIndex = 1;
    private readonly Stopwatch _recordStopwatch = new();

    private readonly object _iqRecordLock = new();
    private readonly object _playbackLock = new();
    private FileStream? _iqRecordStream;
    private string? _iqRecordPath;
    private IqRecordingMetadata? _iqRecordMetadata;
    private int _iqRecordSampleRate;
    private long _iqRecordBytes;
    private volatile bool _playbackActive;
    private bool _playbackFinished;
    private string? _playbackPath;
    private Thread? _playbackThread;
    private int _playbackSampleRate;
    private long _playbackTotalBytes;
    private long _playbackBytesRead;
    private readonly Stopwatch _playbackStopwatch = new();

    public SdrEngine()
    {
    }

    public static IReadOnlyList<AudioOutputDevice> GetAudioOutputDevices()
    {
        var devices = new List<AudioOutputDevice>();
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var defaultDevice = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            devices.Add(new AudioOutputDevice(null, "System default", true));
            foreach (var endpoint in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                using (endpoint)
                {
                    devices.Add(new AudioOutputDevice(endpoint.ID, endpoint.FriendlyName, endpoint.ID == defaultDevice.ID));
                }
            }
        }
        catch
        {
            // Audio enumeration is best-effort; the default device may still work.
        }

        if (devices.Count == 0)
        {
            devices.Add(new AudioOutputDevice(null, "System default", true));
        }

        return devices;
    }

    public void Start(SdrStartOptions options)
    {
        Stop();

        lock (_controlLock)
        {
            var model = SdrReceiverCatalog.Get(options.ReceiverModelId);
            var receiver = SdrReceiverFactory.Create(model);
            try
            {
                _upconverterEnabled = model.Backend == SdrBackendKind.RtlSdr && options.UpconverterEnabled;
                _upconverterLoHz = UpconverterPolicy.NormalizeLoHz(options.UpconverterLoHz);
                _upconverterMode = UpconverterPolicy.NormalizeModeForLo(_upconverterLoHz, options.UpconverterMode);
                _directSamplingMode = _upconverterEnabled ? DirectSamplingMode.Off : options.DirectSampling;
                _offsetTuningEnabled = options.OffsetTuningEnabled;
                _offsetTuningHz = Math.Clamp(options.OffsetTuningHz, 50_000.0, 1_000_000.0);
                var requestedVfo = ClampFrequency(options.CenterFrequency);
                var requestedCenter = ComputeHardwareCenter(requestedVfo, options.SampleRate);
                receiver.Open(new SdrReceiverOpenOptions(
                    options.DeviceIndex,
                    options.DeviceName,
                    model.Model,
                    model.DriverKey,
                    options.SampleRate,
                    requestedCenter,
                    options.Ppm,
                    options.GainAuto,
                    options.GainTenthDb,
                    options.RtlAgc,
                    options.BiasTee,
                    _directSamplingMode,
                    options.DeviceOpenRetries,
                    options.DeviceOpenTimeoutMs,
                    options.ClockSource,
                    options.RtlAgcThreshold,
                    options.RtlAgcAttack,
                    options.RtlAgcDecay,
                    options.TimeSource,
                    options.Antenna,
                    options.GainStages,
                    options.UsbBufferCount,
                    options.UsbBufferSizeKb,
                    options.TunerFilterBandwidth,
                    _upconverterEnabled,
                    _upconverterLoHz,
                    _upconverterMode,
                    StreamArgs: options.StreamArgs,
                    CustomGainTableTenthDb: options.CustomGainTableTenthDb,
                    R82xxGainDistribution: options.R82xxGainDistribution));

                _receiver = receiver;
                var tunerName = receiver.TunerName;
                var gains = receiver.TunerGainsTenthDb;
                var builtInGains = receiver.BuiltInTunerGainsTenthDb;
                var actualRate = receiver.ActualSampleRate;
                _sampleRateFallback = receiver.SampleRateFallback;
                var actualCenter = receiver.ActualCenterFrequency;
                if (_offsetTuningEnabled)
                {
                    var desiredCenter = ComputeHardwareCenter(requestedVfo, actualRate);
                    if (Math.Abs(desiredCenter - actualCenter) > 1)
                    {
                        receiver.SetCenterFrequency(desiredCenter);
                        actualCenter = receiver.ActualCenterFrequency;
                    }
                }

                var actualGain = receiver.ActualGainTenthDb;
                var gainStagesSupported = receiver.GainStagesSupported;
                var gainStages = receiver.GainStages.ToArray();
                var r82xxGainStagesSupported = receiver.R82xxGainStagesSupported;
                var r82xxLnaIndex = receiver.R82xxLnaIndex;
                var r82xxMixerIndex = receiver.R82xxMixerIndex;
                var r82xxVgaIndex = receiver.R82xxVgaIndex;
                var usbTransferSupported = receiver.UsbTransferSupported;
                var usbBufferCount = receiver.UsbBufferCount;
                var usbBufferSizeKb = receiver.UsbBufferSizeKb;
                var tunerFilterBandwidthSupported = receiver.TunerFilterBandwidthSupported;
                var tunerFilterBandwidth = receiver.TunerFilterBandwidth;
                var upconverterSupported = receiver.UpconverterSupported;
                var upconverterEnabled = receiver.UpconverterEnabled;
                var upconverterLoHz = receiver.UpconverterLoHz;
                var upconverterMode = receiver.UpconverterMode;
                var hardwareCenter = receiver.ActualHardwareCenterFrequency;
                var biasSupported = receiver.BiasTeeSupported;
                var rtlAgcSupported = receiver.RtlAgcSupported;
                var rtlAgcTuningSupported = receiver.RtlAgcTuningSupported;
                var directSamplingSupported = receiver.DirectSamplingSupported;
                var clockSourceSupported = receiver.ClockSourceSupported;
                var clockSources = receiver.ClockSources.ToArray();
                var clockSource = receiver.ClockSource;
                var timeSourceSupported = receiver.TimeSourceSupported;
                var timeSources = receiver.TimeSources.ToArray();
                var timeSource = receiver.TimeSource;
                var antennaSupported = receiver.AntennaSupported;
                var antennas = receiver.Antennas.ToArray();
                var antenna = receiver.Antenna;
                var gpioSupported = receiver.GpioSupported;
                var streamArgs = SoapyStreamArgsPolicy.ToArray(receiver.StreamArgs);

                lock (_tuneLock)
                {
                    _centerFrequency = actualCenter;
                    _vfoFrequency = requestedVfo;
                    _vfoOffset = requestedVfo - actualCenter;
                }

                lock (_configLock)
                {
                    _sampleRate = options.SampleRate;
                    _actualSampleRate = actualRate;
                    _mode = options.Mode;
                    _amDetector = options.AmDetector;
                    var ssbCuts = SsbPassbandPolicy.Normalize(options.SsbLowCutHz, options.SsbHighCutHz);
                    _ssbLowCutHz = ssbCuts.LowCutHz;
                    _ssbHighCutHz = ssbCuts.HighCutHz;
                    _bandwidthHz = options.Mode == DemodMode.CW
                        ? CwPolicy.NormalizeBandwidthHz(options.BandwidthHz)
                        : options.Mode is DemodMode.USB or DemodMode.LSB
                            ? _ssbHighCutHz - _ssbLowCutHz
                            : options.BandwidthHz;
                    _squelchDb = options.SquelchDb;
                    _squelchMode = SquelchPolicy.NormalizeMode(options.SquelchMode);
                    _ctcssToneHz = ToneSquelchPolicy.NormalizeCtcss(options.CtcssToneHz);
                    _dcsCode = ToneSquelchPolicy.NormalizeDcs(options.DcsCode);
                    _dcsPolarity = ToneSquelchPolicy.NormalizePolarity(options.DcsPolarity);
                    _volume = options.Volume;
                    _muted = options.Muted;
                    _swapIq = options.SwapIq;
                    _iqImbalanceEnabled = options.IqImbalanceEnabled;
                    _iqImbalanceAmplitudeDb = IqImbalancePolicy.NormalizeAmplitudeDb(options.IqImbalanceAmplitudeDb);
                    _iqImbalancePhaseDeg = IqImbalancePolicy.NormalizePhaseDeg(options.IqImbalancePhaseDeg);
                    _dcOffsetMode = options.DcOffsetMode;
                    _dcOffsetManualI = DcOffsetPolicy.NormalizeManualOffset(options.DcOffsetManualI);
                    _dcOffsetManualQ = DcOffsetPolicy.NormalizeManualOffset(options.DcOffsetManualQ);
                    _dcOffsetAppliedI = 0.0;
                    _dcOffsetAppliedQ = 0.0;
                    _dcOffsetCorrector.Reset();
                    _fmStereoEnabled = options.FmStereoEnabled;
                    _fmDeEmphasis = options.FmDeEmphasis;
                    _fmPilotLockThresholdPercent = FmStereoPolicy.NormalizePilotLockThresholdPercent(options.FmPilotLockThresholdPercent);
                    _fmStereoBlendPercent = FmStereoPolicy.NormalizeStereoBlendPercent(options.FmStereoBlendPercent);
                    _fmNoiseReductionPercent = FmNoiseReductionPolicy.NormalizePercent(options.FmNoiseReductionPercent);
                    _ssbOffsetHz = Math.Clamp(options.SsbOffsetHz, 100.0, 10000.0);
                    _cwPitchHz = CwPolicy.NormalizePitchHz(options.CwPitchHz);
                    _cwDecoderEnabled = options.CwDecoderEnabled;
                    _cwDecoderWpm = CwPolicy.NormalizeWpm(options.CwDecoderWpm);
                    _cwDecoderThresholdPercent = CwPolicy.NormalizeThresholdPercent(options.CwDecoderThresholdPercent);
                    _cwClearRequested = false;
                    _autoModeEnabled = options.AutoModeEnabled;
                    _agcMode = options.AgcMode;
                    _agcTargetLevelPercent = AgcPolicy.NormalizeTargetPercent(options.AgcTargetLevelPercent);
                    _agcAttackMs = AgcPolicy.NormalizeAttackMs(options.AgcAttackMs);
                    _agcReleaseMs = AgcPolicy.NormalizeReleaseMs(options.AgcReleaseMs);
                    _agcDecayMs = AgcPolicy.NormalizeDecayMs(options.AgcDecayMs);
                    _compressorEnabled = options.CompressorEnabled;
                    _compressorThresholdDb = Math.Clamp(options.CompressorThresholdDb, -60.0, 0.0);
                    _compressorRatio = Math.Clamp(options.CompressorRatio, 1.0, 20.0);
                    _compressorAttackMs = Math.Clamp(options.CompressorAttackMs, 0.1, 100.0);
                    _compressorReleaseMs = Math.Clamp(options.CompressorReleaseMs, 10.0, 1000.0);
                    _nbEnabled = options.NbEnabled;
                    _nbLevel = Math.Clamp(options.NbLevel, 0.0, 100.0);
                    _anlEnabled = options.AnlEnabled;
                    _anlLevel = Math.Clamp(options.AnlLevel, 0.0, 100.0);
                    _notchEnabled = options.NotchEnabled;
                    _notchFrequencyHz = Math.Clamp(options.NotchFrequencyHz, 50.0, 5000.0);
                    _autoNotchEnabled = options.AutoNotchEnabled;
                    _autoNotchLevel = Math.Clamp(options.AutoNotchLevel, 0.0, 100.0);
                    _spectralNrEnabled = options.SpectralNrEnabled;
                    _spectralNrMode = SpectralNoiseReductionPolicy.NormalizeMode(options.SpectralNrMode);
                    _spectralNrStrength = SpectralNoiseReductionPolicy.NormalizeStrength(options.SpectralNrStrength);
                    _adaptiveFilterEnabled = options.AdaptiveFilterEnabled;
                    _adaptiveFilterMode = AdaptiveFilterPolicy.NormalizeMode(options.AdaptiveFilterMode);
                    _adaptiveFilterStrength = AdaptiveFilterPolicy.NormalizeStrength(options.AdaptiveFilterStrength);
                    _equalizerEnabled = options.EqualizerEnabled;
                    _equalizerGains = AudioEqualizerPolicy.ParseGains(options.EqualizerGains);
                    _offsetTuningEnabled = options.OffsetTuningEnabled;
                    _offsetTuningHz = Math.Clamp(options.OffsetTuningHz, 50_000.0, 1_000_000.0);
                    _dspThreadPriority = ThreadTuningPolicy.NormalizePriority(options.DspThreadPriority);
                    _dspThreadAffinityCore = ThreadTuningPolicy.NormalizeAffinityCore(options.DspThreadAffinityCore);
                    _upconverterEnabled = upconverterEnabled;
                    _upconverterLoHz = upconverterLoHz;
                    _upconverterMode = upconverterMode;
                    _configVersion++;
                }

                lock (_statusLock)
                {
                    _deviceName = options.DeviceName;
                    _tunerName = tunerName;
                    _tunerGainsTenthDb = gains;
                    _builtInTunerGainsTenthDb = builtInGains;
                    _gainAuto = options.GainAuto;
                    _gainTenthDb = actualGain;
                    _gainStagesSupported = gainStagesSupported;
                    _gainStages = gainStages;
                    _r82xxGainStagesSupported = r82xxGainStagesSupported;
                    _r82xxLnaIndex = r82xxLnaIndex;
                    _r82xxMixerIndex = r82xxMixerIndex;
                    _r82xxVgaIndex = r82xxVgaIndex;
                    _usbTransferSupported = usbTransferSupported;
                    _usbBufferCount = usbBufferCount;
                    _usbBufferSizeKb = usbBufferSizeKb;
                    _tunerFilterBandwidthSupported = tunerFilterBandwidthSupported;
                    _tunerFilterBandwidth = tunerFilterBandwidth;
                    _ppm = options.Ppm;
                    _rtlAgc = options.RtlAgc;
                    _rtlAgcTuningSupported = rtlAgcTuningSupported;
                    _rtlAgcThreshold = RtlAgcTuningPolicy.NormalizeThreshold(options.RtlAgcThreshold);
                    _rtlAgcAttack = RtlAgcTuningPolicy.NormalizeAttack(options.RtlAgcAttack);
                    _rtlAgcDecay = RtlAgcTuningPolicy.NormalizeDecay(options.RtlAgcDecay);
                    _biasTeeSupported = biasSupported;
                    _biasTeeOn = biasSupported && options.BiasTee;
                    _rtlAgcSupported = rtlAgcSupported;
                    _directSamplingSupported = directSamplingSupported;
                    _directSamplingMode = _upconverterEnabled ? DirectSamplingMode.Off : options.DirectSampling;
                    _upconverterSupported = upconverterSupported;
                    _upconverterEnabled = upconverterEnabled;
                    _upconverterLoHz = upconverterLoHz;
                    _upconverterMode = upconverterMode;
                    _hardwareCenterFrequency = hardwareCenter;
                    _sensorsSupported = receiver.BackendName == "SoapySDR";
                    _gpioSupported = gpioSupported;
                    _streamArgs = streamArgs;
                    _clockSourceSupported = clockSourceSupported;
                    _clockSources = clockSources;
                    _clockSource = string.IsNullOrWhiteSpace(clockSource) ? "Internal" : clockSource;
                    _timeSourceSupported = timeSourceSupported;
                    _timeSources = timeSources;
                    _timeSource = string.IsNullOrWhiteSpace(timeSource) ? "Internal" : timeSource;
                    _antennaSupported = antennaSupported;
                    _antennas = antennas;
                    _antenna = string.IsNullOrWhiteSpace(antenna) ? string.Empty : antenna;
                    _receiverModelId = model.Id;
                    _lastError = null;
                    _signalDbfs = -120;
                    _stereoLocked = false;
                    _rdsState = RdsState.Empty;
                    _cwState = CwDecoderState.Empty;
                    _audioPeak = 0;
                }

                _audioDeviceId = options.AudioDeviceId;
                _ring.Clear();
                lock (_snapshotLock)
                {
                    _iqSnapshotFilled = 0;
                }
                _demodulator = null;
                _demodulatorConfigVersion = -1;
                _demodulatorRate = 0;
                _squelchGain = 1.0;
                _lastFftTicks = 0;
                _lastAutoModeTicks = 0;
                lock (_spectrumLock)
                {
                    _fftHistoryWrite = 0;
                    _fftHistoryCount = 0;
                    Array.Fill(_latestSpectrum, -140f);
                    _spectrumVersion++;
                }
                _agc.Reset();
                _equalizer.Reset();
                _compressor.Reset();
                _noiseReduction.Reset();
                _fmNoiseReduction.Reset();
                _cwDecoder.Clear();
                _cwDecoderActive = false;
                _dtmfDecoder.Clear();
                _dtmfDigits = string.Empty;
                _toneDecoder.Reset();
                _toneDecoderWasActive = false;
                _detectedCtcssHz = 0;
                _detectedDcsCode = string.Empty;
                _detectedDcsInverted = false;

                StartAudioOutput(options.AudioDeviceId);

                _running = true;
                var startTick = Environment.TickCount64;
                Volatile.Write(ref _lastDataTickMs, startTick);
                Volatile.Write(ref _lastDspTickMs, startTick);
                _dspThread = new Thread(DspLoop) { IsBackground = true, Name = "AetherSDR DSP" };
                _dspThread.Start();
                receiver.Start(OnReceiverData, OnReceiverError);
            }
            catch
            {
                _running = false;
                StopAudioOutput();
                try
                {
                    receiver.Dispose();
                }
                catch
                {
                    // Ignore cleanup failures while propagating the original error.
                }

                _receiver = null;
                throw;
            }
        }
    }

    public void Stop()
    {
        _running = false;
        lock (_playbackLock)
        {
            _playbackActive = false;
        }

        var receiver = _receiver;
        if (receiver != null)
        {
            try
            {
                receiver.Stop();
            }
            catch
            {
                // The device may already be gone.
            }
        }

        _dataEvent.Set();

        var dspThread = _dspThread;
        _dspThread = null;
        if (dspThread != null && dspThread != Thread.CurrentThread)
        {
            dspThread.Join(2000);
        }

        var playbackThread = _playbackThread;
        _playbackThread = null;
        if (playbackThread != null && playbackThread != Thread.CurrentThread)
        {
            playbackThread.Join(2000);
        }

        StopAudioOutput();
        StopRecording();
        StopIqRecording();
        _playbackStopwatch.Stop();
        lock (_playbackLock)
        {
            _playbackActive = false;
            _playbackFinished = false;
            _playbackPath = null;
            _playbackSampleRate = 0;
            _playbackTotalBytes = 0;
            _playbackBytesRead = 0;
        }

        lock (_controlLock)
        {
            if (_receiver != null)
            {
                try
                {
                    _receiver.Dispose();
                }
                catch
                {
                    // Ignore close failures during shutdown.
                }

                _receiver = null;
            }
        }

        _ring.Clear();
        lock (_snapshotLock)
        {
            _iqSnapshotFilled = 0;
        }
        _lastAutoModeTicks = 0;
        _fmNoiseReduction.Reset();
        _cwDecoder.Clear();
        _cwDecoderActive = false;
        _dtmfDecoder.Clear();
        _dtmfDigits = string.Empty;
        _toneDecoder.Reset();
        _toneDecoderWasActive = false;
        _detectedCtcssHz = 0;
        _detectedDcsCode = string.Empty;
        _detectedDcsInverted = false;
        lock (_statusLock)
        {
            _signalDbfs = -120;
            _stereoLocked = false;
            _cwState = CwDecoderState.Empty;
            _audioPeak = 0;
            _hardwareCenterFrequency = 0;
            _sensorsSupported = false;
            _gpioSupported = false;
            _streamArgs = Array.Empty<string>();
        }
    }

    public void TuneTo(double frequencyHz)
    {
        if (_playbackActive)
        {
            SetPlaybackVfo(frequencyHz);
            return;
        }

        var requested = ClampFrequency(frequencyHz);
        var hardwareCenter = ComputeHardwareCenter(requested, _actualSampleRate);
        uint actual = hardwareCenter;
        uint actualHardware = 0;

        lock (_controlLock)
        {
            if (_receiver != null)
            {
                _receiver.SetCenterFrequency(hardwareCenter);
                var readBack = _receiver.ActualCenterFrequency;
                if (readBack != 0) actual = readBack;
                actualHardware = _receiver.ActualHardwareCenterFrequency;
            }
        }

        double previousVfo;
        lock (_tuneLock)
        {
            previousVfo = _vfoFrequency;
            _centerFrequency = actual;
            _vfoFrequency = requested;
            _vfoOffset = requested - actual;
        }

        if (Math.Abs(requested - previousVfo) > 1.0) ResetToneDetection();

        lock (_statusLock)
        {
            _hardwareCenterFrequency = actualHardware;
        }
    }

    public void SetVfoFrequency(double frequencyHz)
    {
        if (_playbackActive)
        {
            SetPlaybackVfo(frequencyHz);
            return;
        }

        var requested = ClampFrequency(frequencyHz);
        double center;
        double previousVfo;
        uint rate;
        lock (_tuneLock)
        {
            center = _centerFrequency;
            previousVfo = _vfoFrequency;
            rate = _actualSampleRate;
        }

        var maxOffset = 0.42 * rate;
        if (Math.Abs(requested - center) > maxOffset)
        {
            TuneTo(requested);
            return;
        }

        lock (_tuneLock)
        {
            _vfoFrequency = requested;
            _vfoOffset = requested - _centerFrequency;
        }

        if (Math.Abs(requested - previousVfo) > 1.0) ResetToneDetection();
    }

    public void SetGain(bool auto, int gainTenthDb)
    {
        var actualGain = gainTenthDb;
        GainStage[] stages = Array.Empty<GainStage>();
        var stagesSupported = false;
        var r82xxSupported = false;
        var lnaIndex = 0;
        var mixerIndex = 0;
        var vgaIndex = R82xxGainPolicy.VgaAgcIndex;
        lock (_controlLock)
        {
            if (_receiver != null)
            {
                _receiver.SetGain(auto, gainTenthDb);
                actualGain = _receiver.ActualGainTenthDb;
                stages = _receiver.GainStages.ToArray();
                stagesSupported = _receiver.GainStagesSupported;
                r82xxSupported = _receiver.R82xxGainStagesSupported;
                lnaIndex = _receiver.R82xxLnaIndex;
                mixerIndex = _receiver.R82xxMixerIndex;
                vgaIndex = _receiver.R82xxVgaIndex;
            }
        }

        lock (_statusLock)
        {
            _gainAuto = auto;
            if (!auto) _gainTenthDb = actualGain;
            _gainStages = stages;
            _gainStagesSupported = stagesSupported;
            _r82xxGainStagesSupported = r82xxSupported;
            _r82xxLnaIndex = lnaIndex;
            _r82xxMixerIndex = mixerIndex;
            _r82xxVgaIndex = vgaIndex;
        }
    }

    public bool SetGainTable(IReadOnlyList<int>? customGainTable)
    {
        bool auto;
        int currentGain;
        lock (_statusLock)
        {
            auto = _gainAuto;
            currentGain = _gainTenthDb;
        }

        var applied = false;
        var actualGain = currentGain;
        int[] gains = Array.Empty<int>();
        GainStage[] stages = Array.Empty<GainStage>();
        var stagesSupported = false;
        var r82xxSupported = false;
        var lnaIndex = 0;
        var mixerIndex = 0;
        var vgaIndex = R82xxGainPolicy.VgaAgcIndex;
        lock (_controlLock)
        {
            if (_receiver == null) return false;
            applied = _receiver.SetGainTable(customGainTable);
            if (!applied) return false;
            gains = _receiver.TunerGainsTenthDb.ToArray();
            if (!auto && gains.Length > 0)
            {
                var targetGain = gains.OrderBy(g => Math.Abs(g - currentGain)).First();
                if (targetGain != currentGain)
                {
                    _receiver.SetGain(false, targetGain);
                }
            }

            actualGain = _receiver.ActualGainTenthDb;
            stages = _receiver.GainStages.ToArray();
            stagesSupported = _receiver.GainStagesSupported;
            r82xxSupported = _receiver.R82xxGainStagesSupported;
            lnaIndex = _receiver.R82xxLnaIndex;
            mixerIndex = _receiver.R82xxMixerIndex;
            vgaIndex = _receiver.R82xxVgaIndex;
        }

        lock (_statusLock)
        {
            _tunerGainsTenthDb = gains;
            if (!auto) _gainTenthDb = actualGain;
            _gainStages = stages;
            _gainStagesSupported = stagesSupported;
            _r82xxGainStagesSupported = r82xxSupported;
            _r82xxLnaIndex = lnaIndex;
            _r82xxMixerIndex = mixerIndex;
            _r82xxVgaIndex = vgaIndex;
        }

        return true;
    }

    public bool SetR82xxGainStage(string name, int index)
    {
        bool auto;
        int currentGain;
        lock (_statusLock)
        {
            auto = _gainAuto;
            currentGain = _gainTenthDb;
        }

        if (auto) return false;

        var applied = false;
        var actualGain = currentGain;
        var supported = false;
        var lnaIndex = 0;
        var mixerIndex = 0;
        var vgaIndex = R82xxGainPolicy.VgaAgcIndex;
        lock (_controlLock)
        {
            if (_receiver == null) return false;
            applied = _receiver.SetR82xxGainStage(name, index);
            if (applied)
            {
                actualGain = _receiver.ActualGainTenthDb;
                supported = _receiver.R82xxGainStagesSupported;
                lnaIndex = _receiver.R82xxLnaIndex;
                mixerIndex = _receiver.R82xxMixerIndex;
                vgaIndex = _receiver.R82xxVgaIndex;
            }
        }

        if (!applied) return false;

        lock (_statusLock)
        {
            _gainTenthDb = actualGain;
            _r82xxGainStagesSupported = supported;
            _r82xxLnaIndex = lnaIndex;
            _r82xxMixerIndex = mixerIndex;
            _r82xxVgaIndex = vgaIndex;
        }

        return true;
    }

    public bool SetR82xxGainDistribution(int lnaIndex, int mixerIndex, int vgaIndex)
    {
        bool auto;
        int currentGain;
        lock (_statusLock)
        {
            auto = _gainAuto;
            currentGain = _gainTenthDb;
        }

        if (auto) return false;

        var applied = false;
        var actualGain = currentGain;
        var supported = false;
        var actualLna = 0;
        var actualMixer = 0;
        var actualVga = R82xxGainPolicy.VgaAgcIndex;
        lock (_controlLock)
        {
            if (_receiver == null) return false;
            applied = _receiver.SetR82xxGainDistribution(lnaIndex, mixerIndex, vgaIndex);
            if (applied)
            {
                actualGain = _receiver.ActualGainTenthDb;
                supported = _receiver.R82xxGainStagesSupported;
                actualLna = _receiver.R82xxLnaIndex;
                actualMixer = _receiver.R82xxMixerIndex;
                actualVga = _receiver.R82xxVgaIndex;
            }
        }

        if (!applied) return false;

        lock (_statusLock)
        {
            _gainTenthDb = actualGain;
            _r82xxGainStagesSupported = supported;
            _r82xxLnaIndex = actualLna;
            _r82xxMixerIndex = actualMixer;
            _r82xxVgaIndex = actualVga;
        }

        return true;
    }

    public bool SetTunerFilterBandwidth(TunerFilterBandwidthMode mode)
    {
        var normalized = TunerFilterBandwidthPolicy.Normalize(mode);
        var applied = false;
        var actual = normalized;
        var supported = false;
        lock (_controlLock)
        {
            if (_receiver != null)
            {
                applied = _receiver.SetTunerFilterBandwidth(normalized);
                actual = _receiver.TunerFilterBandwidth;
                supported = _receiver.TunerFilterBandwidthSupported;
            }
        }

        lock (_statusLock)
        {
            _tunerFilterBandwidthSupported = supported;
            if (applied) _tunerFilterBandwidth = actual;
        }

        return applied;
    }

    public bool SetGainStage(string name, int tenthDb)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        bool auto;
        lock (_statusLock)
        {
            auto = _gainAuto;
        }

        if (auto) return false;

        var applied = false;
        var actualGain = _gainTenthDb;
        GainStage[] stages = Array.Empty<GainStage>();
        var stagesSupported = false;
        var r82xxSupported = false;
        var lnaIndex = 0;
        var mixerIndex = 0;
        var vgaIndex = R82xxGainPolicy.VgaAgcIndex;
        lock (_controlLock)
        {
            if (_receiver != null)
            {
                applied = _receiver.SetGainStage(name, tenthDb);
                if (applied)
                {
                    actualGain = _receiver.ActualGainTenthDb;
                    stages = _receiver.GainStages.ToArray();
                    stagesSupported = _receiver.GainStagesSupported;
                    r82xxSupported = _receiver.R82xxGainStagesSupported;
                    lnaIndex = _receiver.R82xxLnaIndex;
                    mixerIndex = _receiver.R82xxMixerIndex;
                    vgaIndex = _receiver.R82xxVgaIndex;
                }
            }
        }

        if (!applied) return false;

        lock (_statusLock)
        {
            _gainTenthDb = actualGain;
            _gainStages = stages;
            _gainStagesSupported = stagesSupported;
            _r82xxGainStagesSupported = r82xxSupported;
            _r82xxLnaIndex = lnaIndex;
            _r82xxMixerIndex = mixerIndex;
            _r82xxVgaIndex = vgaIndex;
        }

        return true;
    }

    public void SetPpm(int ppm)
    {
        ppm = Math.Clamp(ppm, -100, 100);
        lock (_controlLock)
        {
            _receiver?.SetPpm(ppm);
        }

        lock (_statusLock)
        {
            _ppm = ppm;
        }
    }

    public void SetRtlAgc(bool enabled)
    {
        lock (_controlLock)
        {
            _receiver?.SetRtlAgc(enabled);
        }

        lock (_statusLock)
        {
            _rtlAgc = enabled;
        }
    }

    public void SetRtlAgcTuning(int threshold, int attack, int decay)
    {
        var normalizedThreshold = RtlAgcTuningPolicy.NormalizeThreshold(threshold);
        var normalizedAttack = RtlAgcTuningPolicy.NormalizeAttack(attack);
        var normalizedDecay = RtlAgcTuningPolicy.NormalizeDecay(decay);
        lock (_controlLock)
        {
            _receiver?.SetRtlAgcTuning(normalizedThreshold, normalizedAttack, normalizedDecay);
        }

        lock (_statusLock)
        {
            _rtlAgcThreshold = normalizedThreshold;
            _rtlAgcAttack = normalizedAttack;
            _rtlAgcDecay = normalizedDecay;
        }
    }

    public bool SetBiasTee(bool enabled)
    {
        bool supported;
        lock (_statusLock)
        {
            supported = _biasTeeSupported;
        }

        if (!supported) return false;

        lock (_controlLock)
        {
            if (_receiver != null && !_receiver.SetBiasTee(enabled))
            {
                return false;
            }
        }

        lock (_statusLock)
        {
            _biasTeeOn = enabled;
        }

        return true;
    }

    public bool SetDirectSampling(DirectSamplingMode mode)
    {
        lock (_configLock)
        {
            if (_upconverterEnabled) return false;
        }

        var applied = true;
        ISdrReceiver? receiver;
        lock (_controlLock)
        {
            receiver = _receiver;
            if (receiver != null)
            {
                applied = receiver.SetDirectSampling(mode);
            }
        }

        lock (_statusLock)
        {
            _directSamplingMode = mode;
            if (receiver != null)
            {
                _directSamplingSupported = applied;
            }
        }

        return applied;
    }

    public void SetFmDeEmphasis(FmDeEmphasisMode mode)
    {
        lock (_configLock)
        {
            _fmDeEmphasis = mode;
            _configVersion++;
        }
    }

    public void SetAgcMode(AgcMode mode)
    {
        lock (_configLock)
        {
            _agcMode = mode;
        }
    }

    public void SetAgcSettings(double targetLevelPercent, double attackMs, double releaseMs, double decayMs)
    {
        lock (_configLock)
        {
            _agcTargetLevelPercent = AgcPolicy.NormalizeTargetPercent(targetLevelPercent);
            _agcAttackMs = AgcPolicy.NormalizeAttackMs(attackMs);
            _agcReleaseMs = AgcPolicy.NormalizeReleaseMs(releaseMs);
            _agcDecayMs = AgcPolicy.NormalizeDecayMs(decayMs);
        }
    }

    public void SetFmStereoSettings(double pilotLockThresholdPercent, double stereoBlendPercent)
    {
        lock (_configLock)
        {
            _fmPilotLockThresholdPercent = FmStereoPolicy.NormalizePilotLockThresholdPercent(pilotLockThresholdPercent);
            _fmStereoBlendPercent = FmStereoPolicy.NormalizeStereoBlendPercent(stereoBlendPercent);
        }
    }

    public void SetCompressor(bool enabled, double thresholdDb, double ratio, double attackMs, double releaseMs)
    {
        lock (_configLock)
        {
            _compressorEnabled = enabled;
            _compressorThresholdDb = Math.Clamp(thresholdDb, -60.0, 0.0);
            _compressorRatio = Math.Clamp(ratio, 1.0, 20.0);
            _compressorAttackMs = Math.Clamp(attackMs, 0.1, 100.0);
            _compressorReleaseMs = Math.Clamp(releaseMs, 10.0, 1000.0);
        }
    }

    public bool SetClockSource(string source)
    {
        if (string.IsNullOrWhiteSpace(source)) return false;
        ISdrReceiver? receiver;
        bool applied;
        lock (_controlLock)
        {
            receiver = _receiver;
            applied = receiver != null && receiver.SetClockSource(source);
        }

        if (!applied) return false;

        lock (_statusLock)
        {
            _clockSource = string.IsNullOrWhiteSpace(receiver!.ClockSource) ? source : receiver.ClockSource;
        }

        return true;
    }

    public bool SetGpioDirection(string bank, uint mask)
    {
        if (string.IsNullOrWhiteSpace(bank)) return false;
        lock (_controlLock)
        {
            return _receiver != null && _receiver.SetGpioDirection(bank.Trim(), mask);
        }
    }

    public bool WriteGpio(string bank, uint value)
    {
        if (string.IsNullOrWhiteSpace(bank)) return false;
        lock (_controlLock)
        {
            return _receiver != null && _receiver.WriteGpio(bank.Trim(), value);
        }
    }

    public bool SetTimeSource(string source)
    {
        if (string.IsNullOrWhiteSpace(source)) return false;
        ISdrReceiver? receiver;
        bool applied;
        lock (_controlLock)
        {
            receiver = _receiver;
            applied = receiver != null && receiver.SetTimeSource(source);
        }

        if (!applied) return false;

        lock (_statusLock)
        {
            _timeSource = string.IsNullOrWhiteSpace(receiver!.TimeSource) ? source : receiver.TimeSource;
        }

        return true;
    }

    public bool SetAntenna(string antenna)
    {
        if (string.IsNullOrWhiteSpace(antenna)) return false;
        ISdrReceiver? receiver;
        bool applied;
        lock (_controlLock)
        {
            receiver = _receiver;
            applied = receiver != null && receiver.SetAntenna(antenna);
        }

        if (!applied) return false;

        lock (_statusLock)
        {
            _antenna = string.IsNullOrWhiteSpace(receiver!.Antenna) ? antenna : receiver.Antenna;
        }

        return true;
    }

    public bool SetUpconverter(bool enabled, double loHz, UpconverterMode mode = UpconverterMode.Sum)
    {
        var normalized = UpconverterPolicy.NormalizeLoHz(loHz);
        var normalizedMode = UpconverterPolicy.NormalizeModeForLo(normalized, mode);
        if (enabled && UpconverterPolicy.NormalizeMode(mode) == UpconverterMode.Difference && normalizedMode != UpconverterMode.Difference)
        {
            return false;
        }

        ISdrReceiver? receiver;
        lock (_controlLock)
        {
            receiver = _receiver;
        }

        var supported = receiver?.UpconverterSupported ??
            SdrReceiverCatalog.Get(_receiverModelId).Backend == SdrBackendKind.RtlSdr;
        if (!supported) return false;
        if (receiver != null && !receiver.SetUpconverter(enabled, normalized, normalizedMode)) return false;

        lock (_configLock)
        {
            _upconverterEnabled = enabled;
            _upconverterLoHz = normalized;
            _upconverterMode = normalizedMode;
            if (enabled) _directSamplingMode = DirectSamplingMode.Off;
        }

        lock (_statusLock)
        {
            _upconverterSupported = supported;
            _upconverterEnabled = enabled;
            _upconverterLoHz = normalized;
            _upconverterMode = normalizedMode;
            if (enabled) _directSamplingMode = DirectSamplingMode.Off;
        }

        if (_running)
        {
            double vfo;
            lock (_tuneLock)
            {
                vfo = _vfoFrequency;
            }

            TuneTo(ClampFrequency(vfo));
        }

        return true;
    }

    public void SetOffsetTuning(bool enabled, double offsetHz)
    {
        lock (_configLock)
        {
            _offsetTuningEnabled = enabled;
            _offsetTuningHz = Math.Clamp(offsetHz, 50_000.0, 1_000_000.0);
        }

        double vfo;
        lock (_tuneLock)
        {
            vfo = _vfoFrequency;
        }

        if (_running)
        {
            TuneTo(vfo);
        }
    }

    public void SetAmDetector(AmDetectorMode mode)
    {
        lock (_configLock)
        {
            if (_amDetector == mode) return;
            _amDetector = mode;
            _configVersion++;
        }
    }

    public void ClearDtmf()
    {
        lock (_configLock)
        {
            _dtmfClearRequested = true;
        }
        lock (_statusLock)
        {
            _dtmfDigits = string.Empty;
        }
    }

    public void SetMode(DemodMode mode, double bandwidthHz)
    {
        lock (_configLock)
        {
            _mode = mode;
            _bandwidthHz = mode == DemodMode.CW
                ? CwPolicy.NormalizeBandwidthHz(bandwidthHz)
                : mode is DemodMode.USB or DemodMode.LSB
                    ? _ssbHighCutHz - _ssbLowCutHz
                    : Math.Clamp(bandwidthHz, 500.0, 300000.0);
            _configVersion++;
        }
    }

    public void SetSsbPassband(double lowCutHz, double highCutHz)
    {
        lock (_configLock)
        {
            var normalized = SsbPassbandPolicy.Normalize(lowCutHz, highCutHz);
            _ssbLowCutHz = normalized.LowCutHz;
            _ssbHighCutHz = normalized.HighCutHz;
            _ssbOffsetHz = (_ssbLowCutHz + _ssbHighCutHz) * 0.5;
            if (_mode is DemodMode.USB or DemodMode.LSB)
            {
                _bandwidthHz = _ssbHighCutHz - _ssbLowCutHz;
            }

            _configVersion++;
        }
    }

    public void SetFmNoiseReduction(double percent)
    {
        lock (_configLock)
        {
            _fmNoiseReductionPercent = FmNoiseReductionPolicy.NormalizePercent(percent);
        }
    }

    public void SetSquelch(double dbfs)
    {
        lock (_configLock)
        {
            _squelchDb = Math.Clamp(dbfs, -100.0, 0.0);
        }
    }

    public void SetSquelchMode(SquelchMode mode, double ctcssHz, string? dcsCode, DcsPolarity dcsPolarity = DcsPolarity.Normal)
    {
        lock (_configLock)
        {
            _squelchMode = SquelchPolicy.NormalizeMode(mode);
            _ctcssToneHz = ToneSquelchPolicy.NormalizeCtcss(ctcssHz);
            _dcsCode = ToneSquelchPolicy.NormalizeDcs(dcsCode);
            _dcsPolarity = ToneSquelchPolicy.NormalizePolarity(dcsPolarity);
        }
    }

    public void ResetToneDetection()
    {
        lock (_statusLock)
        {
            _toneDecoder.Reset();
            _detectedCtcssHz = 0;
            _detectedDcsCode = string.Empty;
            _detectedDcsInverted = false;
        }
    }

    public void SetVolume(double volume)
    {
        lock (_configLock)
        {
            _volume = Math.Clamp(volume, 0.0, 1.0);
        }
    }

    public void SetMute(bool muted)
    {
        lock (_configLock)
        {
            _muted = muted;
        }
    }

    public void SetSwapIq(bool enabled)
    {
        lock (_configLock)
        {
            _swapIq = enabled;
            _configVersion++;
        }
    }

    public void SetDcOffset(DcOffsetMode mode, double manualI, double manualQ)
    {
        lock (_configLock)
        {
            _dcOffsetMode = mode;
            _dcOffsetManualI = DcOffsetPolicy.NormalizeManualOffset(manualI);
            _dcOffsetManualQ = DcOffsetPolicy.NormalizeManualOffset(manualQ);
            _dcOffsetAppliedI = 0.0;
            _dcOffsetAppliedQ = 0.0;
            _dcOffsetCorrector.Reset();
        }
    }

    public void SetIqImbalance(bool enabled, double amplitudeDb, double phaseDeg)
    {
        lock (_configLock)
        {
            _iqImbalanceEnabled = enabled;
            _iqImbalanceAmplitudeDb = IqImbalancePolicy.NormalizeAmplitudeDb(amplitudeDb);
            _iqImbalancePhaseDeg = IqImbalancePolicy.NormalizePhaseDeg(phaseDeg);
        }
    }

    public void SetFmStereo(bool enabled)
    {
        lock (_configLock)
        {
            _fmStereoEnabled = enabled;
        }
    }

    public void SetSsbOffset(double offsetHz)
    {
        lock (_configLock)
        {
            _ssbOffsetHz = Math.Clamp(offsetHz, 100.0, 10000.0);
            _configVersion++;
        }
    }

    public void SetCwSettings(double pitchHz, double wpm, double thresholdPercent, bool decoderEnabled)
    {
        lock (_configLock)
        {
            var normalizedPitch = CwPolicy.NormalizePitchHz(pitchHz);
            if (Math.Abs(normalizedPitch - _cwPitchHz) > 0.01)
            {
                _cwPitchHz = normalizedPitch;
                _configVersion++;
            }

            _cwDecoderWpm = CwPolicy.NormalizeWpm(wpm);
            _cwDecoderThresholdPercent = CwPolicy.NormalizeThresholdPercent(thresholdPercent);
            _cwDecoderEnabled = decoderEnabled;
        }
    }

    public void ClearCwDecodedText()
    {
        lock (_configLock)
        {
            _cwClearRequested = true;
        }

        lock (_statusLock)
        {
            _cwState = CwDecoderState.Empty;
        }
    }

    public void SetAutoMode(bool enabled)
    {
        lock (_configLock)
        {
            _autoModeEnabled = enabled;
        }
    }

    public void SetNoiseBlanker(bool enabled, double level)
    {
        lock (_configLock)
        {
            _nbEnabled = enabled;
            _nbLevel = Math.Clamp(level, 0.0, 100.0);
        }
    }

    public void SetAnl(bool enabled, double level)
    {
        lock (_configLock)
        {
            _anlEnabled = enabled;
            _anlLevel = Math.Clamp(level, 0.0, 100.0);
        }
    }

    public void SetNotch(bool enabled, double frequencyHz)
    {
        lock (_configLock)
        {
            _notchEnabled = enabled;
            _notchFrequencyHz = Math.Clamp(frequencyHz, 50.0, 5000.0);
        }
    }

    public void SetAutoNotch(bool enabled, double level)
    {
        lock (_configLock)
        {
            _autoNotchEnabled = enabled;
            _autoNotchLevel = Math.Clamp(level, 0.0, 100.0);
        }
    }

    public void SetSpectralNoiseReduction(bool enabled, SpectralNoiseReductionMode mode, double strength)
    {
        lock (_configLock)
        {
            _spectralNrEnabled = enabled;
            _spectralNrMode = SpectralNoiseReductionPolicy.NormalizeMode(mode);
            _spectralNrStrength = SpectralNoiseReductionPolicy.NormalizeStrength(strength);
        }
    }

    public void SetAdaptiveNoiseFilter(bool enabled, AdaptiveFilterMode mode, double strength)
    {
        lock (_configLock)
        {
            _adaptiveFilterEnabled = enabled;
            _adaptiveFilterMode = AdaptiveFilterPolicy.NormalizeMode(mode);
            _adaptiveFilterStrength = AdaptiveFilterPolicy.NormalizeStrength(strength);
        }
    }

    public void SetEqualizer(bool enabled, double[]? gains)
    {
        lock (_configLock)
        {
            _equalizerEnabled = enabled;
            _equalizerGains = AudioEqualizerPolicy.NormalizeGains(gains);
        }
    }

    public static bool IsBroadcastBand(double frequencyHz) =>
        frequencyHz >= 87_500_000.0 && frequencyHz <= 108_000_000.0;

    public bool TryAutoDetectMode(out DemodMode mode, out double bandwidthHz)
    {
        mode = DemodMode.WFM;
        bandwidthHz = ModeDetector.WfmBandwidthHz;

        uint rate;
        bool swapIq;
        DcOffsetCorrection dcOffset;
        bool iqImbalanceEnabled;
        double iqImbalanceAmplitudeDb, iqImbalancePhaseDeg;
        bool upconverterEnabled;
        UpconverterMode upconverterMode;
        lock (_configLock)
        {
            rate = _actualSampleRate;
            swapIq = _swapIq;
            dcOffset = new DcOffsetCorrection(_dcOffsetAppliedI, _dcOffsetAppliedQ);
            iqImbalanceEnabled = _iqImbalanceEnabled;
            iqImbalanceAmplitudeDb = _iqImbalanceAmplitudeDb;
            iqImbalancePhaseDeg = _iqImbalancePhaseDeg;
            upconverterEnabled = _upconverterEnabled;
            upconverterMode = _upconverterMode;
        }
        var iqImbalance = IqImbalancePolicy.Resolve(iqImbalanceEnabled, iqImbalanceAmplitudeDb, iqImbalancePhaseDeg);
        var invertSpectrum = upconverterEnabled && UpconverterPolicy.InvertsSpectrum(upconverterMode);

        if (!_running || rate == 0) return false;

        double vfoOffset;
        lock (_tuneLock)
        {
            vfoOffset = _vfoOffset;
        }

        byte[] snapshot;
        lock (_snapshotLock)
        {
            if (_iqSnapshotFilled < _iqSnapshot.Length) return false;
            snapshot = (byte[])_iqSnapshot.Clone();
        }

        lock (_autoTuneLock)
        {
            _autoTuneAnalyzer ??= new SpectrumAnalyzer(AutoTuneFftSize);
            _autoTuneSpectrum ??= new float[AutoTuneFftSize];
            _autoTuneAnalyzer.Compute(snapshot, _autoTuneSpectrum, swapIq, dcOffset, iqImbalance, invertSpectrum);
            return ModeDetector.TryDetect(_autoTuneSpectrum, rate, vfoOffset, out mode, out bandwidthHz);
        }
    }

    public bool TryAutoTuneSsbOffset(out double offsetHz)
    {
        if (!TryEstimateSsbCenter(out offsetHz)) return false;
        SetSsbOffset(offsetHz);
        return true;
    }

    public bool TryAutoTuneSsbPassband(out double lowCutHz, out double highCutHz)
    {
        lowCutHz = 0;
        highCutHz = 0;
        if (!TryEstimateSsbCenter(out var centerHz)) return false;

        double low, high;
        lock (_configLock)
        {
            low = _ssbLowCutHz;
            high = _ssbHighCutHz;
        }

        var width = Math.Max(SsbPassbandPolicy.MinWidthHz, high - low);
        var normalized = SsbPassbandPolicy.Normalize(centerHz - width * 0.5, centerHz + width * 0.5);
        SetSsbPassband(normalized.LowCutHz, normalized.HighCutHz);
        lowCutHz = normalized.LowCutHz;
        highCutHz = normalized.HighCutHz;
        return true;
    }

    public bool TryMeasurePpmCorrection(double knownCarrierHz, out PpmCalibrationMeasurement measurement)
    {
        measurement = null!;
        if (!double.IsFinite(knownCarrierHz) ||
            knownCarrierHz < PpmCalibrationPolicy.MinCarrierHz ||
            knownCarrierHz > PpmCalibrationPolicy.MaxCarrierHz)
        {
            return false;
        }

        uint rate;
        bool swapIq;
        DcOffsetCorrection dcOffset;
        bool iqImbalanceEnabled;
        double iqImbalanceAmplitudeDb, iqImbalancePhaseDeg;
        bool upconverterEnabled;
        UpconverterMode upconverterMode;
        lock (_configLock)
        {
            rate = _actualSampleRate;
            swapIq = _swapIq;
            dcOffset = new DcOffsetCorrection(_dcOffsetAppliedI, _dcOffsetAppliedQ);
            iqImbalanceEnabled = _iqImbalanceEnabled;
            iqImbalanceAmplitudeDb = _iqImbalanceAmplitudeDb;
            iqImbalancePhaseDeg = _iqImbalancePhaseDeg;
            upconverterEnabled = _upconverterEnabled;
            upconverterMode = _upconverterMode;
        }
        var iqImbalance = IqImbalancePolicy.Resolve(iqImbalanceEnabled, iqImbalanceAmplitudeDb, iqImbalancePhaseDeg);
        var invertSpectrum = upconverterEnabled && UpconverterPolicy.InvertsSpectrum(upconverterMode);

        int currentPpm;
        lock (_statusLock)
        {
            currentPpm = _ppm;
        }

        if (!_running || rate == 0) return false;

        double originalVfo;
        double originalCenter;
        double originalVfoOffset;
        lock (_tuneLock)
        {
            originalVfo = _vfoFrequency;
            originalCenter = _centerFrequency;
            originalVfoOffset = _vfoOffset;
        }

        ISdrReceiver? receiver;
        lock (_controlLock)
        {
            receiver = _receiver;
        }

        if (receiver == null) return false;

        var offset = Math.Min(PpmCalibrationPolicy.MeasurementOffsetHz, Math.Max(10_000.0, 0.35 * rate));
        double upconverterLoHz;
        lock (_configLock)
        {
            upconverterLoHz = _upconverterLoHz;
        }

        var maxTarget = upconverterEnabled ? UpconverterPolicy.MaxTargetFrequencyHzFor(upconverterLoHz, upconverterMode) : MaxFrequencyHz;
        var minTarget = upconverterEnabled ? UpconverterPolicy.MinTargetFrequencyHzFor(upconverterLoHz, upconverterMode) : 1.0;
        var measurementCenter = knownCarrierHz + offset;
        if (measurementCenter > maxTarget) measurementCenter = knownCarrierHz - offset;
        var requestedCenter = (uint)Math.Round(Math.Clamp(measurementCenter, minTarget, maxTarget));

        try
        {
            uint actualCenter;
            lock (_controlLock)
            {
                receiver.SetCenterFrequency(requestedCenter);
                var readBack = receiver.ActualCenterFrequency;
                actualCenter = readBack != 0 ? readBack : requestedCenter;
            }

            Thread.Sleep(150);
            lock (_snapshotLock)
            {
                _iqSnapshotFilled = 0;
            }

            var deadline = Environment.TickCount64 + 1000;
            byte[]? snapshot = null;
            while (Environment.TickCount64 < deadline)
            {
                lock (_snapshotLock)
                {
                    if (_iqSnapshotFilled >= _iqSnapshot.Length)
                    {
                        snapshot = (byte[])_iqSnapshot.Clone();
                        break;
                    }
                }

                Thread.Sleep(10);
            }

            if (snapshot == null) return false;

            lock (_autoTuneLock)
            {
                _autoTuneAnalyzer ??= new SpectrumAnalyzer(AutoTuneFftSize);
                _autoTuneSpectrum ??= new float[AutoTuneFftSize];
                _autoTuneAnalyzer.Compute(snapshot, _autoTuneSpectrum, swapIq, dcOffset, iqImbalance, invertSpectrum);
                return PpmCalibrationEstimator.TryEstimate(
                    _autoTuneSpectrum,
                    rate,
                    knownCarrierHz,
                    actualCenter,
                    currentPpm,
                    out measurement);
            }
        }
        finally
        {
            try
            {
                var restoreCenter = (uint)Math.Round(Math.Clamp(originalCenter, 1.0, MaxFrequencyHz));
                lock (_controlLock)
                {
                    receiver.SetCenterFrequency(restoreCenter);
                    var readBack = receiver.ActualCenterFrequency;
                    if (readBack != 0) restoreCenter = readBack;
                }

                lock (_tuneLock)
                {
                    _centerFrequency = restoreCenter;
                    _vfoFrequency = originalVfo;
                    _vfoOffset = originalVfoOffset;
                }
            }
            catch
            {
                // Best-effort restore of the original tuning.
            }
        }
    }

    private bool TryEstimateSsbCenter(out double centerHz)
    {
        centerHz = 0;

        DemodMode mode;
        double bandwidth;
        uint rate;
        bool swapIq;
        DcOffsetCorrection dcOffset;
        bool iqImbalanceEnabled;
        double iqImbalanceAmplitudeDb, iqImbalancePhaseDeg;
        bool upconverterEnabled;
        UpconverterMode upconverterMode;
        lock (_configLock)
        {
            mode = _mode;
            bandwidth = Math.Max(SsbPassbandPolicy.MinWidthHz, _ssbHighCutHz - _ssbLowCutHz);
            rate = _actualSampleRate;
            swapIq = _swapIq;
            dcOffset = new DcOffsetCorrection(_dcOffsetAppliedI, _dcOffsetAppliedQ);
            iqImbalanceEnabled = _iqImbalanceEnabled;
            iqImbalanceAmplitudeDb = _iqImbalanceAmplitudeDb;
            iqImbalancePhaseDeg = _iqImbalancePhaseDeg;
            upconverterEnabled = _upconverterEnabled;
            upconverterMode = _upconverterMode;
        }
        var iqImbalance = IqImbalancePolicy.Resolve(iqImbalanceEnabled, iqImbalanceAmplitudeDb, iqImbalancePhaseDeg);
        var invertSpectrum = upconverterEnabled && UpconverterPolicy.InvertsSpectrum(upconverterMode);

        if (!_running || rate == 0 || mode is not (DemodMode.USB or DemodMode.LSB)) return false;

        double vfoOffset;
        lock (_tuneLock)
        {
            vfoOffset = _vfoOffset;
        }

        byte[] snapshot;
        lock (_snapshotLock)
        {
            if (_iqSnapshotFilled < _iqSnapshot.Length) return false;
            snapshot = (byte[])_iqSnapshot.Clone();
        }

        lock (_autoTuneLock)
        {
            _autoTuneAnalyzer ??= new SpectrumAnalyzer(AutoTuneFftSize);
            _autoTuneSpectrum ??= new float[AutoTuneFftSize];
            _autoTuneAnalyzer.Compute(snapshot, _autoTuneSpectrum, swapIq, dcOffset, iqImbalance, invertSpectrum);
            return SsbOffsetEstimator.TryEstimate(_autoTuneSpectrum, rate, vfoOffset, mode, bandwidth, out centerHz);
        }
    }

    public void SetAudioOutputSettings(bool exclusive, int latencyMs, int jitterBufferMs, int outputSampleRate)
    {
        lock (_audioLock)
        {
            _audioExclusiveMode = exclusive;
            _audioLatencyMs = AudioOutputPolicy.NormalizeLatencyMs(latencyMs);
            _audioJitterBufferMs = AudioOutputPolicy.NormalizeJitterBufferMs(jitterBufferMs);
            _audioOutputSampleRate = AudioOutputPolicy.NormalizeSampleRate(outputSampleRate);
        }

        if (_running && (_receiver != null || _playbackActive))
        {
            StartAudioOutput(_audioDeviceId);
        }
    }

    public void SetAudioChannelRouting(AudioChannelMode mode, AudioChannelMapping mapping)
    {
        lock (_configLock)
        {
            _audioChannelMode = AudioChannelRoutingPolicy.NormalizeMode(mode);
            _audioChannelMapping = AudioChannelRoutingPolicy.NormalizeMapping(mapping);
        }
    }

    public void SetFftSettings(int fftSize, FftWindow window, int averaging, int overlapPercent)
    {
        fftSize = FftPolicy.NormalizeSize(fftSize);
        window = FftPolicy.NormalizeWindow(window);
        averaging = FftPolicy.NormalizeAveraging(averaging);
        overlapPercent = FftPolicy.NormalizeOverlapPercent(overlapPercent);
        lock (_spectrumLock)
        {
            if (fftSize == _fftSize && window == _fftWindow && averaging == _fftAveraging && overlapPercent == _fftOverlapPercent)
            {
                return;
            }

            _fftSize = fftSize;
            _fftWindow = window;
            _fftAveraging = averaging;
            _fftOverlapPercent = overlapPercent;
            _analyzer = new SpectrumAnalyzer(fftSize, window);
            Array.Fill(_latestSpectrum, -140f);
            _spectrumVersion++;
            _lastFftTicks = 0;
        }
    }

    public void SetAudioDevice(string? deviceId)
    {
        _audioDeviceId = deviceId;
        if (_running)
        {
            StartAudioOutput(deviceId);
        }
    }

    public void SetRecordingFormat(RecordingFormat format)
    {
        lock (_recordLock)
        {
            _recordFormat = RecordingFormatPolicy.Normalize(format);
        }
    }

    public void SetRecordingSplit(RecordingSplitMode mode, int durationSeconds, int sizeMb)
    {
        lock (_recordLock)
        {
            _recordSplitMode = RecordingSplitPolicy.NormalizeMode(mode);
            _recordSplitDurationSeconds = RecordingSplitPolicy.NormalizeDurationSeconds(durationSeconds);
            _recordSplitSizeMb = RecordingSplitPolicy.NormalizeSizeMb(sizeMb);
        }
    }

    public void StartRecording(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        lock (_recordLock)
        {
            try
            {
                _recorder?.Dispose();
            }
            catch
            {
                // Ignore close failures from a superseded recording.
            }

            _recorder = null;
            _recordBasePath = path;
            _recordSegmentIndex = 1;
            _recordBytesWritten = 0;
            _recordStopwatch.Restart();
            StartRecordingSegmentLocked(path, DateTimeOffset.Now);
        }
    }

    public string? StopRecording()
    {
        lock (_recordLock)
        {
            var path = _recordPath;
            if (_recorder != null)
            {
                try
                {
                    _recorder.Complete();
                }
                catch
                {
                    // Keep the metadata update best-effort if finalization fails.
                }
                finally
                {
                    try
                    {
                        _recorder.Dispose();
                    }
                    catch
                    {
                        // Ignore close failures after stopping a recording.
                    }

                    _recorder = null;
                }

                FinalizeRecordingSegmentLocked("Stopped");
            }

            _recordPath = null;
            _recordBasePath = null;
            _recordMetadata = null;
            _recordBytesWritten = 0;
            _recordSegmentIndex = 1;
            _recordStopwatch.Stop();
            return path;
        }
    }

    public string StartIqRecording(string path)
    {
        if (!_running || _receiver == null || _playbackActive)
        {
            throw new InvalidOperationException("Start the receiver before recording IQ.");
        }

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        double center, vfo, bandwidth;
        lock (_tuneLock)
        {
            center = _centerFrequency;
            vfo = _vfoFrequency;
        }

        DemodMode mode;
        uint rate;
        lock (_configLock)
        {
            mode = _mode;
            rate = _actualSampleRate;
            bandwidth = _bandwidthHz;
        }

        string deviceName, tunerName;
        lock (_statusLock)
        {
            deviceName = _deviceName;
            tunerName = _tunerName;
        }

        var sampleRate = (int)rate;
        if (sampleRate <= 0) sampleRate = IqRecordingPolicy.DefaultSampleRateHz;
        lock (_iqRecordLock)
        {
            try
            {
                _iqRecordStream?.Dispose();
            }
            catch
            {
                // Ignore close failures from a superseded IQ recording.
            }

            _iqRecordStream = null;
            try
            {
                _iqRecordStream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
                _iqRecordPath = path;
                _iqRecordSampleRate = sampleRate;
                _iqRecordBytes = 0;
                _iqRecordMetadata = new IqRecordingMetadata
                {
                    RecordingFile = Path.GetFileName(path),
                    Format = IqRecordingPolicy.FormatLabel,
                    SampleFormat = IqRecordingPolicy.SampleFormat,
                    SampleRateHz = sampleRate,
                    CenterFrequencyHz = center,
                    CenterFrequencyMHz = Math.Round(center / 1_000_000.0, 6),
                    VfoFrequencyHz = vfo,
                    VfoFrequencyMHz = Math.Round(vfo / 1_000_000.0, 6),
                    Mode = mode.ToString(),
                    BandwidthHz = bandwidth,
                    StartTime = DateTimeOffset.Now,
                    DeviceName = deviceName,
                    TunerName = tunerName,
                };
                IqRecordingMetadataStore.TryWrite(path, _iqRecordMetadata, out _);
                return path;
            }
            catch
            {
                try
                {
                    _iqRecordStream?.Dispose();
                }
                catch
                {
                    // Ignore cleanup failures while propagating the start error.
                }

                _iqRecordStream = null;
                _iqRecordPath = null;
                _iqRecordMetadata = null;
                _iqRecordBytes = 0;
                _iqRecordSampleRate = 0;
                throw;
            }
        }
    }

    public string? StopIqRecording()
    {
        lock (_iqRecordLock)
        {
            var path = _iqRecordPath;
            if (_iqRecordStream != null)
            {
                try
                {
                    _iqRecordStream.Flush();
                }
                catch
                {
                    // Keep metadata finalization best-effort.
                }

                try
                {
                    _iqRecordStream.Dispose();
                }
                catch
                {
                    // Ignore close failures after stopping IQ recording.
                }

                _iqRecordStream = null;
                if (_iqRecordMetadata != null && path != null)
                {
                    _iqRecordMetadata.EndTime = DateTimeOffset.Now;
                    _iqRecordMetadata.ByteCount = _iqRecordBytes;
                    _iqRecordMetadata.SampleCount = IqRecordingPolicy.SampleCount(_iqRecordBytes);
                    _iqRecordMetadata.DurationSeconds = IqRecordingPolicy.DurationSeconds(_iqRecordBytes, _iqRecordSampleRate);
                    _iqRecordMetadata.EndReason = "Stopped";
                    IqRecordingMetadataStore.TryWrite(path, _iqRecordMetadata, out _);
                }
            }

            _iqRecordPath = null;
            _iqRecordMetadata = null;
            _iqRecordBytes = 0;
            _iqRecordSampleRate = 0;
            return path;
        }
    }

    private void WriteIqRecordingChunk(ReadOnlySpan<byte> rawIq)
    {
        if (rawIq.Length == 0) return;
        lock (_iqRecordLock)
        {
            if (_iqRecordStream == null) return;
            try
            {
                _iqRecordStream.Write(rawIq);
                _iqRecordBytes += rawIq.Length;
            }
            catch
            {
                try
                {
                    _iqRecordStream.Dispose();
                }
                catch
                {
                    // Ignore close failures after an IQ recording write error.
                }

                _iqRecordStream = null;
                _iqRecordPath = null;
                _iqRecordMetadata = null;
                _iqRecordBytes = 0;
                _iqRecordSampleRate = 0;
            }
        }
    }

    public void StartIqPlayback(string path, int sampleRateHz, uint centerFrequencyHz, uint vfoFrequencyHz)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("IQ file path is required.", nameof(path));
        if (!File.Exists(path)) throw new FileNotFoundException("IQ file not found.", path);
        var fileLength = new FileInfo(path).Length;
        if (fileLength < 2) throw new InvalidOperationException("IQ file is empty or too short.");
        if (!IqRecordingPolicy.IsValidSampleRate(sampleRateHz))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRateHz),
                string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"IQ sample rate must be between {IqRecordingPolicy.MinSampleRateHz} and {IqRecordingPolicy.MaxSampleRateHz} Hz."));
        }

        Stop();

        var rate = IqRecordingPolicy.NormalizeSampleRate(sampleRateHz);
        var center = Math.Clamp((double)centerFrequencyHz, 0.0, MaxFrequencyHz);
        var requestedVfo = vfoFrequencyHz > 0 ? (double)vfoFrequencyHz : center;
        var vfo = IqRecordingPolicy.ClampVfoFrequency(center, rate, requestedVfo);
        var totalBytes = fileLength & ~1L;

        lock (_tuneLock)
        {
            _centerFrequency = center;
            _vfoFrequency = vfo;
            _vfoOffset = vfo - center;
        }

        lock (_configLock)
        {
            _sampleRate = (uint)rate;
            _actualSampleRate = (uint)rate;
            _configVersion++;
        }

        lock (_statusLock)
        {
            _deviceName = "IQ playback";
            _tunerName = Path.GetFileName(path);
            _hardwareCenterFrequency = center;
            _lastError = null;
            _sampleRateFallback = false;
            _signalDbfs = -120;
            _stereoLocked = false;
            _rdsState = RdsState.Empty;
            _cwState = CwDecoderState.Empty;
            _audioPeak = 0;
            _sensorsSupported = false;
            _gpioSupported = false;
            _streamArgs = Array.Empty<string>();
        }

        _ring.Clear();
        lock (_snapshotLock)
        {
            _iqSnapshotFilled = 0;
        }

        _demodulator = null;
        _demodulatorConfigVersion = -1;
        _demodulatorRate = 0;
        _squelchGain = 1.0;
        _lastFftTicks = 0;
        _lastAutoModeTicks = 0;
        _agc.Reset();
        _equalizer.Reset();
        _compressor.Reset();
        _noiseReduction.Reset();
        _fmNoiseReduction.Reset();
        _cwDecoder.Clear();
        _cwDecoderActive = false;

        lock (_playbackLock)
        {
            _playbackActive = true;
            _playbackFinished = false;
            _playbackPath = path;
            _playbackSampleRate = rate;
            _playbackTotalBytes = totalBytes;
            _playbackBytesRead = 0;
            _playbackStopwatch.Restart();
        }

        try
        {
            StartAudioOutput(_audioDeviceId);
            _running = true;
            _playbackThread = new Thread(IqPlaybackLoop) { IsBackground = true, Name = "AetherSDR IQ Playback" };
            _playbackThread.Start();
        }
        catch
        {
            _running = false;
            lock (_playbackLock)
            {
                _playbackActive = false;
                _playbackFinished = false;
                _playbackPath = null;
            }

            StopAudioOutput();
            throw;
        }
    }

    public void StopIqPlayback() => Stop();

    private void SetPlaybackVfo(double frequencyHz)
    {
        double center;
        lock (_tuneLock)
        {
            center = _centerFrequency;
        }

        int rate;
        lock (_playbackLock)
        {
            rate = _playbackSampleRate;
        }

        var clamped = IqRecordingPolicy.ClampVfoFrequency(center, rate, frequencyHz);
        lock (_tuneLock)
        {
            _vfoFrequency = clamped;
            _vfoOffset = clamped - center;
        }
    }

    private void IqPlaybackLoop()
    {
        string path;
        int rate;
        long totalBytes;
        lock (_playbackLock)
        {
            path = _playbackPath ?? string.Empty;
            rate = _playbackSampleRate;
            totalBytes = _playbackTotalBytes;
        }

        var bytesPerSecond = (double)IqRecordingPolicy.BytesPerSecond(rate);
        var blockSamples = Math.Clamp(rate / 100, 1024, MaxBlockSamples);
        var blockBytes = blockSamples * 2;
        var buffer = new byte[blockBytes];
        long bytesRead = 0;
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 64 * 1024, FileOptions.SequentialScan);
            while (_running && _playbackActive)
            {
                var count = stream.Read(buffer, 0, blockBytes);
                if (count < 2) break;
                if ((count & 1) != 0) count--;
                var samples = count / 2;
                ProcessBlock(buffer.AsSpan(0, count), samples);
                bytesRead += count;
                lock (_playbackLock)
                {
                    _playbackBytesRead = bytesRead;
                }

                var targetMs = bytesRead * 1000.0 / bytesPerSecond;
                var delay = targetMs - stopwatch.Elapsed.TotalMilliseconds;
                if (delay > 1.5)
                {
                    if (delay > 250) delay = 250;
                    Thread.Sleep((int)Math.Round(delay));
                }
            }

            if (_running && _playbackActive)
            {
                lock (_playbackLock)
                {
                    _playbackActive = false;
                    _playbackFinished = true;
                    _playbackBytesRead = Math.Min(bytesRead, totalBytes);
                }

                _running = false;
            }
        }
        catch (Exception ex)
        {
            lock (_playbackLock)
            {
                _playbackActive = false;
                _playbackFinished = false;
            }

            SetError($"IQ playback failed: {ex.Message}");
            _running = false;
        }
    }

    private void StartRecordingSegmentLocked(string path, DateTimeOffset startTime)
    {
        _recorder = RecordingEncoderFactory.Create(_recordFormat, path, AudioSampleRate);
        _recordPath = path;
        _recordBytesWritten = 0;
        _recordMetadata = new RecordingMetadata
        {
            RecordingFile = Path.GetFileName(path),
            SegmentIndex = _recordSegmentIndex,
            FrequencyHz = _vfoFrequency,
            FrequencyMHz = Math.Round(_vfoFrequency / 1_000_000.0, 6),
            Mode = _mode.ToString(),
            Format = RecordingFormatPolicy.Label(_recordFormat),
            BandwidthHz = _bandwidthHz,
            StartTime = startTime,
            SampleRateHz = AudioSampleRate,
            BitsPerSample = 16,
            Channels = 2,
            DeviceName = _deviceName,
            TunerName = _tunerName,
        };
        RecordingMetadataStore.TryWrite(path, _recordMetadata, out _);
    }

    private void FinalizeRecordingSegmentLocked(string endReason)
    {
        if (_recordMetadata == null || _recordPath == null) return;
        _recordMetadata.EndTime = DateTimeOffset.Now;
        _recordMetadata.DurationSeconds = _recordBytesWritten / (double)RecordingSplitPolicy.BytesPerSecond(AudioSampleRate);
        _recordMetadata.EndReason = endReason;
        RecordingMetadataStore.TryWrite(_recordPath, _recordMetadata, out _);
    }

    private void WriteRecordingChunkLocked(int frames)
    {
        if (_recorder == null) return;
        try
        {
            var sampleCount = frames * 2;
            _recorder.Write(_pcm, sampleCount);
            _recordBytesWritten += (long)sampleCount * sizeof(short);
            if (_recordMetadata != null)
            {
                _recordMetadata.DurationSeconds = _recordBytesWritten / (double)RecordingSplitPolicy.BytesPerSecond(AudioSampleRate);
            }

            if (RecordingSplitPolicy.ShouldSplit(
                _recordSplitMode,
                _recordSplitDurationSeconds,
                _recordSplitSizeMb,
                _recordBytesWritten,
                _recorder.EncodedBytes,
                AudioSampleRate))
            {
                RotateRecordingSegmentLocked(_recordSplitMode == RecordingSplitMode.Duration ? "DurationLimit" : "SizeLimit");
            }
        }
        catch
        {
            try
            {
                _recorder?.Dispose();
            }
            catch
            {
                // Ignore close failures after a recording write error.
            }

            _recorder = null;
            _recordPath = null;
            _recordBasePath = null;
            _recordMetadata = null;
        }
    }

    private void RotateRecordingSegmentLocked(string endReason)
    {
        if (_recordBasePath == null) return;
        try
        {
            if (_recorder != null)
            {
                _recorder.Complete();
                _recorder.Dispose();
                _recorder = null;
            }

            FinalizeRecordingSegmentLocked(endReason);
            _recordSegmentIndex++;
            var nextPath = RecordingSplitPolicy.SegmentPath(_recordBasePath, _recordSegmentIndex);
            StartRecordingSegmentLocked(nextPath, DateTimeOffset.Now);
        }
        catch
        {
            try
            {
                _recorder?.Dispose();
            }
            catch
            {
                // Ignore close failures after a split error.
            }

            _recorder = null;
            _recordPath = null;
            _recordBasePath = null;
            _recordMetadata = null;
        }
    }

    public bool TryGetSpectrum(float[] destination, out long version) =>
        TryGetSpectrum(destination, out version, out _);

    public bool TryGetSpectrum(float[] destination, out long version, out int fftSize)
    {
        lock (_spectrumLock)
        {
            version = _spectrumVersion;
            fftSize = _fftSize;
            if (destination.Length < fftSize) return false;
            Array.Copy(_latestSpectrum, destination, fftSize);
            return true;
        }
    }

    public void ClearError()
    {
        lock (_statusLock)
        {
            _lastError = null;
        }
    }

    public EngineStatus GetStatus()
    {
        double center, vfo;
        lock (_tuneLock)
        {
            center = _centerFrequency;
            vfo = _vfoFrequency;
        }

        DemodMode mode;
        double bandwidth, squelch, volume, ssbOffsetHz;
        SquelchMode squelchMode;
        double ctcssToneHz;
        string dcsCode;
        DcsPolarity dcsPolarity;
        bool muted, swapIq, fmStereoEnabled, autoModeEnabled;
        uint sampleRate, actualRate;
        DcOffsetMode dcOffsetMode;
        double dcOffsetI, dcOffsetQ;
        bool iqImbalanceEnabled;
        double iqImbalanceAmplitudeDb, iqImbalancePhaseDeg;
        double agcTargetLevelPercent, agcAttackMs, agcReleaseMs, agcDecayMs;
        double fmPilotLockThresholdPercent, fmStereoBlendPercent;
        double cwPitchHz, cwDecoderWpm, cwDecoderThresholdPercent;
        double ssbLowCutHz, ssbHighCutHz, fmNoiseReductionPercent;
        bool cwDecoderEnabled;
        bool spectralNrEnabled;
        SpectralNoiseReductionMode spectralNrMode;
        double spectralNrStrength;
        bool adaptiveFilterEnabled;
        AdaptiveFilterMode adaptiveFilterMode;
        double adaptiveFilterStrength;
        bool equalizerEnabled;
        double[] equalizerGains;
        AudioChannelMode audioChannelMode;
        AudioChannelMapping audioChannelMapping;
        lock (_configLock)
        {
            mode = _mode;
            bandwidth = _bandwidthHz;
            squelch = _squelchDb;
            squelchMode = _squelchMode;
            ctcssToneHz = _ctcssToneHz;
            dcsCode = _dcsCode;
            dcsPolarity = _dcsPolarity;
            volume = _volume;
            muted = _muted;
            swapIq = _swapIq;
            fmStereoEnabled = _fmStereoEnabled;
            fmPilotLockThresholdPercent = _fmPilotLockThresholdPercent;
            fmStereoBlendPercent = _fmStereoBlendPercent;
            fmNoiseReductionPercent = _fmNoiseReductionPercent;
            ssbOffsetHz = _ssbOffsetHz;
            ssbLowCutHz = _ssbLowCutHz;
            ssbHighCutHz = _ssbHighCutHz;
            cwPitchHz = _cwPitchHz;
            cwDecoderEnabled = _cwDecoderEnabled;
            cwDecoderWpm = _cwDecoderWpm;
            cwDecoderThresholdPercent = _cwDecoderThresholdPercent;
            autoModeEnabled = _autoModeEnabled;
            agcTargetLevelPercent = _agcTargetLevelPercent;
            agcAttackMs = _agcAttackMs;
            agcReleaseMs = _agcReleaseMs;
            agcDecayMs = _agcDecayMs;
            sampleRate = _sampleRate;
            actualRate = _actualSampleRate;
            dcOffsetMode = _dcOffsetMode;
            dcOffsetI = _dcOffsetAppliedI;
            dcOffsetQ = _dcOffsetAppliedQ;
            iqImbalanceEnabled = _iqImbalanceEnabled;
            iqImbalanceAmplitudeDb = _iqImbalanceAmplitudeDb;
            iqImbalancePhaseDeg = _iqImbalancePhaseDeg;
            audioChannelMode = _audioChannelMode;
            audioChannelMapping = _audioChannelMapping;
            spectralNrEnabled = _spectralNrEnabled;
            spectralNrMode = _spectralNrMode;
            spectralNrStrength = _spectralNrStrength;
            adaptiveFilterEnabled = _adaptiveFilterEnabled;
            adaptiveFilterMode = _adaptiveFilterMode;
            adaptiveFilterStrength = _adaptiveFilterStrength;
            equalizerEnabled = _equalizerEnabled;
            equalizerGains = _equalizerGains;
        }

        bool audioAvailable, audioExclusiveMode, audioExclusiveActive, audioExclusiveFallback;
        string? audioError, audioFallbackReason;
        int audioLatencyMs, audioJitterBufferMs, audioOutputSampleRate;
        lock (_audioLock)
        {
            audioAvailable = _audioAvailable;
            audioError = _audioError;
            audioExclusiveMode = _audioExclusiveMode;
            audioExclusiveActive = _audioExclusiveActive;
            audioExclusiveFallback = _audioExclusiveFallback;
            audioFallbackReason = _audioFallbackReason;
            audioLatencyMs = _audioLatencyMs;
            audioJitterBufferMs = _audioJitterBufferMs;
            audioOutputSampleRate = _audioOutputSampleRate;
        }

        int fftSize, fftAveraging, fftOverlapPercent;
        FftWindow fftWindow;
        lock (_spectrumLock)
        {
            fftSize = _fftSize;
            fftWindow = _fftWindow;
            fftAveraging = _fftAveraging;
            fftOverlapPercent = _fftOverlapPercent;
        }

        bool recording;
        string? recordPath;
        double recordSeconds;
        int recordSegmentIndex;
        lock (_recordLock)
        {
            recording = _recorder != null;
            recordPath = _recordPath;
            recordSeconds = recording ? _recordStopwatch.Elapsed.TotalSeconds : 0;
            recordSegmentIndex = recording ? _recordSegmentIndex : 0;
        }

        bool iqRecording;
        string? iqRecordPath;
        double iqRecordSeconds;
        long iqRecordBytes;
        lock (_iqRecordLock)
        {
            iqRecording = _iqRecordStream != null;
            iqRecordPath = _iqRecordPath;
            iqRecordSeconds = iqRecording ? IqRecordingPolicy.DurationSeconds(_iqRecordBytes, _iqRecordSampleRate) : 0;
            iqRecordBytes = iqRecording ? _iqRecordBytes : 0;
        }

        bool iqPlaybackActive, iqPlaybackFinished;
        string? iqPlaybackPath;
        double iqPlaybackSeconds, iqPlaybackTotalSeconds;
        lock (_playbackLock)
        {
            iqPlaybackActive = _playbackActive;
            iqPlaybackFinished = _playbackFinished;
            iqPlaybackPath = _playbackPath;
            iqPlaybackSeconds = IqRecordingPolicy.DurationSeconds(_playbackBytesRead, _playbackSampleRate);
            iqPlaybackTotalSeconds = IqRecordingPolicy.DurationSeconds(_playbackTotalBytes, _playbackSampleRate);
        }

        SdrSensor[] sensors;
        SdrGpioBank[] gpioBanks;
        lock (_controlLock)
        {
            if (_running && _receiver != null)
            {
                sensors = _receiver.ReadSensors().ToArray();
                gpioBanks = _receiver.ReadGpioBanks().ToArray();
            }
            else
            {
                sensors = Array.Empty<SdrSensor>();
                gpioBanks = Array.Empty<SdrGpioBank>();
            }
        }

        GetStreamHealth(out var dataAgeSeconds, out var dspAgeSeconds);
        lock (_statusLock)
        {
            return new EngineStatus(
                _running && (_receiver != null || iqPlaybackActive),
                _deviceName,
                _tunerName,
                sampleRate,
                actualRate,
                center,
                vfo,
                _signalDbfs,
                _stereoLocked,
                _audioPeak,
                _ring.DroppedBytes,
                _lastError,
                _biasTeeSupported,
                _biasTeeOn,
                _gainAuto,
                _gainTenthDb,
                _ppm,
                _rtlAgc,
                _rtlAgcTuningSupported,
                _rtlAgcThreshold,
                _rtlAgcAttack,
                _rtlAgcDecay,
                swapIq,
                fmStereoEnabled,
                ssbOffsetHz,
                autoModeEnabled,
                _receiverModelId,
                _rtlAgcSupported,
                _directSamplingSupported,
                _directSamplingMode,
                _offsetTuningEnabled,
                _offsetTuningHz,
                mode,
                bandwidth,
                squelch,
                volume,
                muted,
                recording,
                recordPath,
                recordSeconds,
                _audioDeviceId,
                audioAvailable,
                audioError,
                fftSize,
                actualRate,
                (int[])_tunerGainsTenthDb.Clone(),
                sampleRate,
                _sampleRateFallback,
                _clockSourceSupported,
                (string[])_clockSources.Clone(),
                _clockSource,
                _timeSourceSupported,
                (string[])_timeSources.Clone(),
                _timeSource,
                _antennaSupported,
                (string[])_antennas.Clone(),
                _antenna,
                _agcMode,
                _compressorEnabled,
                _compressorThresholdDb,
                _compressorRatio,
                _compressorAttackMs,
                _compressorReleaseMs,
                _fmDeEmphasis,
                dcOffsetMode,
                dcOffsetI,
                dcOffsetQ,
                agcTargetLevelPercent,
                agcAttackMs,
                agcReleaseMs,
                agcDecayMs,
                fmPilotLockThresholdPercent,
                fmStereoBlendPercent,
                _rdsState,
                cwPitchHz,
                cwDecoderEnabled,
                cwDecoderWpm,
                cwDecoderThresholdPercent,
                _cwState,
                ssbLowCutHz,
                ssbHighCutHz,
                fmNoiseReductionPercent,
                _gainStagesSupported,
                (GainStage[])_gainStages.Clone(),
                _usbTransferSupported,
                _usbBufferCount,
                _usbBufferSizeKb,
                _tunerFilterBandwidthSupported,
                _tunerFilterBandwidth,
                _upconverterSupported,
                _upconverterEnabled,
                _upconverterLoHz,
                _hardwareCenterFrequency,
                iqImbalanceEnabled,
                iqImbalanceAmplitudeDb,
                iqImbalancePhaseDeg,
                _upconverterMode,
                _sensorsSupported,
                sensors,
                _gpioSupported,
                gpioBanks,
                (string[])_streamArgs.Clone(),
                (int[])_builtInTunerGainsTenthDb.Clone(),
                _r82xxGainStagesSupported,
                _r82xxLnaIndex,
                _r82xxMixerIndex,
                _r82xxVgaIndex,
                recordSegmentIndex,
                iqRecording,
                iqRecordPath,
                iqRecordSeconds,
                iqRecordBytes,
                iqPlaybackActive,
                iqPlaybackPath,
                iqPlaybackSeconds,
                iqPlaybackTotalSeconds,
                iqPlaybackFinished,
                audioExclusiveMode,
                audioExclusiveActive,
                audioExclusiveFallback,
                audioFallbackReason,
                audioLatencyMs,
                audioJitterBufferMs,
                audioOutputSampleRate,
                audioChannelMode,
                audioChannelMapping,
                fftWindow,
                fftAveraging,
                fftOverlapPercent,
                spectralNrEnabled,
                spectralNrMode,
                spectralNrStrength,
                adaptiveFilterEnabled,
                adaptiveFilterMode,
                adaptiveFilterStrength,
                equalizerEnabled,
                (double[])equalizerGains.Clone(),
                _dspThreadPriority,
                _dspThreadAffinityCore,
                _activeDspThreadPriority,
                _activeDspThreadAffinityCore,
                dataAgeSeconds,
                dspAgeSeconds,
                _amDetector,
                _dtmfDigits,
                squelchMode,
                ctcssToneHz,
                dcsCode,
                _detectedCtcssHz,
                _detectedDcsCode,
                _detectedDcsInverted,
                _dcsPolarity);
        }
    }

    public void Dispose()
    {
        Stop();
        _dataEvent.Dispose();
    }

    private void OnReceiverError(string message)
    {
        if (!_running) return;
        SetError(message);
        _running = false;
        _dataEvent.Set();
    }

    private unsafe void OnReceiverData(IntPtr buffer, int length)
    {
        if (!_running || length <= 0) return;
        Volatile.Write(ref _lastDataTickMs, Environment.TickCount64);
        var span = new ReadOnlySpan<byte>((void*)buffer, length);
        if (_ring.Write(span) > 0)
        {
            _dataEvent.Set();
        }
    }

    private void DspLoop()
    {
        var tuning = DspThreadTuner.ApplyToCurrentThread(_dspThreadPriority, _dspThreadAffinityCore);
        lock (_statusLock)
        {
            _activeDspThreadPriority = tuning.AppliedPriority;
            _activeDspThreadAffinityCore = tuning.AppliedAffinityCore;
        }

        while (_running)
        {
            _dataEvent.WaitOne(20);
            if (!_running) break;

            while (_running)
            {
                var bytesRead = _ring.Read(_rawBlock);
                if (bytesRead < 2) break;

                var samples = bytesRead / 2;
                var validBytes = samples * 2;
                ProcessBlock(_rawBlock.AsSpan(0, validBytes), samples);
                Volatile.Write(ref _lastDspTickMs, Environment.TickCount64);
                WriteIqRecordingChunk(_rawBlock.AsSpan(0, validBytes));
                if (bytesRead < _rawBlock.Length) break;
            }
        }
    }

    public void GetStreamHealth(out double dataAgeSeconds, out double dspAgeSeconds)
    {
        var now = Environment.TickCount64;
        dataAgeSeconds = StreamWatchdogPolicy.GetAgeSeconds(Volatile.Read(ref _lastDataTickMs), now);
        dspAgeSeconds = StreamWatchdogPolicy.GetAgeSeconds(Volatile.Read(ref _lastDspTickMs), now);
    }

    public bool IsStreamStalled(double thresholdSeconds)
    {
        if (!_running || thresholdSeconds <= 0) return false;
        lock (_playbackLock)
        {
            if (_playbackActive) return false;
        }

        lock (_controlLock)
        {
            if (_receiver == null) return false;
        }

        var now = Environment.TickCount64;
        return StreamWatchdogPolicy.IsStalled(
            Volatile.Read(ref _lastDataTickMs),
            Volatile.Read(ref _lastDspTickMs),
            now,
            thresholdSeconds);
    }

    private void ProcessBlock(ReadOnlySpan<byte> rawIq, int samples)
    {
        UpdateIqSnapshot(rawIq);
        if (_autoModeEnabled)
        {
            MaybeAutoDetectMode();
        }

        DemodMode mode;
        AmDetectorMode amDetector;
        SquelchMode squelchMode;
        double ctcssToneHz;
        string dcsCode;
        DcsPolarity dcsPolarity;
        double bandwidth, squelch, volume, ssbOffsetHz;
        bool muted, swapIq, fmStereoEnabled;
        FmDeEmphasisMode fmDeEmphasis;
        double fmPilotLockThresholdPercent, fmStereoBlendPercent;
        bool nbEnabled, anlEnabled, notchEnabled, autoNotchEnabled;
        bool spectralNrEnabled;
        SpectralNoiseReductionMode spectralNrMode;
        double spectralNrStrength;
        bool adaptiveFilterEnabled;
        AdaptiveFilterMode adaptiveFilterMode;
        double adaptiveFilterStrength;
        bool equalizerEnabled;
        double[] equalizerGains;
        double nbLevel, anlLevel, notchFrequencyHz, autoNotchLevel;
        AgcMode agcMode;
        double agcTargetLevelPercent, agcAttackMs, agcReleaseMs, agcDecayMs;
        double cwPitchHz, cwDecoderWpm, cwDecoderThresholdPercent;
        double ssbLowCutHz, ssbHighCutHz, fmNoiseReductionPercent;
        bool cwDecoderEnabled, cwClearRequested, dtmfClearRequested;
        bool compressorEnabled;
        double compressorThresholdDb, compressorRatio, compressorAttackMs, compressorReleaseMs;
        int configVersion;
        DcOffsetCorrection dcOffset;
        bool iqImbalanceEnabled;
        double iqImbalanceAmplitudeDb, iqImbalancePhaseDeg;
        bool upconverterEnabled;
        UpconverterMode upconverterMode;
        AudioChannelMode audioChannelMode;
        AudioChannelMapping audioChannelMapping;
        lock (_configLock)
        {
            mode = _mode;
            amDetector = _amDetector;
            bandwidth = _bandwidthHz;
            squelch = _squelchDb;
            squelchMode = _squelchMode;
            ctcssToneHz = _ctcssToneHz;
            dcsCode = _dcsCode;
            dcsPolarity = _dcsPolarity;
            volume = _volume;
            muted = _muted;
            swapIq = _swapIq;
            fmStereoEnabled = _fmStereoEnabled;
            fmDeEmphasis = _fmDeEmphasis;
            fmPilotLockThresholdPercent = _fmPilotLockThresholdPercent;
            fmStereoBlendPercent = _fmStereoBlendPercent;
            ssbOffsetHz = _ssbOffsetHz;
            cwPitchHz = _cwPitchHz;
            cwDecoderEnabled = _cwDecoderEnabled;
            cwDecoderWpm = _cwDecoderWpm;
            cwDecoderThresholdPercent = _cwDecoderThresholdPercent;
            ssbLowCutHz = _ssbLowCutHz;
            ssbHighCutHz = _ssbHighCutHz;
            fmNoiseReductionPercent = _fmNoiseReductionPercent;
            cwClearRequested = _cwClearRequested;
            _cwClearRequested = false;
            dtmfClearRequested = _dtmfClearRequested;
            _dtmfClearRequested = false;
            agcMode = _agcMode;
            agcTargetLevelPercent = _agcTargetLevelPercent;
            agcAttackMs = _agcAttackMs;
            agcReleaseMs = _agcReleaseMs;
            agcDecayMs = _agcDecayMs;
            compressorEnabled = _compressorEnabled;
            compressorThresholdDb = _compressorThresholdDb;
            compressorRatio = _compressorRatio;
            compressorAttackMs = _compressorAttackMs;
            compressorReleaseMs = _compressorReleaseMs;
            nbEnabled = _nbEnabled;
            nbLevel = _nbLevel;
            anlEnabled = _anlEnabled;
            anlLevel = _anlLevel;
            notchEnabled = _notchEnabled;
            notchFrequencyHz = _notchFrequencyHz;
            autoNotchEnabled = _autoNotchEnabled;
            autoNotchLevel = _autoNotchLevel;
            spectralNrEnabled = _spectralNrEnabled;
            spectralNrMode = _spectralNrMode;
            spectralNrStrength = _spectralNrStrength;
            adaptiveFilterEnabled = _adaptiveFilterEnabled;
            adaptiveFilterMode = _adaptiveFilterMode;
            adaptiveFilterStrength = _adaptiveFilterStrength;
            equalizerEnabled = _equalizerEnabled;
            equalizerGains = _equalizerGains;
            configVersion = _configVersion;
            dcOffset = _dcOffsetCorrector.Update(rawIq, _dcOffsetMode, _dcOffsetManualI, _dcOffsetManualQ);
            _dcOffsetAppliedI = dcOffset.IOffset;
            _dcOffsetAppliedQ = dcOffset.QOffset;
            iqImbalanceEnabled = _iqImbalanceEnabled;
            iqImbalanceAmplitudeDb = _iqImbalanceAmplitudeDb;
            iqImbalancePhaseDeg = _iqImbalancePhaseDeg;
            upconverterEnabled = _upconverterEnabled;
            upconverterMode = _upconverterMode;
            audioChannelMode = _audioChannelMode;
            audioChannelMapping = _audioChannelMapping;
        }
        var iqImbalance = IqImbalancePolicy.Resolve(iqImbalanceEnabled, iqImbalanceAmplitudeDb, iqImbalancePhaseDeg);
        var invertSpectrum = upconverterEnabled && UpconverterPolicy.InvertsSpectrum(upconverterMode);

        double vfoOffset, vfoFrequency;
        lock (_tuneLock)
        {
            vfoOffset = _vfoOffset;
            vfoFrequency = _vfoFrequency;
        }

        var rate = _actualSampleRate;
        if (_demodulator == null || _demodulatorConfigVersion != configVersion || _demodulatorRate != rate)
        {
            _demodulator = new Demodulator(rate, mode, bandwidth, MaxBlockSamples, ssbOffsetHz, fmDeEmphasis, cwPitchHz, ssbLowCutHz, ssbHighCutHz, amDetector);
            _demodulatorConfigVersion = configVersion;
            _demodulatorRate = rate;
        }

        _demodulator.ConfigureFmStereo(
            FmStereoPolicy.ToPilotLockThreshold(fmPilotLockThresholdPercent),
            FmStereoPolicy.ToMaxStereoBlend(fmStereoBlendPercent));
        var effectiveFmStereo = fmStereoEnabled || !IsBroadcastBand(vfoFrequency);
        var frames = _demodulator.Process(rawIq, vfoOffset, _audioL, _audioR, out var rawSignalDbfs, out var stereoLocked, swapIq, effectiveFmStereo, dcOffset, iqImbalance, invertSpectrum);
        var rdsState = _demodulator.RdsState;
        if (mode == DemodMode.NFM && _demodulator.SubAudioCount > 0)
        {
            _toneDecoder.Process(_demodulator.SubAudio, _demodulator.SubAudioSampleRate);
            _toneDecoderWasActive = true;
        }
        else if (_toneDecoderWasActive)
        {
            _toneDecoder.Reset();
            _toneDecoderWasActive = false;
        }

        if (frames <= 0) return;

        _noiseReduction.Configure(
            nbEnabled,
            nbLevel,
            anlEnabled,
            anlLevel,
            notchEnabled,
            notchFrequencyHz,
            autoNotchEnabled,
            autoNotchLevel,
            spectralNrEnabled,
            spectralNrMode,
            spectralNrStrength,
            adaptiveFilterEnabled,
            adaptiveFilterMode,
            adaptiveFilterStrength);
        _noiseReduction.Process(_audioL.AsSpan(0, frames), _audioR.AsSpan(0, frames), frames);

        if (mode is DemodMode.WFM or DemodMode.NFM)
        {
            _fmNoiseReduction.Configure(FmNoiseReductionPolicy.ToStrength(fmNoiseReductionPercent));
            _fmNoiseReduction.Process(_audioL.AsSpan(0, frames), _audioR.AsSpan(0, frames), frames);
        }
        else
        {
            _fmNoiseReduction.Reset();
        }

        double signalDbfs;
        double detectedCtcss;
        string detectedDcs;
        bool detectedDcsInverted;
        lock (_statusLock)
        {
            _signalDbfs = rawSignalDbfs > _signalDbfs
                ? _signalDbfs + (rawSignalDbfs - _signalDbfs) * 0.6
                : _signalDbfs + (rawSignalDbfs - _signalDbfs) * 0.12;
            _stereoLocked = stereoLocked;
            _rdsState = rdsState;
            _detectedCtcssHz = _toneDecoder.DetectedCtcssHz;
            _detectedDcsCode = _toneDecoder.DetectedDcsCode;
            _detectedDcsInverted = _toneDecoder.DetectedDcsInverted;
            detectedCtcss = _detectedCtcssHz;
            detectedDcs = _detectedDcsCode;
            detectedDcsInverted = _detectedDcsInverted;
            signalDbfs = _signalDbfs;
        }

        var squelchOpen = SquelchPolicy.IsOpen(
            squelchMode,
            squelch,
            signalDbfs,
            detectedCtcss,
            detectedDcs,
            ctcssToneHz,
            dcsCode,
            detectedDcsInverted,
            dcsPolarity);
        var targetSquelchGain = squelchOpen ? 1.0 : 0.0;
        _squelchGain += (targetSquelchGain - _squelchGain) * 0.25;
        if (_squelchGain < 0.0005) _squelchGain = 0.0;
        var squelchGain = (float)_squelchGain;
        if (squelchGain < 1f)
        {
            for (var i = 0; i < frames; i++)
            {
                _audioL[i] *= squelchGain;
                _audioR[i] *= squelchGain;
            }
        }

        if (dtmfClearRequested)
        {
            _dtmfDecoder.Clear();
            lock (_statusLock)
            {
                _dtmfDigits = string.Empty;
            }
        }
        var dtmfDetected = _dtmfDecoder.Process(_audioL.AsSpan(0, frames));
        if (dtmfDetected.Count > 0)
        {
            lock (_statusLock)
            {
                _dtmfDigits = _dtmfDecoder.Digits;
            }
        }

        _agc.TargetRms = AgcPolicy.NormalizeTargetPercent(agcTargetLevelPercent) / 100.0;
        _agc.AttackMs = AgcPolicy.NormalizeAttackMs(agcAttackMs);
        _agc.ReleaseMs = AgcPolicy.NormalizeReleaseMs(agcReleaseMs);
        _agc.DecayMs = AgcPolicy.NormalizeDecayMs(agcDecayMs);
        _agc.Process(_audioL.AsSpan(0, frames), _audioR.AsSpan(0, frames), frames, squelchOpen && _squelchGain > 0.5, agcMode);
        _equalizer.Configure(equalizerEnabled, equalizerGains);
        _equalizer.Process(_audioL.AsSpan(0, frames), _audioR.AsSpan(0, frames), frames);
        _compressor.Configure(compressorEnabled, compressorThresholdDb, compressorRatio, compressorAttackMs, compressorReleaseMs);
        _compressor.Process(_audioL.AsSpan(0, frames), _audioR.AsSpan(0, frames), frames);

        if (cwClearRequested)
        {
            _cwDecoder.Clear();
        }

        CwDecoderState cwState;
        var cwDecoderApplicable = cwDecoderEnabled && mode is DemodMode.CW or DemodMode.NFM;
        if (cwDecoderApplicable)
        {
            if (!_cwDecoderActive)
            {
                _cwDecoder.ResetSignal();
                _cwDecoderActive = true;
            }

            _cwDecoder.Configure(cwPitchHz, cwDecoderWpm, cwDecoderThresholdPercent);
            _cwDecoder.Process(_audioL.AsSpan(0, frames), frames);
            cwState = _cwDecoder.Snapshot();
        }
        else
        {
            if (_cwDecoderActive)
            {
                _cwDecoder.ResetSignal();
                _cwDecoderActive = false;
            }

            var snapshot = _cwDecoder.Snapshot();
            cwState = snapshot with { Keyed = false, SignalPresent = false };
        }

        lock (_statusLock)
        {
            _cwState = cwState;
        }

        for (var i = 0; i < frames; i++)
        {
            _pcm[i * 2] = (short)Math.Clamp(_audioL[i] * 32767f, -32768f, 32767f);
            _pcm[i * 2 + 1] = (short)Math.Clamp(_audioR[i] * 32767f, -32768f, 32767f);
        }

        AudioChannelRoutingPolicy.Apply(_pcm, frames, audioChannelMode, audioChannelMapping);

        lock (_recordLock)
        {
            WriteRecordingChunkLocked(frames);
        }

        var outputVolume = muted ? 0f : (float)volume;
        var peak = 0f;
        for (var i = 0; i < frames * 2; i++)
        {
            var value = _pcm[i] * outputVolume;
            var abs = MathF.Abs(value);
            if (abs > peak) peak = abs;
            _pcm[i] = (short)Math.Clamp(value, -32768f, 32767f);
        }

        lock (_statusLock)
        {
            _audioPeak = Math.Max(peak / 32768f, _audioPeak * 0.85f);
        }

        lock (_audioLock)
        {
            if (_audioProvider != null)
            {
                if (_audioResampler == null)
                {
                    Buffer.BlockCopy(_pcm, 0, _pcmBytes, 0, frames * 4);
                    _audioProvider.AddSamples(_pcmBytes, 0, frames * 4);
                }
                else
                {
                    _audioResampler.Process(_pcm, frames, out var resampledBytes, out var resampledByteCount);
                    _audioProvider.AddSamples(resampledBytes, 0, resampledByteCount);
                }
            }
        }

        AppendFftHistory(rawIq);
        var now = Stopwatch.GetTimestamp();
        if (now - _lastFftTicks >= Stopwatch.Frequency / 30)
        {
            _lastFftTicks = now;
            UpdateSpectrum(swapIq, dcOffset, iqImbalance, invertSpectrum);
        }
    }

    private void AppendFftHistory(ReadOnlySpan<byte> rawIq)
    {
        if (rawIq.Length == 0) return;
        lock (_spectrumLock)
        {
            var capacity = _fftHistory.Length;
            if (rawIq.Length >= capacity)
            {
                rawIq.Slice(rawIq.Length - capacity).CopyTo(_fftHistory);
                _fftHistoryWrite = 0;
                _fftHistoryCount = capacity;
                return;
            }

            var first = Math.Min(rawIq.Length, capacity - _fftHistoryWrite);
            rawIq.Slice(0, first).CopyTo(_fftHistory.AsSpan(_fftHistoryWrite));
            if (first < rawIq.Length)
            {
                rawIq.Slice(first).CopyTo(_fftHistory);
            }

            _fftHistoryWrite = (_fftHistoryWrite + rawIq.Length) % capacity;
            _fftHistoryCount = Math.Min(capacity, _fftHistoryCount + rawIq.Length);
        }
    }

    private void CopyLatestFftHistory(Span<byte> destination)
    {
        var capacity = _fftHistory.Length;
        var count = destination.Length;
        var start = (_fftHistoryWrite - count + capacity) % capacity;
        var first = Math.Min(count, capacity - start);
        _fftHistory.AsSpan(start, first).CopyTo(destination);
        if (first < count)
        {
            _fftHistory.AsSpan(0, count - first).CopyTo(destination.Slice(first));
        }
    }

    private void UpdateSpectrum(bool swapIq, DcOffsetCorrection dcOffset, IqImbalanceCorrection iqImbalance, bool invertSpectrum)
    {
        lock (_spectrumLock)
        {
            var size = _fftSize;
            var averaging = _fftAveraging;
            var overlap = _fftOverlapPercent;
            var historySamples = _fftHistoryCount / 2;
            var frames = FftPolicy.AvailableFrameCount(historySamples, size, averaging, overlap);
            if (frames <= 0) return;

            var hopSamples = FftPolicy.HopSamples(size, overlap);
            var spanBytes = (size + (frames - 1) * hopSamples) * 2;
            CopyLatestFftHistory(_fftInputScratch.AsSpan(0, spanBytes));
            Array.Clear(_fftScratch, 0, size);
            var frameBytes = size * 2;
            var hopBytes = hopSamples * 2;
            for (var frame = 0; frame < frames; frame++)
            {
                _analyzer.ComputePower(
                    _fftInputScratch.AsSpan(frame * hopBytes, frameBytes),
                    _fftPowerScratch,
                    swapIq,
                    dcOffset,
                    iqImbalance,
                    invertSpectrum);
                for (var i = 0; i < size; i++)
                {
                    _fftScratch[i] += _fftPowerScratch[i];
                }
            }

            var scale = 1f / frames;
            for (var i = 0; i < size; i++)
            {
                var db = 10f * MathF.Log10(_fftScratch[i] * scale + 1e-20f);
                if (db < -140f) db = -140f;
                if (db > 12f) db = 12f;
                _latestSpectrum[i] = db;
            }

            _spectrumVersion++;
        }
    }

    private void MaybeAutoDetectMode()
    {
        var now = Stopwatch.GetTimestamp();
        if (now - _lastAutoModeTicks < Stopwatch.Frequency) return;
        _lastAutoModeTicks = now;

        if (!TryAutoDetectMode(out var mode, out var bandwidthHz)) return;

        DemodMode currentMode;
        double currentBandwidth;
        lock (_configLock)
        {
            currentMode = _mode;
            currentBandwidth = _bandwidthHz;
        }

        if (currentMode == mode && Math.Abs(currentBandwidth - bandwidthHz) < 1.0) return;
        SetMode(mode, bandwidthHz);
    }

    private void UpdateIqSnapshot(ReadOnlySpan<byte> rawIq)
    {
        if (rawIq.Length == 0) return;

        lock (_snapshotLock)
        {
            if (rawIq.Length >= _iqSnapshot.Length)
            {
                rawIq.Slice(rawIq.Length - _iqSnapshot.Length).CopyTo(_iqSnapshot);
                _iqSnapshotFilled = _iqSnapshot.Length;
                return;
            }

            var total = _iqSnapshotFilled + rawIq.Length;
            var drop = Math.Max(0, total - _iqSnapshot.Length);
            var keep = _iqSnapshotFilled - drop;
            if (keep > 0)
            {
                Buffer.BlockCopy(_iqSnapshot, drop, _iqSnapshot, 0, keep);
            }

            rawIq.CopyTo(_iqSnapshot.AsSpan(keep));
            _iqSnapshotFilled = keep + rawIq.Length;
        }
    }

    private void StartAudioOutput(string? deviceId)
    {
        lock (_audioLock)
        {
            StopAudioOutputUnsafe();
            var exclusiveRequested = _audioExclusiveMode;
            var latencyMs = AudioOutputPolicy.NormalizeLatencyMs(_audioLatencyMs);
            var jitterMs = AudioOutputPolicy.NormalizeJitterBufferMs(_audioJitterBufferMs);
            var sampleRate = AudioOutputPolicy.NormalizeSampleRate(_audioOutputSampleRate);
            try
            {
                StartAudioOutputUnsafe(deviceId, exclusiveRequested, latencyMs, jitterMs, sampleRate);
                _audioExclusiveFallback = false;
                _audioFallbackReason = null;
                return;
            }
            catch (Exception ex)
            {
                StopAudioOutputUnsafe();
                if (!exclusiveRequested)
                {
                    _audioExclusiveActive = false;
                    _audioExclusiveFallback = false;
                    _audioFallbackReason = null;
                    _audioAvailable = false;
                    _audioError = ex.Message;
                    return;
                }

                try
                {
                    StartAudioOutputUnsafe(deviceId, false, latencyMs, jitterMs, sampleRate);
                    _audioExclusiveActive = false;
                    _audioExclusiveFallback = true;
                    _audioFallbackReason = ex.Message;
                    _audioError = null;
                    _audioAvailable = true;
                }
                catch (Exception fallbackEx)
                {
                    StopAudioOutputUnsafe();
                    _audioExclusiveActive = false;
                    _audioExclusiveFallback = false;
                    _audioFallbackReason = null;
                    _audioAvailable = false;
                    _audioError = fallbackEx.Message;
                }
            }
        }
    }

    private void StartAudioOutputUnsafe(string? deviceId, bool exclusive, int latencyMs, int jitterMs, int sampleRate)
    {
        using var enumerator = new MMDeviceEnumerator();
        MMDevice? device = null;
        if (!string.IsNullOrEmpty(deviceId))
        {
            try
            {
                device = enumerator.GetDevice(deviceId);
            }
            catch
            {
                device = null;
            }
        }

        device ??= enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        _wasapiDevice = device;

        var format = new WaveFormat(sampleRate, 16, 2);
        if (exclusive && !device.AudioClient.IsFormatSupported(AudioClientShareMode.Exclusive, format, out _))
        {
            throw new InvalidOperationException($"{sampleRate} Hz 16-bit stereo is not supported in exclusive mode by the selected output device.");
        }

        _audioProvider = new BufferedWaveProvider(format)
        {
            BufferDuration = TimeSpan.FromMilliseconds(jitterMs),
            DiscardOnBufferOverflow = true,
            ReadFully = true,
        };
        _audioResampler = sampleRate == AudioSampleRate ? null : new AudioOutputResampler(AudioSampleRate, sampleRate);
        _wasapiOut = new WasapiOut(device, exclusive ? AudioClientShareMode.Exclusive : AudioClientShareMode.Shared, true, latencyMs);
        _wasapiOut.Init(_audioProvider);
        _wasapiOut.Play();
        _audioExclusiveActive = exclusive;
        _audioExclusiveFallback = false;
        _audioFallbackReason = null;
        _audioAvailable = true;
        _audioError = null;
    }

    private void StopAudioOutput()
    {
        lock (_audioLock)
        {
            StopAudioOutputUnsafe();
        }
    }

    private void StopAudioOutputUnsafe()
    {
        try
        {
            _wasapiOut?.Stop();
        }
        catch
        {
            // Ignore audio shutdown errors.
        }

        _wasapiOut?.Dispose();
        _wasapiOut = null;
        _wasapiDevice?.Dispose();
        _wasapiDevice = null;
        _audioProvider = null;
        _audioResampler = null;
        _audioExclusiveActive = false;
        _audioExclusiveFallback = false;
        _audioFallbackReason = null;
        _audioAvailable = false;
    }

    private void SetError(string message)
    {
        lock (_statusLock)
        {
            _lastError = message;
        }
    }

    private uint ClampFrequency(double frequencyHz)
    {
        if (double.IsNaN(frequencyHz) || double.IsInfinity(frequencyHz))
        {
            return 100_000_000;
        }

        bool upconverterEnabled;
        double upconverterLoHz;
        UpconverterMode upconverterMode;
        lock (_configLock)
        {
            upconverterEnabled = _upconverterEnabled;
            upconverterLoHz = _upconverterLoHz;
            upconverterMode = _upconverterMode;
        }

        double minFrequency;
        double maxFrequency;
        if (upconverterEnabled)
        {
            minFrequency = UpconverterPolicy.MinTargetFrequencyHzFor(upconverterLoHz, upconverterMode);
            maxFrequency = UpconverterPolicy.MaxTargetFrequencyHzFor(upconverterLoHz, upconverterMode);
        }
        else
        {
            minFrequency = _directSamplingMode == DirectSamplingMode.Off
                ? TunerMinFrequencyHz
                : DirectSamplingMinFrequencyHz;
            maxFrequency = MaxFrequencyHz;
        }

        var clamped = Math.Clamp(frequencyHz, minFrequency, maxFrequency);
        return (uint)Math.Round(clamped);
    }

    private uint ComputeHardwareCenter(uint requestedVfo, uint sampleRate)
    {
        bool enabled;
        double offsetHz;
        bool upconverterEnabled;
        double upconverterLoHz;
        UpconverterMode upconverterMode;
        lock (_configLock)
        {
            enabled = _offsetTuningEnabled;
            offsetHz = _offsetTuningHz;
            upconverterEnabled = _upconverterEnabled;
            upconverterLoHz = _upconverterLoHz;
            upconverterMode = _upconverterMode;
        }

        if (!enabled || offsetHz <= 0.0) return requestedVfo;

        var rate = sampleRate > 0 ? sampleRate : 2_048_000;
        var offset = Math.Min(offsetHz, 0.40 * rate);
        var baseHardware = !upconverterEnabled
            ? requestedVfo
            : UpconverterPolicy.ToHardwareFrequencyHz(requestedVfo, upconverterLoHz, upconverterMode);
        var minHardware = !upconverterEnabled && _directSamplingMode != DirectSamplingMode.Off
            ? DirectSamplingMinFrequencyHz
            : TunerMinFrequencyHz;

        var plus = baseHardware + offset;
        var minus = baseHardware - offset;
        var chosen = plus <= MaxFrequencyHz && plus >= minHardware
            ? plus
            : minus >= minHardware && minus <= MaxFrequencyHz
                ? minus
                : baseHardware;

        if (!upconverterEnabled) return (uint)Math.Round(chosen);
        var virtualCenter = UpconverterPolicy.FromHardwareFrequencyHz(chosen, upconverterLoHz, upconverterMode);
        return (uint)Math.Round(Math.Max(0.0, virtualCenter));
    }
}
