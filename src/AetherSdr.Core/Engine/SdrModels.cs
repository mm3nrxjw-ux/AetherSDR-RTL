using AetherSdr.Core.Dsp;
using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Engine;

public sealed record AudioOutputDevice(string? DeviceId, string Name, bool IsDefault)
{
    public override string ToString() => Name;
}

public sealed record SdrStartOptions
{
    public int DeviceIndex { get; init; }
    public string DeviceName { get; init; } = "RTL-SDR";
    public string ReceiverModelId { get; init; } = "rtl-r820t";
    public uint SampleRate { get; init; } = 2048000;
    public uint CenterFrequency { get; init; } = 100000000;
    public int Ppm { get; init; }
    public DspThreadPriority DspThreadPriority { get; init; } = DspThreadPriority.Normal;
    public int DspThreadAffinityCore { get; init; } = -1;
    public bool GainAuto { get; init; } = true;
    public int GainTenthDb { get; init; } = 300;
    public bool RtlAgc { get; init; }
    public int RtlAgcThreshold { get; init; } = RtlAgcTuningPolicy.DefaultThreshold;
    public int RtlAgcAttack { get; init; } = RtlAgcTuningPolicy.DefaultAttack;
    public int RtlAgcDecay { get; init; } = RtlAgcTuningPolicy.DefaultDecay;
    public bool BiasTee { get; init; }
    public AmDetectorMode AmDetector { get; init; } = AmDetectorMode.Envelope;
    public DirectSamplingMode DirectSampling { get; init; } = DirectSamplingMode.Off;
    public int DeviceOpenRetries { get; init; } = DeviceOpenPolicy.DefaultRetries;
    public int DeviceOpenTimeoutMs { get; init; } = DeviceOpenPolicy.DefaultTimeoutMs;
    public string? ClockSource { get; init; }
    public string? TimeSource { get; init; }
    public string? Antenna { get; init; }
    public IReadOnlyDictionary<string, int>? GainStages { get; init; }
    public int UsbBufferCount { get; init; } = RtlUsbBufferPolicy.DefaultBufferCount;
    public int UsbBufferSizeKb { get; init; } = RtlUsbBufferPolicy.DefaultBufferSizeKb;
    public TunerFilterBandwidthMode TunerFilterBandwidth { get; init; } = TunerFilterBandwidthMode.Auto;
    public bool UpconverterEnabled { get; init; }
    public double UpconverterLoHz { get; init; } = UpconverterPolicy.DefaultLoHz;
    public UpconverterMode UpconverterMode { get; init; } = UpconverterMode.Sum;
    public IReadOnlyDictionary<string, string>? StreamArgs { get; init; }
    public IReadOnlyList<int>? CustomGainTableTenthDb { get; init; }
    public R82xxGainDistribution? R82xxGainDistribution { get; init; }
    public AgcMode AgcMode { get; init; } = AgcMode.Medium;
    public double AgcTargetLevelPercent { get; init; } = AgcPolicy.DefaultTargetPercent;
    public double AgcAttackMs { get; init; } = 25.0;
    public double AgcReleaseMs { get; init; } = 300.0;
    public double AgcDecayMs { get; init; } = 500.0;
    public bool CompressorEnabled { get; init; }
    public double CompressorThresholdDb { get; init; } = -18.0;
    public double CompressorRatio { get; init; } = 4.0;
    public double CompressorAttackMs { get; init; } = 10.0;
    public double CompressorReleaseMs { get; init; } = 150.0;
    public bool OffsetTuningEnabled { get; init; }
    public double OffsetTuningHz { get; init; } = 500_000.0;
    public bool SwapIq { get; init; }
    public DcOffsetMode DcOffsetMode { get; init; } = DcOffsetMode.Off;
    public double DcOffsetManualI { get; init; }
    public double DcOffsetManualQ { get; init; }
    public bool IqImbalanceEnabled { get; init; }
    public double IqImbalanceAmplitudeDb { get; init; }
    public double IqImbalancePhaseDeg { get; init; }
    public bool FmStereoEnabled { get; init; } = true;
    public FmDeEmphasisMode FmDeEmphasis { get; init; } = FmDeEmphasisMode.Us50;
    public double FmPilotLockThresholdPercent { get; init; } = FmStereoPolicy.DefaultPilotLockThresholdPercent;
    public double FmStereoBlendPercent { get; init; } = FmStereoPolicy.DefaultStereoBlendPercent;
    public double FmNoiseReductionPercent { get; init; } = FmNoiseReductionPolicy.DefaultPercent;
    public double SsbOffsetHz { get; init; } = 1500.0;
    public double SsbLowCutHz { get; init; } = SsbPassbandPolicy.DefaultLowCutHz;
    public double SsbHighCutHz { get; init; } = SsbPassbandPolicy.DefaultHighCutHz;
    public double CwPitchHz { get; init; } = CwPolicy.DefaultPitchHz;
    public bool CwDecoderEnabled { get; init; } = true;
    public double CwDecoderWpm { get; init; } = CwPolicy.DefaultWpm;
    public double CwDecoderThresholdPercent { get; init; } = CwPolicy.DefaultThresholdPercent;
    public bool AutoModeEnabled { get; init; }
    public bool NbEnabled { get; init; }
    public double NbLevel { get; init; } = 50.0;
    public bool AnlEnabled { get; init; }
    public double AnlLevel { get; init; } = 50.0;
    public bool NotchEnabled { get; init; }
    public double NotchFrequencyHz { get; init; } = 1000.0;
    public bool AutoNotchEnabled { get; init; }
    public double AutoNotchLevel { get; init; } = 50.0;
    public bool SpectralNrEnabled { get; init; }
    public SpectralNoiseReductionMode SpectralNrMode { get; init; } = SpectralNoiseReductionMode.Wiener;
    public double SpectralNrStrength { get; init; } = SpectralNoiseReductionPolicy.DefaultStrength;
    public bool AdaptiveFilterEnabled { get; init; }
    public AdaptiveFilterMode AdaptiveFilterMode { get; init; } = AdaptiveFilterMode.Lms;
    public double AdaptiveFilterStrength { get; init; } = AdaptiveFilterPolicy.DefaultStrength;
    public bool EqualizerEnabled { get; init; }
    public string EqualizerGains { get; init; } = AudioEqualizerPolicy.DefaultGainsText;
    public DemodMode Mode { get; init; } = DemodMode.WFM;
    public double BandwidthHz { get; init; } = 200000;
    public double SquelchDb { get; init; } = -100;
    public AetherSdr.Core.Dsp.SquelchMode SquelchMode { get; init; } = AetherSdr.Core.Dsp.SquelchMode.Level;
    public double CtcssToneHz { get; init; } = 100.0;
    public string DcsCode { get; init; } = "023";
    public DcsPolarity DcsPolarity { get; init; } = DcsPolarity.Normal;
    public double Volume { get; init; } = 0.7;
    public bool Muted { get; init; }
    public string? AudioDeviceId { get; init; }
}

public sealed record EngineStatus(
    bool IsRunning,
    string DeviceName,
    string TunerName,
    uint SampleRate,
    uint ActualSampleRate,
    double CenterFrequency,
    double VfoFrequency,
    double SignalDbfs,
    bool StereoLocked,
    float AudioPeak,
    long DroppedBytes,
    string? LastError,
    bool BiasTeeSupported,
    bool BiasTeeOn,
    bool GainAuto,
    int GainTenthDb,
    int Ppm,
    bool RtlAgc,
    bool RtlAgcTuningSupported,
    int RtlAgcThreshold,
    int RtlAgcAttack,
    int RtlAgcDecay,
    bool SwapIq,
    bool FmStereoEnabled,
    double SsbOffsetHz,
    bool AutoModeEnabled,
    string ReceiverModelId,
    bool RtlAgcSupported,
    bool DirectSamplingSupported,
    DirectSamplingMode DirectSampling,
    bool OffsetTuningEnabled,
    double OffsetTuningHz,
    DemodMode Mode,
    double BandwidthHz,
    double SquelchDb,
    double Volume,
    bool Muted,
    bool Recording,
    string? RecordPath,
    double RecordSeconds,
    string? AudioDeviceId,
    bool AudioAvailable,
    string? AudioError,
    int FftSize,
    double SpectrumSpanHz,
    int[] TunerGainsTenthDb,
    uint RequestedSampleRate,
    bool SampleRateFallback,
    bool ClockSourceSupported,
    string[] ClockSources,
    string ClockSource,
    bool TimeSourceSupported,
    string[] TimeSources,
    string TimeSource,
    bool AntennaSupported,
    string[] Antennas,
    string Antenna,
    AgcMode AgcMode,
    bool CompressorEnabled,
    double CompressorThresholdDb,
    double CompressorRatio,
    double CompressorAttackMs,
    double CompressorReleaseMs,
    FmDeEmphasisMode FmDeEmphasis,
    DcOffsetMode DcOffsetMode,
    double DcOffsetI,
    double DcOffsetQ,
    double AgcTargetLevelPercent,
    double AgcAttackMs,
    double AgcReleaseMs,
    double AgcDecayMs,
    double FmPilotLockThresholdPercent,
    double FmStereoBlendPercent,
    RdsState RdsState,
    double CwPitchHz,
    bool CwDecoderEnabled,
    double CwDecoderWpm,
    double CwDecoderThresholdPercent,
    CwDecoderState CwState,
    double SsbLowCutHz,
    double SsbHighCutHz,
    double FmNoiseReductionPercent,
    bool GainStagesSupported,
    GainStage[] GainStages,
    bool UsbTransferSupported,
    int UsbBufferCount,
    int UsbBufferSizeKb,
    bool TunerFilterBandwidthSupported,
    TunerFilterBandwidthMode TunerFilterBandwidth,
    bool UpconverterSupported,
    bool UpconverterEnabled,
    double UpconverterLoHz,
    double HardwareCenterFrequency,
    bool IqImbalanceEnabled,
    double IqImbalanceAmplitudeDb,
    double IqImbalancePhaseDeg,
    UpconverterMode UpconverterMode,
    bool SensorsSupported,
    SdrSensor[] Sensors,
    bool GpioSupported,
    SdrGpioBank[] GpioBanks,
    string[] StreamArgs,
    int[] BuiltInTunerGainsTenthDb,
    bool R82xxGainStagesSupported,
    int R82xxLnaIndex,
    int R82xxMixerIndex,
    int R82xxVgaIndex,
    int RecordSegmentIndex,
    bool IqRecording,
    string? IqRecordPath,
    double IqRecordSeconds,
    long IqRecordBytes,
    bool IqPlaybackActive,
    string? IqPlaybackPath,
    double IqPlaybackSeconds,
    double IqPlaybackTotalSeconds,
    bool IqPlaybackFinished,
    bool AudioExclusiveMode,
    bool AudioExclusiveActive,
    bool AudioExclusiveFallback,
    string? AudioFallbackReason,
    int AudioLatencyMs,
    int AudioJitterBufferMs,
    int AudioOutputSampleRate,
    AudioChannelMode AudioChannelMode,
    AudioChannelMapping AudioChannelMapping,
    FftWindow FftWindow,
    int FftAveraging,
    int FftOverlapPercent,
    bool SpectralNrEnabled,
    SpectralNoiseReductionMode SpectralNrMode,
    double SpectralNrStrength,
    bool AdaptiveFilterEnabled,
    AdaptiveFilterMode AdaptiveFilterMode,
    double AdaptiveFilterStrength,
    bool EqualizerEnabled,
    double[] EqualizerGains,
    DspThreadPriority DspThreadPriority = DspThreadPriority.Normal,
    int DspThreadAffinityCore = -1,
    DspThreadPriority ActiveDspThreadPriority = DspThreadPriority.Normal,
    int ActiveDspThreadAffinityCore = -1,
    double DataAgeSeconds = 0,
    double DspAgeSeconds = 0,
    AmDetectorMode AmDetector = AmDetectorMode.Envelope,
    string DtmfDigits = "",
    AetherSdr.Core.Dsp.SquelchMode SquelchMode = AetherSdr.Core.Dsp.SquelchMode.Level,
    double CtcssToneHz = 100.0,
    string DcsCode = "023",
    double DetectedCtcssHz = 0.0,
    string DetectedDcsCode = "",
    bool DetectedDcsInverted = false,
    DcsPolarity DcsPolarity = DcsPolarity.Normal);
