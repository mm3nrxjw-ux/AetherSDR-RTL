using System.Diagnostics;
using AetherSdr.Core.Dsp;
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
    private bool _gainAuto = true;
    private int _tunerType;
    private bool _r82xxIsBlogV4;
    private int[] _builtInTunerGains = Array.Empty<int>();
    private int[] _customGainTable = Array.Empty<int>();
    private bool _r82xxGainStagesSupported;
    private int _r82xxLnaIndex;
    private int _r82xxMixerIndex;
    private int _r82xxVgaIndex = R82xxGainPolicy.VgaAgcIndex;
    private bool _r82xxDistributionActive;
    private R82xxGainDistribution? _r82xxDistribution;
    private int _usbBufferCount = RtlUsbBufferPolicy.DefaultBufferCount;
    private int _usbBufferSizeKb = RtlUsbBufferPolicy.DefaultBufferSizeKb;
    private bool _tunerFilterBandwidthSupported;
    private TunerFilterBandwidthMode _tunerFilterBandwidth = TunerFilterBandwidthMode.Auto;
    private bool _upconverterEnabled;
    private double _upconverterLoHz = UpconverterPolicy.DefaultLoHz;
    private UpconverterMode _upconverterMode = UpconverterMode.Sum;
    private DirectSamplingMode _directSamplingMode = DirectSamplingMode.Off;
    private const uint DirectSamplingThresholdHz = 24_000_000;
    private static readonly IReadOnlyDictionary<string, string> EmptyStreamArgs = new Dictionary<string, string>();
    private bool _rtlAgcEnabled;
    private bool _rtlAgcTuningSupported;
    private int _rtlAgcThreshold = RtlAgcTuningPolicy.DefaultThreshold;
    private int _rtlAgcAttack = RtlAgcTuningPolicy.DefaultAttack;
    private int _rtlAgcDecay = RtlAgcTuningPolicy.DefaultDecay;

    public RtlSdrReceiver()
    {
        _nativeCallback = OnNativeData;
    }

    public string BackendName => "RTL-SDR";

    public string TunerName { get; private set; } = "RTL-SDR";

    public int[] TunerGainsTenthDb { get; private set; } = Array.Empty<int>();

    public int[] BuiltInTunerGainsTenthDb => _builtInTunerGains;

    public bool R82xxGainStagesSupported => _r82xxGainStagesSupported;

    public int R82xxLnaIndex => _r82xxLnaIndex;

    public int R82xxMixerIndex => _r82xxMixerIndex;

    public int R82xxVgaIndex => _r82xxVgaIndex;

    public bool GainStagesSupported => false;

    public IReadOnlyList<GainStage> GainStages => Array.Empty<GainStage>();

    public bool UsbTransferSupported => true;

    public int UsbBufferCount => _usbBufferCount;

    public int UsbBufferSizeKb => _usbBufferSizeKb;

    public bool TunerFilterBandwidthSupported => _tunerFilterBandwidthSupported;

    public TunerFilterBandwidthMode TunerFilterBandwidth => _tunerFilterBandwidth;

    public bool UpconverterSupported => true;

    public bool UpconverterEnabled => _upconverterEnabled;

    public double UpconverterLoHz => _upconverterLoHz;

    public UpconverterMode UpconverterMode => _upconverterMode;

    public bool BiasTeeSupported { get; private set; }

    public bool RtlAgcSupported => true;

    public bool RtlAgcTuningSupported => _rtlAgcTuningSupported;

    public bool DirectSamplingSupported { get; private set; }

    public bool ClockSourceSupported => false;

    public IReadOnlyList<string> ClockSources => Array.Empty<string>();

    public string ClockSource => "Internal";

    public bool TimeSourceSupported => false;

    public IReadOnlyList<string> TimeSources => Array.Empty<string>();

    public string TimeSource => "Internal";

    public bool AntennaSupported => false;

    public IReadOnlyList<string> Antennas => Array.Empty<string>();

    public string Antenna => string.Empty;

    public IReadOnlyDictionary<string, string> StreamArgs => EmptyStreamArgs;

    public IReadOnlyList<SdrSensor> ReadSensors() => Array.Empty<SdrSensor>();

    public bool GpioSupported => false;

    public IReadOnlyList<string> GpioBanks => Array.Empty<string>();

    public IReadOnlyList<SdrGpioBank> ReadGpioBanks() => Array.Empty<SdrGpioBank>();

    public bool SetGpioDirection(string bank, uint mask) => false;

    public bool WriteGpio(string bank, uint value) => false;

    public uint ActualSampleRate { get; private set; }

    public bool SampleRateFallback { get; private set; }

    public uint ActualCenterFrequency { get; private set; }

    public uint ActualHardwareCenterFrequency { get; private set; }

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
            _r82xxGainStagesSupported = false;
            _r82xxDistributionActive = false;
            _r82xxDistribution = null;
            var tunerType = RtlSdrNative.rtlsdr_get_tuner_type(device);
            _tunerType = tunerType;
            _r82xxIsBlogV4 = tunerType == 6 &&
                RtlSdrNative.TryGetDeviceUsbStrings((uint)options.DeviceIndex, out var usbManufacturer, out var usbProduct) &&
                usbManufacturer.Contains("RTLSDRBlog", StringComparison.OrdinalIgnoreCase) &&
                usbProduct.Contains("Blog V4", StringComparison.OrdinalIgnoreCase);
            TunerName = RtlSdrNative.GetTunerName(tunerType);

            var gainCount = RtlSdrNative.rtlsdr_get_tuner_gains(device, null);
            var gains = gainCount > 0 ? new int[gainCount] : Array.Empty<int>();
            if (gainCount > 0)
            {
                RtlSdrNative.rtlsdr_get_tuner_gains(device, gains);
            }

            _builtInTunerGains = gains;
            _customGainTable = RtlGainTablePolicy.Normalize(options.CustomGainTableTenthDb);
            var effectiveGains = _customGainTable.Length > 0 ? _customGainTable : gains;
            TunerGainsTenthDb = effectiveGains;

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

            _upconverterEnabled = options.UpconverterEnabled;
            _upconverterLoHz = UpconverterPolicy.NormalizeLoHz(options.UpconverterLoHz);
            _upconverterMode = UpconverterPolicy.NormalizeModeForLo(_upconverterLoHz, options.UpconverterMode);
            _directSamplingMode = _upconverterEnabled ? DirectSamplingMode.Off : options.DirectSampling;
            var hardwareCenter = ResolveHardwareFrequency(options.CenterFrequency);
            DirectSamplingSupported = RtlSdrNative.TrySetDirectSampling(
                device,
                ResolveDirectSamplingMode(_directSamplingMode, hardwareCenter));

            rc = RtlSdrNative.rtlsdr_set_center_freq(device, hardwareCenter);
            if (rc != 0)
            {
                throw new InvalidOperationException(
                    $"The tuner could not tune to {hardwareCenter / 1e6:F3} MHz (error {rc}).");
            }

            var actualCenter = RtlSdrNative.rtlsdr_get_center_freq(device);
            ActualHardwareCenterFrequency = actualCenter != 0 ? actualCenter : hardwareCenter;
            ActualCenterFrequency = ResolveVirtualFrequency(ActualHardwareCenterFrequency);

            var requestedGain = options.GainTenthDb;
            if (!options.GainAuto && effectiveGains.Length > 0)
            {
                requestedGain = effectiveGains.OrderBy(g => Math.Abs(g - requestedGain)).First();
            }

            _gainAuto = options.GainAuto;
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

            _rtlAgcEnabled = options.RtlAgc;
            _rtlAgcThreshold = RtlAgcTuningPolicy.NormalizeThreshold(options.RtlAgcThreshold);
            _rtlAgcAttack = RtlAgcTuningPolicy.NormalizeAttack(options.RtlAgcAttack);
            _rtlAgcDecay = RtlAgcTuningPolicy.NormalizeDecay(options.RtlAgcDecay);
            RtlSdrNative.rtlsdr_set_agc_mode(device, options.RtlAgc ? 1 : 0);
            _rtlAgcTuningSupported = ApplyRtlAgcTuning();
            BiasTeeSupported = RtlSdrNative.TrySetBiasTee(device, options.BiasTee);
            _usbBufferCount = RtlUsbBufferPolicy.NormalizeBufferCount(options.UsbBufferCount);
            _usbBufferSizeKb = RtlUsbBufferPolicy.NormalizeBufferSizeKb(options.UsbBufferSizeKb);
            _tunerFilterBandwidth = TunerFilterBandwidthPolicy.Normalize(options.TunerFilterBandwidth);
            _tunerFilterBandwidthSupported = TunerFilterBandwidthPolicy.SupportsTunerFilterBandwidth(tunerType);
            if (_tunerFilterBandwidthSupported && !ApplyTunerFilterBandwidth())
            {
                _tunerFilterBandwidthSupported = false;
            }

            _r82xxGainStagesSupported = R82xxGainPolicy.IsSupportedTuner(tunerType);
            if (_r82xxGainStagesSupported)
            {
                if (!options.GainAuto)
                {
                    var indices = R82xxGainPolicy.RfIndicesForGain(requestedGain);
                    _r82xxLnaIndex = indices.LnaIndex;
                    _r82xxMixerIndex = indices.MixerIndex;
                    _r82xxVgaIndex = 8;
                    _actualGainTenthDb = _customGainTable.Length > 0
                        ? requestedGain
                        : R82xxGainPolicy.TotalRfGainTenthDb(_r82xxLnaIndex, _r82xxMixerIndex);
                    if (options.R82xxGainDistribution is R82xxGainDistribution savedDistribution &&
                        ApplyR82xxDistributionInternal(savedDistribution))
                    {
                        _r82xxDistribution = R82xxGainPolicy.Normalize(savedDistribution);
                        _r82xxDistributionActive = true;
                        _actualGainTenthDb = R82xxGainPolicy.TotalRfGainTenthDb(_r82xxLnaIndex, _r82xxMixerIndex);
                    }
                }
                else
                {
                    _r82xxLnaIndex = 0;
                    _r82xxMixerIndex = 0;
                    _r82xxVgaIndex = 11;
                }
            }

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
        var hardware = ResolveHardwareFrequency(frequencyHz);
        var rc = RtlSdrNative.rtlsdr_set_center_freq(_device, hardware);
        if (rc == 0)
        {
            var readBack = RtlSdrNative.rtlsdr_get_center_freq(_device);
            ActualHardwareCenterFrequency = readBack != 0 ? readBack : hardware;
            ActualCenterFrequency = ResolveVirtualFrequency(ActualHardwareCenterFrequency);
            if (_directSamplingMode == DirectSamplingMode.Auto)
            {
                var nativeMode = ResolveDirectSamplingMode(_directSamplingMode, ActualHardwareCenterFrequency);
                if (RtlSdrNative.TrySetDirectSampling(_device, nativeMode))
                {
                    DirectSamplingSupported = true;
                    RtlSdrNative.rtlsdr_set_center_freq(_device, ActualHardwareCenterFrequency);
                }
            }

            ReapplyR82xxDistribution();
        }
    }

    private uint ResolveHardwareFrequency(uint virtualFrequencyHz)
    {
        if (!_upconverterEnabled) return virtualFrequencyHz;
        return UpconverterPolicy.ClampHardwareFrequencyHz(
            UpconverterPolicy.ToHardwareFrequencyHz(virtualFrequencyHz, _upconverterLoHz, _upconverterMode));
    }

    private uint ResolveVirtualFrequency(uint hardwareFrequencyHz)
    {
        if (!_upconverterEnabled) return hardwareFrequencyHz;
        var virtualHz = UpconverterPolicy.FromHardwareFrequencyHz(hardwareFrequencyHz, _upconverterLoHz, _upconverterMode);
        return (uint)Math.Round(Math.Max(0.0, virtualHz));
    }

    public void SetSampleRate(uint rate)
    {
        if (_device == IntPtr.Zero) return;
        var rc = RtlSdrNative.rtlsdr_set_sample_rate(_device, rate);
        if (rc == 0)
        {
            var readBack = RtlSdrNative.rtlsdr_get_sample_rate(_device);
            ActualSampleRate = readBack != 0 ? readBack : rate;
            ReapplyR82xxDistribution();
        }
    }

    public void SetGain(bool auto, int gainTenthDb)
    {
        if (_device == IntPtr.Zero) return;
        _gainAuto = auto;
        RtlSdrNative.rtlsdr_set_tuner_gain_mode(_device, auto ? 0 : 1);
        _r82xxDistributionActive = false;
        _r82xxDistribution = null;
        if (!auto)
        {
            RtlSdrNative.rtlsdr_set_tuner_gain(_device, gainTenthDb);
            if (_r82xxGainStagesSupported)
            {
                var indices = R82xxGainPolicy.RfIndicesForGain(gainTenthDb);
                _r82xxLnaIndex = indices.LnaIndex;
                _r82xxMixerIndex = indices.MixerIndex;
                _r82xxVgaIndex = 8;
                _actualGainTenthDb = _customGainTable.Length > 0
                    ? gainTenthDb
                    : R82xxGainPolicy.TotalRfGainTenthDb(_r82xxLnaIndex, _r82xxMixerIndex);
            }
            else
            {
                _actualGainTenthDb = RtlSdrNative.rtlsdr_get_tuner_gain(_device);
            }
        }
        else
        {
            _actualGainTenthDb = gainTenthDb;
            if (_r82xxGainStagesSupported)
            {
                _r82xxLnaIndex = 0;
                _r82xxMixerIndex = 0;
                _r82xxVgaIndex = 11;
            }
        }
    }

    public bool SetGainTable(IReadOnlyList<int>? customGainTable)
    {
        _customGainTable = RtlGainTablePolicy.Normalize(customGainTable);
        TunerGainsTenthDb = _customGainTable.Length > 0 ? _customGainTable : _builtInTunerGains;
        return true;
    }

    public bool SetGainStage(string name, int tenthDb) => false;

    public bool SetR82xxGainStage(string name, int index)
    {
        if (_device == IntPtr.Zero || _gainAuto || !_r82xxGainStagesSupported) return false;
        if (!R82xxGainPolicy.IsKnownStage(name)) return false;
        var normalizedName = R82xxGainPolicy.NormalizeStageName(name);
        var current = _r82xxDistributionActive && _r82xxDistribution.HasValue
            ? R82xxGainPolicy.Normalize(_r82xxDistribution.Value)
            : new R82xxGainDistribution(_r82xxLnaIndex, _r82xxMixerIndex, _r82xxVgaIndex);
        var target = R82xxGainPolicy.WithStageIndex(current, normalizedName, index);
        if (!ApplyR82xxDistributionInternal(target)) return false;
        _r82xxDistribution = target;
        _r82xxDistributionActive = true;
        _actualGainTenthDb = R82xxGainPolicy.TotalRfGainTenthDb(_r82xxLnaIndex, _r82xxMixerIndex);
        return true;
    }

    public bool SetR82xxGainDistribution(int lnaIndex, int mixerIndex, int vgaIndex)
    {
        if (_device == IntPtr.Zero || _gainAuto || !_r82xxGainStagesSupported) return false;
        var target = R82xxGainPolicy.Normalize(new R82xxGainDistribution(lnaIndex, mixerIndex, vgaIndex));
        if (!ApplyR82xxDistributionInternal(target)) return false;
        _r82xxDistribution = target;
        _r82xxDistributionActive = true;
        _actualGainTenthDb = R82xxGainPolicy.TotalRfGainTenthDb(_r82xxLnaIndex, _r82xxMixerIndex);
        return true;
    }

    private bool ApplyR82xxDistributionInternal(R82xxGainDistribution distribution)
    {
        if (_device == IntPtr.Zero || !_r82xxGainStagesSupported) return false;
        var target = R82xxGainPolicy.Normalize(distribution);
        var (r5Base, r7Base, r12Base) = BuildR82xxBaseRegisters();
        var r5 = R82xxGainPolicy.MergeLnaRegister(r5Base, target.LnaIndex);
        var r7 = R82xxGainPolicy.MergeMixerRegister(r7Base, target.MixerIndex);
        var r12 = R82xxGainPolicy.MergeVgaRegister(r12Base, target.VgaIndex);
        var address = R82xxGainPolicy.I2cAddressForTuner(_tunerType);
        if (!RtlSdrNative.TryWriteI2cRegisters(
                _device,
                address,
                new[]
                {
                    ((byte)0x05, r5),
                    ((byte)0x07, r7),
                    ((byte)0x0C, r12),
                }))
        {
            return false;
        }

        _r82xxLnaIndex = target.LnaIndex;
        _r82xxMixerIndex = target.MixerIndex;
        _r82xxVgaIndex = target.VgaIndex;
        return true;
    }

    private (byte R5, byte R7, byte R12) BuildR82xxBaseRegisters()
    {
        var r5Base = (byte)0x80;
        if (_tunerType == 6)
        {
            var hardwareFrequency = ActualHardwareCenterFrequency != 0
                ? ActualHardwareCenterFrequency
                : ResolveHardwareFrequency(ActualCenterFrequency);
            if (_r82xxIsBlogV4)
            {
                var inputBits = hardwareFrequency <= 28_800_000
                    ? 0x60
                    : hardwareFrequency < 250_000_000
                        ? 0x40
                        : 0x00;
                r5Base |= (byte)inputBits;
            }
            else
            {
                r5Base |= hardwareFrequency > 345_000_000 ? (byte)0x00 : (byte)0x60;
            }
        }

        return (r5Base, 0x60, 0xE0);
    }

    private void ReapplyR82xxDistribution()
    {
        if (!_r82xxDistributionActive || _gainAuto || _r82xxDistribution == null ||
            !_r82xxGainStagesSupported || _device == IntPtr.Zero)
        {
            return;
        }

        if (ApplyR82xxDistributionInternal(_r82xxDistribution.Value))
        {
            _actualGainTenthDb = R82xxGainPolicy.TotalRfGainTenthDb(_r82xxLnaIndex, _r82xxMixerIndex);
        }
    }

    public bool SetTunerFilterBandwidth(TunerFilterBandwidthMode mode)
    {
        if (_device == IntPtr.Zero || !_tunerFilterBandwidthSupported) return false;
        var normalized = TunerFilterBandwidthPolicy.Normalize(mode);
        var previous = _tunerFilterBandwidth;
        _tunerFilterBandwidth = normalized;
        if (ApplyTunerFilterBandwidth()) return true;
        _tunerFilterBandwidth = previous;
        return false;
    }

    private bool ApplyTunerFilterBandwidth()
    {
        if (_device == IntPtr.Zero) return false;
        try
        {
            var applied = RtlSdrNative.rtlsdr_set_tuner_bandwidth(
                _device,
                TunerFilterBandwidthPolicy.ResolveHz(_tunerFilterBandwidth)) == 0;
            if (applied) ReapplyR82xxDistribution();
            return applied;
        }
        catch (EntryPointNotFoundException)
        {
            _tunerFilterBandwidthSupported = false;
            return false;
        }
    }

    public bool SetUpconverter(bool enabled, double loHz, UpconverterMode mode = UpconverterMode.Sum)
    {
        _upconverterEnabled = enabled;
        _upconverterLoHz = UpconverterPolicy.NormalizeLoHz(loHz);
        _upconverterMode = UpconverterPolicy.NormalizeModeForLo(_upconverterLoHz, mode);
        if (!enabled) return true;

        _directSamplingMode = DirectSamplingMode.Off;
        if (_device != IntPtr.Zero)
        {
            DirectSamplingSupported = RtlSdrNative.TrySetDirectSampling(_device, 0);
        }

        return true;
    }

    public void SetPpm(int ppm)
    {
        if (_device == IntPtr.Zero) return;
        RtlSdrNative.rtlsdr_set_freq_correction(_device, ppm);
        var hardware = ActualHardwareCenterFrequency != 0 ? ActualHardwareCenterFrequency : ResolveHardwareFrequency(ActualCenterFrequency);
        RtlSdrNative.rtlsdr_set_center_freq(_device, hardware);
        var readBack = RtlSdrNative.rtlsdr_get_center_freq(_device);
        if (readBack != 0)
        {
            ActualHardwareCenterFrequency = readBack;
            ActualCenterFrequency = ResolveVirtualFrequency(readBack);
        }

        ReapplyR82xxDistribution();
    }

    public void SetRtlAgc(bool enabled)
    {
        if (_device == IntPtr.Zero) return;
        _rtlAgcEnabled = enabled;
        RtlSdrNative.rtlsdr_set_agc_mode(_device, enabled ? 1 : 0);
        ApplyRtlAgcTuning();
    }

    public void SetRtlAgcTuning(int threshold, int attack, int decay)
    {
        _rtlAgcThreshold = RtlAgcTuningPolicy.NormalizeThreshold(threshold);
        _rtlAgcAttack = RtlAgcTuningPolicy.NormalizeAttack(attack);
        _rtlAgcDecay = RtlAgcTuningPolicy.NormalizeDecay(decay);
        if (_device != IntPtr.Zero)
        {
            ApplyRtlAgcTuning();
        }
    }

    public bool SetTimeSource(string source) => false;

    public bool SetAntenna(string antenna) => false;

    private bool ApplyRtlAgcTuning()
    {
        if (_device == IntPtr.Zero) return false;
        try
        {
            var control = RtlAgcTuningPolicy.EncodeAgcControl(_rtlAgcAttack, _rtlAgcEnabled);
            if (RtlSdrNative.rtlsdr_demod_write_reg(_device, 1, 0x04, control, 1) != 0) return false;
            if (!_rtlAgcEnabled) return true;

            var reg05 = RtlSdrNative.rtlsdr_demod_read_reg(_device, 1, 0x05, 1);
            var merged05 = RtlAgcTuningPolicy.MergeHighBit((byte)reg05, _rtlAgcAttack);
            if (RtlSdrNative.rtlsdr_demod_write_reg(_device, 1, 0x05, merged05, 1) != 0) return false;

            var reg06 = RtlSdrNative.rtlsdr_demod_read_reg(_device, 1, 0x06, 1);
            var merged06 = RtlAgcTuningPolicy.MergeVtop1((byte)reg06, _rtlAgcThreshold);
            if (RtlSdrNative.rtlsdr_demod_write_reg(_device, 1, 0x06, merged06, 1) != 0) return false;

            var regC7 = RtlSdrNative.rtlsdr_demod_read_reg(_device, 1, 0xC7, 1);
            var mergedC7 = RtlAgcTuningPolicy.MergeLoopGain1((byte)regC7, _rtlAgcDecay);
            if (RtlSdrNative.rtlsdr_demod_write_reg(_device, 1, 0xC7, mergedC7, 1) != 0) return false;
            return true;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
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
        if (_device == IntPtr.Zero || _upconverterEnabled) return false;
        _directSamplingMode = mode;
        var hardware = ActualHardwareCenterFrequency != 0 ? ActualHardwareCenterFrequency : ResolveHardwareFrequency(ActualCenterFrequency);
        var nativeMode = ResolveDirectSamplingMode(mode, hardware);
        var ok = RtlSdrNative.TrySetDirectSampling(_device, nativeMode);
        DirectSamplingSupported = ok;
        if (ok)
        {
            RtlSdrNative.rtlsdr_set_center_freq(_device, hardware);
            ReapplyR82xxDistribution();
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
            var rc = RtlSdrNative.rtlsdr_read_async(
                _device,
                _nativeCallback,
                IntPtr.Zero,
                (uint)_usbBufferCount,
                RtlUsbBufferPolicy.ToBufferLengthBytes(_usbBufferSizeKb));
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
