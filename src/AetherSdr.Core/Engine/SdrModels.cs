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
    public bool GainAuto { get; init; } = true;
    public int GainTenthDb { get; init; } = 300;
    public bool RtlAgc { get; init; }
    public bool BiasTee { get; init; }
    public DirectSamplingMode DirectSampling { get; init; } = DirectSamplingMode.Off;
    public int DeviceOpenRetries { get; init; } = DeviceOpenPolicy.DefaultRetries;
    public int DeviceOpenTimeoutMs { get; init; } = DeviceOpenPolicy.DefaultTimeoutMs;
    public string? ClockSource { get; init; }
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
    public DemodMode Mode { get; init; } = DemodMode.WFM;
    public double BandwidthHz { get; init; } = 200000;
    public double SquelchDb { get; init; } = -100;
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
    double FmNoiseReductionPercent);
