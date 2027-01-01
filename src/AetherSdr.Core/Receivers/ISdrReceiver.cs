using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Receivers;

public enum DirectSamplingMode
{
    Off,
    I,
    Q,
    Auto,
}

public sealed record SdrReceiverOpenOptions(
    int DeviceIndex,
    string DeviceName,
    string ModelName,
    string DriverKey,
    uint SampleRate,
    uint CenterFrequency,
    int Ppm,
    bool GainAuto,
    int GainTenthDb,
    bool RtlAgc,
    bool BiasTee,
    DirectSamplingMode DirectSampling = DirectSamplingMode.Off,
    int DeviceOpenRetries = DeviceOpenPolicy.DefaultRetries,
    int DeviceOpenTimeoutMs = DeviceOpenPolicy.DefaultTimeoutMs,
    string? ClockSource = null,
    int RtlAgcThreshold = RtlAgcTuningPolicy.DefaultThreshold,
    int RtlAgcAttack = RtlAgcTuningPolicy.DefaultAttack,
    int RtlAgcDecay = RtlAgcTuningPolicy.DefaultDecay,
    string? TimeSource = null,
    string? Antenna = null,
    IReadOnlyDictionary<string, int>? GainStages = null,
    int UsbBufferCount = RtlUsbBufferPolicy.DefaultBufferCount,
    int UsbBufferSizeKb = RtlUsbBufferPolicy.DefaultBufferSizeKb,
    TunerFilterBandwidthMode TunerFilterBandwidth = TunerFilterBandwidthMode.Auto,
    bool UpconverterEnabled = false,
    double UpconverterLoHz = UpconverterPolicy.DefaultLoHz,
    UpconverterMode UpconverterMode = UpconverterMode.Sum,
    IReadOnlyDictionary<string, string>? StreamArgs = null,
    IReadOnlyList<int>? CustomGainTableTenthDb = null,
    R82xxGainDistribution? R82xxGainDistribution = null);

public interface ISdrReceiver : IDisposable
{
    string BackendName { get; }

    string TunerName { get; }

    int[] TunerGainsTenthDb { get; }

    int[] BuiltInTunerGainsTenthDb { get; }

    bool R82xxGainStagesSupported { get; }

    int R82xxLnaIndex { get; }

    int R82xxMixerIndex { get; }

    int R82xxVgaIndex { get; }

    bool GainStagesSupported { get; }

    IReadOnlyList<GainStage> GainStages { get; }

    bool UsbTransferSupported { get; }

    int UsbBufferCount { get; }

    int UsbBufferSizeKb { get; }

    bool TunerFilterBandwidthSupported { get; }

    TunerFilterBandwidthMode TunerFilterBandwidth { get; }

    bool UpconverterSupported { get; }

    bool UpconverterEnabled { get; }

    double UpconverterLoHz { get; }

    UpconverterMode UpconverterMode { get; }

    bool BiasTeeSupported { get; }

    bool RtlAgcSupported { get; }

    bool RtlAgcTuningSupported { get; }

    bool DirectSamplingSupported { get; }

    bool ClockSourceSupported { get; }

    IReadOnlyList<string> ClockSources { get; }

    string ClockSource { get; }

    bool TimeSourceSupported { get; }

    IReadOnlyList<string> TimeSources { get; }

    string TimeSource { get; }

    bool AntennaSupported { get; }

    IReadOnlyList<string> Antennas { get; }

    string Antenna { get; }

    IReadOnlyDictionary<string, string> StreamArgs { get; }

    IReadOnlyList<SdrSensor> ReadSensors();

    bool GpioSupported { get; }

    IReadOnlyList<string> GpioBanks { get; }

    IReadOnlyList<SdrGpioBank> ReadGpioBanks();

    bool SetGpioDirection(string bank, uint mask);

    bool WriteGpio(string bank, uint value);

    uint ActualSampleRate { get; }

    bool SampleRateFallback { get; }

    uint ActualCenterFrequency { get; }

    uint ActualHardwareCenterFrequency { get; }

    int ActualGainTenthDb { get; }

    void Open(SdrReceiverOpenOptions options);

    void Start(Action<IntPtr, int> dataCallback, Action<string> errorCallback);

    void Stop();

    void SetCenterFrequency(uint frequencyHz);

    void SetSampleRate(uint rate);

    void SetGain(bool auto, int gainTenthDb);

    bool SetGainTable(IReadOnlyList<int>? customGainTable);

    bool SetGainStage(string name, int tenthDb);

    bool SetR82xxGainStage(string name, int index);

    bool SetR82xxGainDistribution(int lnaIndex, int mixerIndex, int vgaIndex);

    bool SetTunerFilterBandwidth(TunerFilterBandwidthMode mode);

    bool SetUpconverter(bool enabled, double loHz, UpconverterMode mode = UpconverterMode.Sum);

    void SetPpm(int ppm);

    void SetRtlAgc(bool enabled);

    void SetRtlAgcTuning(int threshold, int attack, int decay);

    bool SetBiasTee(bool enabled);

    bool SetDirectSampling(DirectSamplingMode mode);

    bool SetClockSource(string source);

    bool SetTimeSource(string source);

    bool SetAntenna(string antenna);
}
