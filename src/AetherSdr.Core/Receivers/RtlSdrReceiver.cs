using System.Diagnostics;
using AetherSdr.Core.Native;

namespace AetherSdr.Core.Receivers;

public sealed unsafe class RtlSdrReceiver : ISdrReceiver
{
    private IntPtr _device;
    private Thread? _readThread;
    private volatile bool _running;
    private Action<IntPtr, int>? _dataCallback;
    private Action<string>? _errorCallback;
    private readonly RtlSdrNative.ReadAsyncCallback _nativeCallback;
    private int _actualGainTenthDb;
    private DirectSamplingMode _directSamplingMode = DirectSamplingMode.Off;
    private const uint DirectSamplingThresholdHz = 24_000_000;

    public RtlSdrReceiver()
    {
        _nativeCallback = OnNativeData;
    }

    public string BackendName => "RTL-SDR";

    public string TunerName { get; private set; } = "RTL-SDR";

    public int[] TunerGainsTenthDb { get; private set; } = Array.Empty<int>();

    public bool BiasTeeSupported { get; private set; }

    public bool RtlAgcSupported => true;

    public bool DirectSamplingSupported { get; private set; }

    public bool ClockSourceSupported => false;

    public IReadOnlyList<string> ClockSources => Array.Empty<string>();

    public string ClockSource => "Internal";

    public uint ActualSampleRate { get; private set; }

    public bool SampleRateFallback { get; private set; }

    public uint ActualCenterFrequency { get; private set; }

    public int ActualGainTenthDb => _actualGainTenthDb;

    public void Open(SdrReceiverOpenOptions options)
    {
        var retries = DeviceOpenPolicy.NormalizeRetries(options.DeviceOpenRetries);
        var timeoutMs = DeviceOpenPolicy.NormalizeTimeoutMs(options.DeviceOpenTimeoutMs);
        var stopwatch = Stopwatch.StartNew();
        var attempts = 0;
        int rc;
        IntPtr device;
        while (true)
        {
            attempts++;
            rc = RtlSdrNative.rtlsdr_open(out device, (uint)options.DeviceIndex);
            if (rc == 0 && device != IntPtr.Zero) break;
            if (!DeviceOpenPolicy.ShouldRetry(attempts, retries, stopwatch.ElapsedMilliseconds, timeoutMs))
            {
                throw new InvalidOperationException(
                    $"Could not open RTL-SDR device {options.DeviceIndex} after {attempts} attempt{(attempts == 1 ? string.Empty : "s")} in {stopwatch.Elapsed.TotalSeconds:0.0} s (error {rc}). It may be in use by another application.");
            }

            var delay = DeviceOpenPolicy.GetRetryDelayMs(stopwatch.ElapsedMilliseconds, timeoutMs);
            if (delay > 0) Thread.Sleep(delay);
        }

        _device = device;
        try
        {
            var tunerType = RtlSdrNative.rtlsdr_get_tuner_type(device);
            TunerName = RtlSdrNative.GetTunerName(tunerType);

            var gainCount = RtlSdrNative.rtlsdr_get_tuner_gains(device, null);
            var gains = gainCount > 0 ? new int[gainCount] : Array.Empty<int>();
            if (gainCount > 0)
            {
                RtlSdrNative.rtlsdr_get_tuner_gains(device, gains);
            }

            TunerGainsTenthDb = gains;

            var appliedRate = options.SampleRate;
            rc = RtlSdrNative.rtlsdr_set_sample_rate(device, appliedRate);
            if (rc != 0)
            {
                appliedRate = SampleRatePolicy.NearestPreset(options.SampleRate);
                rc = RtlSdrNative.rtlsdr_set_sample_rate(device, appliedRate);
                if (rc != 0)
                {
                    throw new InvalidOperationException(
                        $"The dongle rejected the {options.SampleRate / 1_000_000.0:F3} MS/s sample rate and the {appliedRate / 1_000_000.0:F3} MS/s fallback (error {rc}).");
                }

                SampleRateFallback = true;
            }

            var actualRate = RtlSdrNative.rtlsdr_get_sample_rate(device);
            ActualSampleRate = actualRate != 0 ? actualRate : appliedRate;

            RtlSdrNative.rtlsdr_set_freq_correction(device, options.Ppm);

            _directSamplingMode = options.DirectSampling;
            DirectSamplingSupported = RtlSdrNative.TrySetDirectSampling(
                device,
                ResolveDirectSamplingMode(_directSamplingMode, options.CenterFrequency));

            rc = RtlSdrNative.rtlsdr_set_center_freq(device, options.CenterFrequency);
            if (rc != 0)
            {
                throw new InvalidOperationException(
                    $"The tuner could not tune to {options.CenterFrequency / 1e6:F3} MHz (error {rc}).");
            }

            var actualCenter = RtlSdrNative.rtlsdr_get_center_freq(device);
            ActualCenterFrequency = actualCenter != 0 ? actualCenter : options.CenterFrequency;

            var requestedGain = options.GainTenthDb;
            if (!options.GainAuto && gains.Length > 0)
            {
                requestedGain = gains.OrderBy(g => Math.Abs(g - requestedGain)).First();
            }

            RtlSdrNative.rtlsdr_set_tuner_gain_mode(device, options.GainAuto ? 0 : 1);
            if (!options.GainAuto)
            {
                rc = RtlSdrNative.rtlsdr_set_tuner_gain(device, requestedGain);
                if (rc != 0)
                {
                    throw new InvalidOperationException(
                        $"The tuner rejected the {requestedGain / 10.0:F1} dB gain setting (error {rc}).");
                }
            }

            _actualGainTenthDb = options.GainAuto
                ? requestedGain
                : RtlSdrNative.rtlsdr_get_tuner_gain(device);

            RtlSdrNative.rtlsdr_set_agc_mode(device, options.RtlAgc ? 1 : 0);
            BiasTeeSupported = RtlSdrNative.TrySetBiasTee(device, options.BiasTee);
            RtlSdrNative.rtlsdr_reset_buffer(device);
        }
        catch
        {
            RtlSdrNative.rtlsdr_close(device);
            _device = IntPtr.Zero;
            throw;
        }
    }

    public void Start(Action<IntPtr, int> dataCallback, Action<string> errorCallback)
    {
        if (_device == IntPtr.Zero) throw new InvalidOperationException("The RTL-SDR receiver is not open.");
        _dataCallback = dataCallback;
        _errorCallback = errorCallback;
        _running = true;
        _readThread = new Thread(RtlReadLoop) { IsBackground = true, Name = "AetherSDR RTL-SDR" };
        _readThread.Start();
    }

    public void Stop()
    {
        _running = false;
        var device = _device;
        if (device != IntPtr.Zero)
        {
            try
            {
                RtlSdrNative.rtlsdr_cancel_async(device);
            }
            catch
            {
                // The device may already be gone.
            }
        }

        var thread = _readThread;
        _readThread = null;
        if (thread != null && thread != Thread.CurrentThread)
        {
            thread.Join(1000);
        }
    }

    public void SetCenterFrequency(uint frequencyHz)
    {
        if (_device == IntPtr.Zero) return;
        var rc = RtlSdrNative.rtlsdr_set_center_freq(_device, frequencyHz);
        if (rc == 0)
        {
            var readBack = RtlSdrNative.rtlsdr_get_center_freq(_device);
            ActualCenterFrequency = readBack != 0 ? readBack : frequencyHz;
            if (_directSamplingMode == DirectSamplingMode.Auto)
            {
                var nativeMode = ResolveDirectSamplingMode(_directSamplingMode, ActualCenterFrequency);
                if (RtlSdrNative.TrySetDirectSampling(_device, nativeMode))
                {
                    DirectSamplingSupported = true;
                    RtlSdrNative.rtlsdr_set_center_freq(_device, ActualCenterFrequency);
                }
            }
        }
    }

    public void SetSampleRate(uint rate)
    {
        if (_device == IntPtr.Zero) return;
        var rc = RtlSdrNative.rtlsdr_set_sample_rate(_device, rate);
        if (rc == 0)
        {
            var readBack = RtlSdrNative.rtlsdr_get_sample_rate(_device);
            ActualSampleRate = readBack != 0 ? readBack : rate;
        }
    }

    public void SetGain(bool auto, int gainTenthDb)
    {
        if (_device == IntPtr.Zero) return;
        RtlSdrNative.rtlsdr_set_tuner_gain_mode(_device, auto ? 0 : 1);
        if (!auto)
        {
            RtlSdrNative.rtlsdr_set_tuner_gain(_device, gainTenthDb);
            _actualGainTenthDb = RtlSdrNative.rtlsdr_get_tuner_gain(_device);
        }
        else
        {
            _actualGainTenthDb = gainTenthDb;
        }
    }

    public void SetPpm(int ppm)
    {
        if (_device == IntPtr.Zero) return;
        RtlSdrNative.rtlsdr_set_freq_correction(_device, ppm);
        RtlSdrNative.rtlsdr_set_center_freq(_device, ActualCenterFrequency);
    }

    public void SetRtlAgc(bool enabled)
    {
        if (_device != IntPtr.Zero)
        {
            RtlSdrNative.rtlsdr_set_agc_mode(_device, enabled ? 1 : 0);
        }
    }

    public bool SetBiasTee(bool enabled)
    {
        if (_device == IntPtr.Zero || !BiasTeeSupported) return false;
        return RtlSdrNative.TrySetBiasTee(_device, enabled);
    }

    public bool SetClockSource(string source) => false;

    public bool SetDirectSampling(DirectSamplingMode mode)
    {
        if (_device == IntPtr.Zero) return false;
        _directSamplingMode = mode;
        var nativeMode = ResolveDirectSamplingMode(mode, ActualCenterFrequency);
        var ok = RtlSdrNative.TrySetDirectSampling(_device, nativeMode);
        DirectSamplingSupported = ok;
        if (ok)
        {
            RtlSdrNative.rtlsdr_set_center_freq(_device, ActualCenterFrequency);
        }

        return ok;
    }

    private static int ResolveDirectSamplingMode(DirectSamplingMode mode, uint frequencyHz) => mode switch
    {
        DirectSamplingMode.I => 1,
        DirectSamplingMode.Q => 2,
        DirectSamplingMode.Auto => frequencyHz < DirectSamplingThresholdHz ? 2 : 0,
        _ => 0,
    };

    public void Dispose()
    {
        Stop();
        if (_device != IntPtr.Zero)
        {
            try
            {
                RtlSdrNative.rtlsdr_close(_device);
            }
            catch
            {
                // Ignore close failures during shutdown.
            }

            _device = IntPtr.Zero;
        }
    }

    private void RtlReadLoop()
    {
        try
        {
            if (!_running) return;
            var rc = RtlSdrNative.rtlsdr_read_async(_device, _nativeCallback, IntPtr.Zero, 0, 0);
            if (_running)
            {
                _errorCallback?.Invoke(rc != 0
                    ? $"USB transfer failed (error {rc}). Reconnect the dongle."
                    : "The USB stream ended unexpectedly. Reconnect the dongle.");
            }
        }
        catch (Exception ex)
        {
            if (_running)
            {
                _errorCallback?.Invoke($"USB reader error: {ex.Message}");
            }
        }
    }

    private unsafe void OnNativeData(byte* buffer, uint length, IntPtr context)
    {
        if (!_running || length == 0) return;
        _dataCallback?.Invoke((IntPtr)buffer, (int)length);
    }
}
