using System.Diagnostics;
using System.Runtime.InteropServices;
using AetherSdr.Core.Native;

namespace AetherSdr.Core.Receivers;

public sealed class SoapySdrReceiver : ISdrReceiver
{
    private const int RxDirection = 0;
    private const int ReadSamples = 8192;

    private readonly string _driverKey;
    private readonly string _modelName;
    private IntPtr _device;
    private IntPtr _stream;
    private IntPtr _bufferPtr;
    private IntPtr _buffsPtr;
    private Thread? _readThread;
    private volatile bool _running;
    private Action<IntPtr, int>? _dataCallback;
    private Action<string>? _errorCallback;
    private string _streamFormat = "CS8";
    private int _bytesPerSample = 2;
    private int _actualGainTenthDb;

    public SoapySdrReceiver(string driverKey, string modelName)
    {
        _driverKey = driverKey;
        _modelName = modelName;
    }

    public string BackendName => "SoapySDR";

    public string TunerName { get; private set; } = "SoapySDR";

    public int[] TunerGainsTenthDb { get; private set; } = Array.Empty<int>();

    public bool BiasTeeSupported { get; private set; }

    public bool RtlAgcSupported { get; private set; }

    public bool DirectSamplingSupported => false;

    public bool ClockSourceSupported { get; private set; }

    public IReadOnlyList<string> ClockSources { get; private set; } = Array.Empty<string>();

    public string ClockSource { get; private set; } = "Internal";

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
        Exception? lastError = null;
        while (true)
        {
            attempts++;
            try
            {
                _device = SoapySdrNative.OpenDevice(options.DeviceIndex);
                if (_device != IntPtr.Zero) break;
            }
            catch (Exception ex)
            {
                lastError = ex;
            }

            if (!DeviceOpenPolicy.ShouldRetry(attempts, retries, stopwatch.ElapsedMilliseconds, timeoutMs))
            {
                throw new InvalidOperationException(
                    $"SoapySDR could not open device {options.DeviceIndex} after {attempts} attempt{(attempts == 1 ? string.Empty : "s")} in {stopwatch.Elapsed.TotalSeconds:0.0} s. Check that the vendor module is installed and the device is not in use.",
                    lastError);
            }

            var delay = DeviceOpenPolicy.GetRetryDelayMs(stopwatch.ElapsedMilliseconds, timeoutMs);
            if (delay > 0) Thread.Sleep(delay);
        }

        try
        {
            TunerName = string.IsNullOrWhiteSpace(options.ModelName) ? "SoapySDR" : options.ModelName;

            ClockSources = SoapySdrNative.GetClockSources(_device);
            ClockSourceSupported = ClockSources.Count > 0;
            var currentClock = SoapySdrNative.GetClockSource(_device);
            var resolvedClock = ClockSourcePolicy.Resolve(ClockSources, options.ClockSource, currentClock);
            if (ClockSourceSupported &&
                !string.IsNullOrWhiteSpace(resolvedClock) &&
                !resolvedClock.Equals(currentClock, StringComparison.OrdinalIgnoreCase) &&
                SoapySdrNative.SetClockSource(_device, resolvedClock) == 0)
            {
                currentClock = SoapySdrNative.GetClockSource(_device);
            }

            ClockSource = string.IsNullOrWhiteSpace(currentClock) ? resolvedClock : currentClock;

            var appliedRate = options.SampleRate;
            var rc = SoapySdrNative.SoapySDRDevice_setSampleRate(_device, RxDirection, appliedRate);
            if (rc != 0)
            {
                appliedRate = SampleRatePolicy.NearestPreset(options.SampleRate);
                rc = SoapySdrNative.SoapySDRDevice_setSampleRate(_device, RxDirection, appliedRate);
                if (rc != 0)
                {
                    throw new InvalidOperationException(
                        $"The {TunerName} rejected the {options.SampleRate / 1_000_000.0:F3} MS/s sample rate and the {appliedRate / 1_000_000.0:F3} MS/s fallback (SoapySDR error {rc}).");
                }

                SampleRateFallback = true;
            }

            var actualRate = SoapySdrNative.SoapySDRDevice_getSampleRate(_device, RxDirection);
            ActualSampleRate = actualRate > 0 ? (uint)Math.Round(actualRate) : appliedRate;

            rc = SoapySdrNative.SoapySDRDevice_setFrequency(_device, RxDirection, 0, options.CenterFrequency, IntPtr.Zero);
            if (rc != 0)
            {
                throw new InvalidOperationException(
                    $"The {TunerName} could not tune to {options.CenterFrequency / 1e6:F3} MHz (SoapySDR error {rc}).");
            }

            var actualCenter = SoapySdrNative.SoapySDRDevice_getFrequency(_device, RxDirection, 0);
            ActualCenterFrequency = actualCenter > 0 ? (uint)Math.Round(actualCenter) : options.CenterFrequency;

            TunerGainsTenthDb = BuildGainSteps(SoapySdrNative.SoapySDRDevice_getGainRange(_device, RxDirection, 0));
            var requestedGain = options.GainTenthDb;
            if (!options.GainAuto && TunerGainsTenthDb.Length > 0)
            {
                requestedGain = TunerGainsTenthDb.OrderBy(g => Math.Abs(g - requestedGain)).First();
            }

            SoapySdrNative.SoapySDRDevice_setGainMode(_device, RxDirection, 0, options.GainAuto ? (byte)1 : (byte)0);
            if (!options.GainAuto)
            {
                rc = SoapySdrNative.SoapySDRDevice_setGain(_device, RxDirection, 0, requestedGain / 10.0);
                if (rc != 0)
                {
                    throw new InvalidOperationException(
                        $"The {TunerName} rejected the {requestedGain / 10.0:F1} dB gain setting (SoapySDR error {rc}).");
                }
            }

            var actualGain = SoapySdrNative.SoapySDRDevice_getGain(_device, RxDirection, 0);
            _actualGainTenthDb = double.IsFinite(actualGain) && actualGain > 0
                ? (int)Math.Round(actualGain * 10.0)
                : requestedGain;

            try
            {
                SoapySdrNative.SoapySDRDevice_setFrequencyCorrection(_device, RxDirection, 0, options.Ppm);
            }
            catch (EntryPointNotFoundException)
            {
                // Older SoapySDR builds may not expose frequency correction.
            }

            BiasTeeSupported = TryWriteBiasTee(options.BiasTee);
            RtlAgcSupported = _driverKey.Equals("rtlsdr", StringComparison.OrdinalIgnoreCase);
            if (RtlAgcSupported)
            {
                TryWriteSetting("rtlagc", options.RtlAgc ? "true" : "false");
            }
        }
        catch
        {
            SoapySdrNative.SoapySDRDevice_unmake(_device);
            _device = IntPtr.Zero;
            throw;
        }
    }

    public void Start(Action<IntPtr, int> dataCallback, Action<string> errorCallback)
    {
        if (_device == IntPtr.Zero) throw new InvalidOperationException("The SoapySDR receiver is not open.");
        _dataCallback = dataCallback;
        _errorCallback = errorCallback;

        var channels = Marshal.AllocHGlobal(IntPtr.Size);
        try
        {
            Marshal.WriteIntPtr(channels, IntPtr.Zero);
            foreach (var format in new[] { "CS8", "CS16", "CF32" })
            {
                var stream = SoapySdrNative.SoapySDRDevice_setupStream(_device, RxDirection, format, channels, 1, IntPtr.Zero);
                if (stream == IntPtr.Zero) continue;
                _stream = stream;
                _streamFormat = format;
                _bytesPerSample = format switch
                {
                    "CS8" => 2,
                    "CS16" => 4,
                    _ => 8,
                };
                break;
            }
        }
        finally
        {
            Marshal.FreeHGlobal(channels);
        }

        if (_stream == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                $"The {TunerName} could not create a receive stream. Check that the SoapySDR vendor module supports CS8, CS16, or CF32 streams.");
        }

        var rc = SoapySdrNative.SoapySDRDevice_activateStream(_device, _stream, 0, 0, 0);
        if (rc != 0)
        {
            SoapySdrNative.SoapySDRDevice_closeStream(_device, _stream);
            _stream = IntPtr.Zero;
            throw new InvalidOperationException($"The {TunerName} could not start streaming (SoapySDR error {rc}).");
        }

        _bufferPtr = Marshal.AllocHGlobal(ReadSamples * _bytesPerSample);
        _buffsPtr = Marshal.AllocHGlobal(IntPtr.Size);
        Marshal.WriteIntPtr(_buffsPtr, _bufferPtr);

        _running = true;
        _readThread = new Thread(ReadLoop) { IsBackground = true, Name = "AetherSDR SoapySDR" };
        _readThread.Start();
    }

    public void Stop()
    {
        _running = false;
        var thread = _readThread;
        _readThread = null;
        if (thread != null && thread != Thread.CurrentThread)
        {
            thread.Join(1000);
        }

        if (_stream != IntPtr.Zero && _device != IntPtr.Zero)
        {
            try
            {
                SoapySdrNative.SoapySDRDevice_deactivateStream(_device, _stream, 0, 0);
                SoapySdrNative.SoapySDRDevice_closeStream(_device, _stream);
            }
            catch
            {
                // Ignore stream shutdown failures.
            }

            _stream = IntPtr.Zero;
        }

        if (_bufferPtr != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(_bufferPtr);
            _bufferPtr = IntPtr.Zero;
        }

        if (_buffsPtr != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(_buffsPtr);
            _buffsPtr = IntPtr.Zero;
        }
    }

    public void SetCenterFrequency(uint frequencyHz)
    {
        if (_device == IntPtr.Zero) return;
        var rc = SoapySdrNative.SoapySDRDevice_setFrequency(_device, RxDirection, 0, frequencyHz, IntPtr.Zero);
        if (rc == 0)
        {
            var readBack = SoapySdrNative.SoapySDRDevice_getFrequency(_device, RxDirection, 0);
            ActualCenterFrequency = readBack > 0 ? (uint)Math.Round(readBack) : frequencyHz;
        }
    }

    public void SetSampleRate(uint rate)
    {
        if (_device == IntPtr.Zero) return;
        var rc = SoapySdrNative.SoapySDRDevice_setSampleRate(_device, RxDirection, rate);
        if (rc == 0)
        {
            var readBack = SoapySdrNative.SoapySDRDevice_getSampleRate(_device, RxDirection);
            ActualSampleRate = readBack > 0 ? (uint)Math.Round(readBack) : rate;
        }
    }

    public void SetGain(bool auto, int gainTenthDb)
    {
        if (_device == IntPtr.Zero) return;
        SoapySdrNative.SoapySDRDevice_setGainMode(_device, RxDirection, 0, auto ? (byte)1 : (byte)0);
        if (!auto)
        {
            SoapySdrNative.SoapySDRDevice_setGain(_device, RxDirection, 0, gainTenthDb / 10.0);
        }

        var actualGain = SoapySdrNative.SoapySDRDevice_getGain(_device, RxDirection, 0);
        _actualGainTenthDb = double.IsFinite(actualGain) && actualGain > 0
            ? (int)Math.Round(actualGain * 10.0)
            : gainTenthDb;
    }

    public void SetPpm(int ppm)
    {
        if (_device == IntPtr.Zero) return;
        try
        {
            SoapySdrNative.SoapySDRDevice_setFrequencyCorrection(_device, RxDirection, 0, ppm);
        }
        catch (EntryPointNotFoundException)
        {
            // Older SoapySDR builds may not expose frequency correction.
        }
    }

    public void SetRtlAgc(bool enabled)
    {
        if (_device == IntPtr.Zero || !RtlAgcSupported) return;
        TryWriteSetting("rtlagc", enabled ? "true" : "false");
    }

    public bool SetBiasTee(bool enabled)
    {
        if (_device == IntPtr.Zero || !BiasTeeSupported) return false;
        return TryWriteBiasTee(enabled);
    }

    public bool SetDirectSampling(DirectSamplingMode mode) => false;

    public bool SetClockSource(string source)
    {
        if (_device == IntPtr.Zero || string.IsNullOrWhiteSpace(source)) return false;
        if (SoapySdrNative.SetClockSource(_device, source) != 0) return false;
        var actual = SoapySdrNative.GetClockSource(_device);
        ClockSource = string.IsNullOrWhiteSpace(actual) ? source : actual;
        return true;
    }

    public void Dispose()
    {
        Stop();
        if (_device != IntPtr.Zero)
        {
            try
            {
                SoapySdrNative.SoapySDRDevice_unmake(_device);
            }
            catch
            {
                // Ignore close failures during shutdown.
            }

            _device = IntPtr.Zero;
        }
    }

    private void ReadLoop()
    {
        var output = new byte[ReadSamples * 2];
        var outputHandle = GCHandle.Alloc(output, GCHandleType.Pinned);
        var outputPtr = outputHandle.AddrOfPinnedObject();
        var consecutiveErrors = 0;
        try
        {
            while (_running)
            {
                var samples = SoapySdrNative.SoapySDRDevice_readStream(
                    _device,
                    _stream,
                    _buffsPtr,
                    ReadSamples,
                    out _,
                    out _,
                    100_000);
                if (samples > 0)
                {
                    consecutiveErrors = 0;
                    var count = samples * 2;
                    if (_streamFormat == "CS8")
                    {
                        var raw = new byte[count];
                        Marshal.Copy(_bufferPtr, raw, 0, count);
                        for (var i = 0; i < count; i++)
                        {
                            output[i] = (byte)((sbyte)raw[i] + 128);
                        }
                    }
                    else if (_streamFormat == "CS16")
                    {
                        var raw = new short[count];
                        Marshal.Copy(_bufferPtr, raw, 0, count);
                        for (var i = 0; i < count; i++)
                        {
                            output[i] = (byte)Math.Clamp((raw[i] >> 8) + 128, 0, 255);
                        }
                    }
                    else
                    {
                        var raw = new float[count];
                        Marshal.Copy(_bufferPtr, raw, 0, count);
                        for (var i = 0; i < count; i++)
                        {
                            output[i] = (byte)Math.Clamp((int)Math.Round(raw[i] * 127.5 + 127.5), 0, 255);
                        }
                    }

                    _dataCallback?.Invoke(outputPtr, count);
                }
                else if (samples < 0)
                {
                    consecutiveErrors++;
                    if (consecutiveErrors > 100)
                    {
                        if (_running)
                        {
                            _errorCallback?.Invoke($"The {TunerName} stream stopped (SoapySDR error {samples}).");
                        }

                        break;
                    }

                    Thread.Sleep(1);
                }
            }
        }
        catch (Exception ex)
        {
            if (_running)
            {
                _errorCallback?.Invoke($"SoapySDR reader error: {ex.Message}");
            }
        }
        finally
        {
            outputHandle.Free();
        }
    }

    private bool TryWriteBiasTee(bool enabled)
    {
        var value = enabled ? "true" : "false";
        foreach (var key in new[] { "biastee", "bias_t", "bias_tee" })
        {
            if (TryWriteSetting(key, value)) return true;
        }

        return false;
    }

    private bool TryWriteSetting(string key, string value)
    {
        try
        {
            return SoapySdrNative.SoapySDRDevice_writeSetting(_device, key, value) == 0;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    private static int[] BuildGainSteps(SoapySdrNative.SoapySDRRange range)
    {
        if (!double.IsFinite(range.minimum) || !double.IsFinite(range.maximum) || range.maximum < range.minimum)
        {
            return Array.Empty<int>();
        }

        if (Math.Abs(range.maximum - range.minimum) < 1e-6)
        {
            return new[] { (int)Math.Round(range.minimum * 10.0) };
        }

        var step = range.step > 1e-6 ? range.step : (range.maximum - range.minimum) / 10.0;
        var steps = new List<int>();
        for (var gain = range.minimum; gain <= range.maximum + 1e-6 && steps.Count < 128; gain += step)
        {
            steps.Add((int)Math.Round(gain * 10.0));
        }

        if (steps.Count == 0)
        {
            steps.Add((int)Math.Round(range.minimum * 10.0));
        }

        return steps.ToArray();
    }
}
