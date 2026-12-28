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
    string? ClockSource = null);

public interface ISdrReceiver : IDisposable
{
    string BackendName { get; }

    string TunerName { get; }

    int[] TunerGainsTenthDb { get; }

    bool BiasTeeSupported { get; }

    bool RtlAgcSupported { get; }

    bool DirectSamplingSupported { get; }

    bool ClockSourceSupported { get; }

    IReadOnlyList<string> ClockSources { get; }

    string ClockSource { get; }

    uint ActualSampleRate { get; }

    bool SampleRateFallback { get; }

    uint ActualCenterFrequency { get; }

    int ActualGainTenthDb { get; }

    void Open(SdrReceiverOpenOptions options);

    void Start(Action<IntPtr, int> dataCallback, Action<string> errorCallback);

    void Stop();

    void SetCenterFrequency(uint frequencyHz);

    void SetSampleRate(uint rate);

    void SetGain(bool auto, int gainTenthDb);

    void SetPpm(int ppm);

    void SetRtlAgc(bool enabled);

    bool SetBiasTee(bool enabled);

    bool SetDirectSampling(DirectSamplingMode mode);

    bool SetClockSource(string source);
}
