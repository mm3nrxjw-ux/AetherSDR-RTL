using AetherSdr.Core.Dsp;
using AetherSdr.Core.Engine;
using AetherSdr.Core.Logging;
using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Settings;

public enum AppTheme
{
    Dark,
    Light,
    HighContrast,
}

public enum AppAccent
{
    Cyan,
    Blue,
    Purple,
    Pink,
    Red,
    Orange,
    Yellow,
    Green,
}

public enum WheelBehavior
{
    SelectedStep,
    Step1kHz,
    Step5kHz,
    Step12_5kHz,
    Step25kHz,
    Step100kHz,
    Step1MHz,
    Zoom,
}

public enum DpiAwarenessMode
{
    PerMonitorV2,
    PerMonitor,
    System,
    Unaware,
}

public enum ScanMode
{
    Stop,
    Pause,
    Loop,
}

public sealed class AppSettings
{
    public int Version { get; set; } = 1;
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public AppAccent AccentColor { get; set; } = AppAccent.Cyan;
    public LogLevel LogLevel { get; set; } = LogPolicy.DefaultLevel;
    public int LogRotationSizeMb { get; set; } = LogPolicy.DefaultRotationSizeMb;
    public int LogMaxFiles { get; set; } = LogPolicy.DefaultMaxFiles;
    public WheelBehavior WheelMode { get; set; } = WheelBehavior.SelectedStep;
    public DpiAwarenessMode DpiAwareness { get; set; } = DpiAwarenessMode.PerMonitorV2;
    public int FontScalePercent { get; set; } = 100;
    public bool ShowFrequencyPanel { get; set; } = true;
    public bool ShowDemodulationPanel { get; set; } = true;
    public bool ShowNoiseReductionPanel { get; set; } = true;
    public bool ShowCompressorPanel { get; set; } = true;
    public bool ShowAudioPanel { get; set; } = true;
    public bool ShowHardwarePanel { get; set; } = true;
    public bool ShowBandPresetsPanel { get; set; } = true;
    public bool ShowBandScannerPanel { get; set; } = true;
    public bool ShowDisplayControlsPanel { get; set; } = true;
    public bool ShowStatusReceiver { get; set; } = true;
    public bool ShowStatusSampleRate { get; set; } = true;
    public bool ShowStatusTuner { get; set; } = true;
    public bool ShowStatusFft { get; set; } = true;
    public bool ShowStatusHint { get; set; } = true;
    public bool ShowStatusAudio { get; set; } = true;
    public bool ShowStatusBuffer { get; set; } = true;
    public string ShortcutStepUp { get; set; } = "Up";
    public string ShortcutStepDown { get; set; } = "Down";
    public string ShortcutStepPageUp { get; set; } = "PageUp";
    public string ShortcutStepPageDown { get; set; } = "PageDown";
    public string ShortcutToggleRecord { get; set; } = "Ctrl+R";
    public string ShortcutToggleMute { get; set; } = "Ctrl+M";
    public string ShortcutZoomIn { get; set; } = "Ctrl++";
    public string ShortcutZoomOut { get; set; } = "Ctrl+-";
    public string ShortcutResetZoom { get; set; } = "Ctrl+0";
    public string ShortcutRefreshDevices { get; set; } = "F5";
    public string ShortcutToggleFullScreen { get; set; } = "F11";
    public string ShortcutToggleMiniMode { get; set; } = "Ctrl+Shift+M";
    public string ShortcutToggleAlwaysOnTop { get; set; } = "Ctrl+Shift+T";
    public string ShortcutMinimizeToTray { get; set; } = "Ctrl+Shift+W";
    public string ShortcutShowAbout { get; set; } = "Ctrl+F1";
    public string ShortcutShowProfiles { get; set; } = "Ctrl+P";
    public string ShortcutShowScheduledActions { get; set; } = "Ctrl+Shift+A";
    public string ShortcutScanTones { get; set; } = "Ctrl+T";
    public string ShortcutCycleSquelchMode { get; set; } = "Ctrl+Q";
    public string ShortcutSetMarkerA { get; set; } = "Ctrl+Shift+1";
    public string ShortcutSetMarkerB { get; set; } = "Ctrl+Shift+2";
    public string ShortcutClearMarkers { get; set; } = "Ctrl+Shift+3";
    public int SelectedDeviceIndex { get; set; }
    public string PinnedDeviceSerial { get; set; } = string.Empty;
    public string? SelectedAudioDeviceId { get; set; }
    public uint SelectedSampleRate { get; set; } = 2_048_000;
    public uint CustomSampleRateHz { get; set; } = 2_000_000;
    public double VfoFrequencyHz { get; set; } = 99_500_000;
    public double BandwidthHz { get; set; } = 200_000;
    public DemodMode Mode { get; set; } = DemodMode.WFM;
    public double SquelchDb { get; set; } = -100;
    public double Volume { get; set; } = 0.7;
    public bool Muted { get; set; }
    public bool AudioExclusiveMode { get; set; }
    public int AudioLatencyMs { get; set; } = AudioOutputPolicy.SharedLatencyMs;
    public int AudioJitterBufferMs { get; set; } = AudioOutputPolicy.SharedBufferMs;
    public int AudioOutputSampleRate { get; set; } = AudioOutputPolicy.DefaultSampleRateHz;
    public AudioChannelMode AudioChannelMode { get; set; } = AudioChannelMode.Stereo;
    public AudioChannelMapping AudioChannelMapping { get; set; } = AudioChannelMapping.Stereo;
    public RecordingFormat RecordFormat { get; set; } = RecordingFormat.Wav;
    public bool RecordScheduleEnabled { get; set; }
    public string RecordScheduleStart { get; set; } = RecordSchedulePolicy.DefaultStartText;
    public string RecordScheduleStop { get; set; } = RecordSchedulePolicy.DefaultStopText;
    public RecordingSplitMode RecordSplitMode { get; set; } = RecordingSplitMode.None;
    public int RecordSplitDurationSeconds { get; set; } = RecordingSplitPolicy.DefaultDurationSeconds;
    public int RecordSplitSizeMb { get; set; } = RecordingSplitPolicy.DefaultSizeMb;
    public int Ppm { get; set; }
    public int PpmHfOffset { get; set; }
    public int PpmVhfOffset { get; set; }
    public int PpmUhfOffset { get; set; }
    public string FrequencyCalibrationTable { get; set; } = string.Empty;
    public DspThreadPriority DspThreadPriority { get; set; } = DspThreadPriority.Normal;
    public int DspThreadAffinityCore { get; set; } = -1;
    public bool WatchdogEnabled { get; set; } = true;
    public int WatchdogStallSeconds { get; set; } = 5;
    public bool GainAuto { get; set; } = true;
    public int GainTenthDb { get; set; } = 300;
    public string GainStageTable { get; set; } = string.Empty;
    public string RtlGainDistribution { get; set; } = string.Empty;
    public string RtlGainTable { get; set; } = string.Empty;
    public bool RtlAgc { get; set; }
    public int RtlAgcThreshold { get; set; } = RtlAgcTuningPolicy.DefaultThreshold;
    public int RtlAgcAttack { get; set; } = RtlAgcTuningPolicy.DefaultAttack;
    public int RtlAgcDecay { get; set; } = RtlAgcTuningPolicy.DefaultDecay;
    public int RtlUsbBufferCount { get; set; } = RtlUsbBufferPolicy.DefaultBufferCount;
    public int RtlUsbBufferSizeKb { get; set; } = RtlUsbBufferPolicy.DefaultBufferSizeKb;
    public string SoapyStreamArgs { get; set; } = string.Empty;
    public string SoapyModuleSearchPaths { get; set; } = string.Empty;
    public TunerFilterBandwidthMode TunerFilterBandwidth { get; set; } = TunerFilterBandwidthMode.Auto;
    public DirectSamplingMode DirectSampling { get; set; } = DirectSamplingMode.Off;
    public int DeviceOpenRetries { get; set; } = DeviceOpenPolicy.DefaultRetries;
    public int DeviceOpenTimeoutMs { get; set; } = DeviceOpenPolicy.DefaultTimeoutMs;
    public string ClockSource { get; set; } = "Internal";
    public string TimeSource { get; set; } = "Internal";
    public string Antenna { get; set; } = string.Empty;
    public AmDetectorMode AmDetector { get; set; } = AmDetectorMode.Envelope;
    public int ToastDurationMs { get; set; } = ToastDurationPolicy.DefaultMs;
    public bool WaterfallTimeAxis { get; set; } = true;
    public AetherSdr.Core.Dsp.SquelchMode SquelchMode { get; set; } = AetherSdr.Core.Dsp.SquelchMode.Level;
    public double CtcssToneHz { get; set; } = 100.0;
    public string DcsCode { get; set; } = "023";
    public AetherSdr.Core.Dsp.DcsPolarity DcsPolarity { get; set; } = AetherSdr.Core.Dsp.DcsPolarity.Normal;
    public bool ScanToneFilterEnabled { get; set; } = true;
    public int ToneScanDurationSeconds { get; set; } = 6;
    public RepeaterShiftMode RepeaterShift { get; set; } = RepeaterShiftMode.Simplex;
    public double RepeaterOffsetHz { get; set; } = RepeaterShiftPolicy.DefaultOffsetHz;
    public bool BandwidthMarkersEnabled { get; set; } = true;
    public double MarkerAFrequencyHz { get; set; }
    public double MarkerBFrequencyHz { get; set; }
    public string WaterfallCustomMap { get; set; } = string.Empty;
    public bool ScanHistoryLogEnabled { get; set; }
    public string ScheduledActions { get; set; } = string.Empty;
    public string StartupProfile { get; set; } = string.Empty;
    public bool ProfileAutoSelectByBand { get; set; }
    public bool ProfileAutoSelectBySerial { get; set; }
    public bool ControlApiEnabled { get; set; }
    public int ControlApiPort { get; set; } = 7356;
    public bool TciEnabled { get; set; }
    public int TciPort { get; set; } = 50001;
    public bool CatEnabled { get; set; }
    public int CatPort { get; set; } = 4532;
    public string ControlToken { get; set; } = string.Empty;
    public bool OffsetTuningEnabled { get; set; }
    public double OffsetTuningHz { get; set; } = 500_000.0;
    public bool UpconverterEnabled { get; set; }
    public double UpconverterLoHz { get; set; } = UpconverterPolicy.DefaultLoHz;
    public UpconverterMode UpconverterMode { get; set; } = UpconverterMode.Sum;
    public bool GpioBandSwitchingEnabled { get; set; }
    public string GpioBandTable { get; set; } = string.Empty;
    public string GpioDirectionTable { get; set; } = string.Empty;
    public DcOffsetMode DcOffsetMode { get; set; } = DcOffsetMode.Off;
    public double DcOffsetManualI { get; set; }
    public double DcOffsetManualQ { get; set; }
    public bool IqImbalanceEnabled { get; set; }
    public double IqImbalanceAmplitudeDb { get; set; }
    public double IqImbalancePhaseDeg { get; set; }
    public bool BiasTee { get; set; }
    public string BiasTeeProfiles { get; set; } = string.Empty;
    public string SelectedManufacturer { get; set; } = SdrReceiverCatalog.Default.Manufacturer;
    public string SelectedModelId { get; set; } = SdrReceiverCatalog.Default.Id;
    public bool SwapIq { get; set; }
    public string SwapIqProfiles { get; set; } = string.Empty;
    public bool FmStereoEnabled { get; set; } = true;
    public FmDeEmphasisMode FmDeEmphasis { get; set; } = FmDeEmphasisMode.Us50;
    public double FmPilotLockThresholdPercent { get; set; } = FmStereoPolicy.DefaultPilotLockThresholdPercent;
    public double FmStereoBlendPercent { get; set; } = FmStereoPolicy.DefaultStereoBlendPercent;
    public double FmNoiseReductionPercent { get; set; } = FmNoiseReductionPolicy.DefaultPercent;
    public double SsbOffsetHz { get; set; } = 1500.0;
    public double SsbLowCutHz { get; set; } = SsbPassbandPolicy.DefaultLowCutHz;
    public double SsbHighCutHz { get; set; } = SsbPassbandPolicy.DefaultHighCutHz;
    public double CwPitchHz { get; set; } = CwPolicy.DefaultPitchHz;
    public double CwBandwidthHz { get; set; } = CwPolicy.DefaultBandwidthHz;
    public bool CwDecoderEnabled { get; set; } = true;
    public double CwDecoderWpm { get; set; } = CwPolicy.DefaultWpm;
    public double CwDecoderThresholdPercent { get; set; } = CwPolicy.DefaultThresholdPercent;
    public bool AutoModeEnabled { get; set; }
    public AgcMode AgcMode { get; set; } = AgcMode.Medium;
    public double AgcTargetLevelPercent { get; set; } = AgcPolicy.DefaultTargetPercent;
    public double AgcAttackMs { get; set; } = 25.0;
    public double AgcReleaseMs { get; set; } = 300.0;
    public double AgcDecayMs { get; set; } = 500.0;
    public bool CompressorEnabled { get; set; }
    public double CompressorThresholdDb { get; set; } = -18.0;
    public double CompressorRatio { get; set; } = 4.0;
    public double CompressorAttackMs { get; set; } = 10.0;
    public double CompressorReleaseMs { get; set; } = 150.0;
    public bool SignalScaleSPoints { get; set; }
    public bool GpuRenderingEnabled { get; set; } = true;
    public bool SignalScaleDbm { get; set; }
    public double SignalDbmOffsetDb { get; set; }
    public double AntennaOffsetDb { get; set; }
    public double SignalMeterOffsetDb { get; set; }
    public string GainCalibrationTable { get; set; } = string.Empty;
    public string S9ReceiverOffsets { get; set; } = string.Empty;
    public string S9BandOffsets { get; set; } = string.Empty;
    public bool NbEnabled { get; set; }
    public double NbLevel { get; set; } = 50.0;
    public bool AnlEnabled { get; set; }
    public double AnlLevel { get; set; } = 50.0;
    public bool NotchEnabled { get; set; }
    public double NotchFrequencyHz { get; set; } = 1000.0;
    public bool AutoNotchEnabled { get; set; }
    public double AutoNotchLevel { get; set; } = 50.0;
    public bool SpectralNrEnabled { get; set; }
    public SpectralNoiseReductionMode SpectralNrMode { get; set; } = SpectralNoiseReductionMode.Wiener;
    public double SpectralNrStrength { get; set; } = SpectralNoiseReductionPolicy.DefaultStrength;
    public bool AdaptiveFilterEnabled { get; set; }
    public AdaptiveFilterMode AdaptiveFilterMode { get; set; } = AdaptiveFilterMode.Lms;
    public double AdaptiveFilterStrength { get; set; } = AdaptiveFilterPolicy.DefaultStrength;
    public bool EqualizerEnabled { get; set; }
    public string EqualizerGains { get; set; } = AudioEqualizerPolicy.DefaultGainsText;
    public int BandIndex { get; set; }
    public double StepHz { get; set; } = 100_000.0;
    public string BandPlan { get; set; } = string.Empty;
    public int ScanDwellMs { get; set; } = 140;
    public int ScanResumeDelayMs { get; set; } = 1500;
    public string ScanSkipList { get; set; } = string.Empty;
    public ScanMode ScanMode { get; set; } = ScanMode.Pause;
    public bool ScanAutoThreshold { get; set; }
    public string ScanSource { get; set; } = "band";
    public string ScanRanges { get; set; } = string.Empty;
    public string MemoryBanks { get; set; } = string.Empty;
    public bool PriorityEnabled { get; set; }
    public double PriorityFrequencyHz { get; set; } = 121_500_000;
    public int PriorityIntervalMs { get; set; } = 5000;
    public double SpectrumHue { get; set; } = 188.0;
    public double SpectrumContrast { get; set; } = 1.0;
    public double SpectrumBrightness { get; set; }
    public double SpectrumSensitivity { get; set; } = -100.0;
    public double WaterfallHue { get; set; }
    public double WaterfallContrast { get; set; } = 1.0;
    public double WaterfallBrightness { get; set; }
    public double WaterfallSensitivity { get; set; } = -100.0;
    public WaterfallPalettePreset WaterfallPalette { get; set; } = WaterfallPalettePreset.Magma;
    public double WaterfallGamma { get; set; } = SpectrumDisplayPolicy.DefaultGamma;
    public double WaterfallRowsPerSecond { get; set; } = SpectrumDisplayPolicy.DefaultRowsPerSecond;
    public int WaterfallHistoryRows { get; set; } = SpectrumDisplayPolicy.DefaultHistoryRows;
    public SpectrumTraceMode TraceMode { get; set; } = SpectrumTraceMode.Live;
    public double PeakHoldDecayDbPerSecond { get; set; } = SpectrumDisplayPolicy.DefaultPeakDecayDbPerSecond;
    public double SpectrumSmoothing { get; set; } = SpectrumDisplayPolicy.DefaultSmoothing;
    public double SpectrumTraceThickness { get; set; } = SpectrumDisplayPolicy.DefaultTraceThickness;
    public bool NoiseFloorLineEnabled { get; set; } = true;
    public string PanadapterZoomPresets { get; set; } = string.Empty;
    public SpectrumGridDensity GridDensity { get; set; } = SpectrumGridDensity.Standard;
    public SpectrumFrequencyUnit FrequencyAxisUnits { get; set; } = SpectrumFrequencyUnit.Auto;
    public SpectrumLabelFormat FrequencyLabelFormat { get; set; } = SpectrumLabelFormat.Standard;
    public bool AutoNoiseFloorEnabled { get; set; }
    public int FftSize { get; set; } = FftPolicy.DefaultSize;
    public FftWindow FftWindow { get; set; } = FftWindow.Hann;
    public int FftAveraging { get; set; } = FftPolicy.DefaultAveraging;
    public int FftOverlapPercent { get; set; } = FftPolicy.DefaultOverlapPercent;
    public double WindowWidth { get; set; } = 1480.0;
    public double WindowHeight { get; set; } = 980.0;
    public bool WindowMaximized { get; set; }
    public string LastMonitorId { get; set; } = string.Empty;
    public string MonitorLayouts { get; set; } = string.Empty;
    public string DetachedPanels { get; set; } = string.Empty;
    public string DetachedPanelLayouts { get; set; } = string.Empty;
    public double LeftPanelWidth { get; set; } = 320;
    public double RightPanelWidth { get; set; } = 312;
    public string PanelLayoutPresets { get; set; } = string.Empty;
    public bool AlwaysOnTop { get; set; }
    public bool MiniMode { get; set; }
}
