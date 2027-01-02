using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AetherSdr.App.Controls;
using AetherSdr.App.Dialogs;
using AetherSdr.App.Input;
using AetherSdr.App.Interop;
using AetherSdr.App.Themes;
using AetherSdr.App.Windows;
using AetherSdr.Core.Control;
using AetherSdr.Core.Diagnostics;
using AetherSdr.Core.Dsp;
using AetherSdr.Core.Engine;
using AetherSdr.Core.Logging;
using AetherSdr.Core.Native;
using AetherSdr.Core.Receivers;
using AetherSdr.Core.Settings;
using AetherSdr.Core.Startup;
using AetherSdr.Core.Updates;

namespace AetherSdr.App;

public partial class MainWindow : Window
{
    private const double TunerMinFrequency = 24_000_000;
    private const double DirectSamplingMinFrequency = 500_000;
    private const double MaxReceiverFrequency = 1_766_000_000;
    private double MinFrequency => _upconverterEnabled
        ? UpconverterPolicy.MinTargetFrequencyHzFor(_upconverterLoHz, _upconverterMode)
        : _directSamplingMode == DirectSamplingMode.Off ? TunerMinFrequency : DirectSamplingMinFrequency;
    private double MaxFrequency => _upconverterEnabled
        ? UpconverterPolicy.MaxTargetFrequencyHzFor(_upconverterLoHz, _upconverterMode)
        : MaxReceiverFrequency;
    private const double DefaultFrequency = 99_500_000;

    private readonly SdrEngine _engine = new();
    private readonly DispatcherTimer _uiTimer;
    private readonly DispatcherTimer _ppmTimer;
    private readonly DispatcherTimer _toastTimer;
    private readonly float[] _spectrumScratch = new float[SdrEngine.MaxFftSize];
    private readonly float[] _displaySpectrum = new float[SdrEngine.MaxFftSize];

    private bool _initializing = true;
    private bool _updatingGainSlider;
    private readonly Dictionary<string, int> _gainStageTenthDb = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Slider> _gainStageSliders = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TextBlock> _gainStageValueLabels = new(StringComparer.OrdinalIgnoreCase);
    private bool _gainStagesSupported;
    private GainStage[] _gainStages = Array.Empty<GainStage>();
    private string _gainStagesSignature = string.Empty;
    private bool _updatingGainStages;
    private bool _updatingBandwidthSlider;
    private bool _updatingSsbPassband;
    private bool _updatingFmIfBandwidth;
    private bool _updatingFmNr;
    private bool _updatingFmStereo;
    private bool _updatingAgcSettings;
    private bool _updatingAutoMode;
    private bool _running;
    private bool _recording;
    private bool _scanning;
    private int _scanDwellMs = ScanDwellPolicy.DefaultDwellMs;
    private int _scanResumeDelayMs = ScanResumePolicy.DefaultResumeDelayMs;
    private bool _scanHoldingSignal;
    private DateTime? _scanResumeAt;
    private List<ScanSkipRange> _scanSkipRanges = new();
    private ScanMode _scanMode = ScanMode.Pause;
    private bool _scanAutoThreshold;
    private double _autoScanThresholdDbfs = ScanThresholdPolicy.DefaultThresholdDbfs;
    private double _autoScanNoiseFloorDbfs = -100.0;
    private List<ScanRange> _scanRanges = new();
    private List<MemoryBank> _memoryBanks = new();
    private ScanRange? _activeScanRange;
    private MemoryBank? _activeMemoryBank;
    private int _scanBankIndex;
    private string _scanSourceKey = "band";
    private bool _updatingScanSourceCombo;
    private bool _priorityEnabled;
    private double _priorityFrequencyHz = PriorityPolicy.DefaultFrequencyHz;
    private int _priorityIntervalMs = PriorityPolicy.DefaultIntervalMs;
    private bool _priorityChecking;
    private DateTime _priorityDwellUntil;
    private DateTime _priorityNextCheckAt;
    private bool _audioErrorShown;
    private long _lastSpectrumVersion = -1;
    private double _lastCenterFrequency = -1;
    private DateTime _scanDwellUntil;
    private double _scanNextFrequency;
    private DateTime _lastStatusUpdate = DateTime.MinValue;

    private IReadOnlyList<SdrDeviceInfo> _devices = Array.Empty<SdrDeviceInfo>();
    private IReadOnlyList<AudioOutputDevice> _audioDevices = Array.Empty<AudioOutputDevice>();
    private int[] _tunerGains = Array.Empty<int>();
    private List<BandPreset> _bandPresets = BandPlanStore.CreateDefaults();
    private BandPreset _currentBand = BandPlanStore.CreateDefaults()[0];

    private int _selectedDeviceIndex;
    private string _pinnedDeviceSerial = string.Empty;
    private string? _selectedAudioDeviceId;
    private bool _audioExclusiveMode;
    private int _audioLatencyMs = AudioOutputPolicy.SharedLatencyMs;
    private int _audioJitterBufferMs = AudioOutputPolicy.SharedBufferMs;
    private int _audioOutputSampleRate = AudioOutputPolicy.DefaultSampleRateHz;
    private AudioChannelMode _audioChannelMode = AudioChannelMode.Stereo;
    private AudioChannelMapping _audioChannelMapping = AudioChannelMapping.Stereo;
    private string _audioExclusiveHintText = string.Empty;
    private bool _audioExclusiveHintIsError;
    private string _audioBufferError = string.Empty;
    private string _audioBufferHintText = string.Empty;
    private bool _audioBufferHintIsError;
    private uint _selectedSampleRate = 2_048_000;
    private uint _actualSampleRate = 2_048_000;
    private uint _customSampleRateHz = 2_000_000;
    private double _currentCenter = DefaultFrequency;
    private double _currentVfo = DefaultFrequency;
    private double _currentBandwidth = 200_000;
    private DemodMode _currentMode = DemodMode.WFM;
    private AmDetectorMode _amDetector = AmDetectorMode.Envelope;
    private string _lastDtmfDigits = string.Empty;
    private double _squelch = -100;
    private double _volume = 0.7;
    private bool _muted;
    private bool _scanAudioMuted;
    private int _ppm;
    private int _ppmHfOffset;
    private int _ppmVhfOffset;
    private int _ppmUhfOffset;
    private int _lastAppliedPpm;
    private Dictionary<string, double> _frequencyCalibration = new(StringComparer.OrdinalIgnoreCase);
    private string _frequencyCalibrationSummary = string.Empty;
    private DspThreadPriority _dspThreadPriority = DspThreadPriority.Normal;
    private int _dspThreadAffinityCore = -1;
    private bool _watchdogEnabled = StreamWatchdogPolicy.DefaultEnabled;
    private int _watchdogStallSeconds = StreamWatchdogPolicy.DefaultStallSeconds;
    private int _watchdogRestartCount;
    private long _lastWatchdogRestartTickMs;
    private bool _watchdogRestartInProgress;
    private bool _recoveryDirty;
    private DateTimeOffset? _lastRecoveredAt;
    private DispatcherTimer? _watchdogTimer;
    private DispatcherTimer? _recoveryTimer;
    private bool _gainAuto = true;
    private int _gainTenthDb = 300;
    private List<int> _rtlGainTable = new();
    private int[] _builtInTunerGains = Array.Empty<int>();
    private R82xxGainDistribution? _r82xxGainDistribution;
    private bool _r82xxGainStagesSupported;
    private int _r82xxLnaIndex;
    private int _r82xxMixerIndex;
    private int _r82xxVgaIndex = R82xxGainPolicy.VgaAgcIndex;
    private bool _rtlAgc;
    private bool _rtlAgcSupported = true;
    private bool _rtlAgcTuningSupported;
    private int _rtlAgcThreshold = RtlAgcTuningPolicy.DefaultThreshold;
    private int _rtlAgcAttack = RtlAgcTuningPolicy.DefaultAttack;
    private int _rtlAgcDecay = RtlAgcTuningPolicy.DefaultDecay;
    private DirectSamplingMode _directSamplingMode = DirectSamplingMode.Off;
    private int _deviceOpenRetries = DeviceOpenPolicy.DefaultRetries;
    private int _deviceOpenTimeoutMs = DeviceOpenPolicy.DefaultTimeoutMs;
    private int _usbBufferCount = RtlUsbBufferPolicy.DefaultBufferCount;
    private int _usbBufferSizeKb = RtlUsbBufferPolicy.DefaultBufferSizeKb;
    private bool _usbTransferSupported = true;
    private int _activeUsbBufferCount = RtlUsbBufferPolicy.DefaultBufferCount;
    private int _activeUsbBufferSizeKb = RtlUsbBufferPolicy.DefaultBufferSizeKb;
    private Dictionary<string, string> _soapyStreamArgs = new(StringComparer.OrdinalIgnoreCase);
    private string[] _activeSoapyStreamArgs = Array.Empty<string>();
    private readonly string _originalSoapyPluginPath = Environment.GetEnvironmentVariable(SoapyModuleSearchPathPolicy.PluginPathEnvironmentVariable) ?? string.Empty;
    private List<string> _soapyModuleSearchPaths = new();
    private string? _lastDeviceRefreshError;
    private TunerFilterBandwidthMode _tunerFilterBandwidth = TunerFilterBandwidthMode.Auto;
    private bool _tunerFilterBandwidthSupported;
    private readonly Dictionary<string, bool> _swapIqProfiles = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, bool> _biasTeeProfiles = new(StringComparer.OrdinalIgnoreCase);
    private string _activeReceiverProfileKey = string.Empty;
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
    private bool _upconverterEnabled;
    private double _upconverterLoHz = UpconverterPolicy.DefaultLoHz;
    private UpconverterMode _upconverterMode = UpconverterMode.Sum;
    private bool _upconverterSupported = true;
    private double _hardwareCenterFrequency;
    private bool _sensorsSupported;
    private SdrSensor[] _sensors = Array.Empty<SdrSensor>();
    private bool _gpioBandSwitchingEnabled;
    private Dictionary<string, GpioBandSetting> _gpioBandMappings = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, uint> _gpioDirections = new(StringComparer.OrdinalIgnoreCase);
    private bool _gpioSupported;
    private SdrGpioBank[] _gpioBanks = Array.Empty<SdrGpioBank>();
    private string _gpioSelectedBank = string.Empty;
    private string _gpioLastAppliedSignature = string.Empty;
    private bool _gpioInputsDirty;
    private bool _updatingGpioInputs;
    private bool _gpioAutoErrorShown;
    private DcOffsetMode _dcOffsetMode = DcOffsetMode.Off;
    private bool _iqImbalanceEnabled;
    private double _iqImbalanceAmplitudeDb = IqImbalancePolicy.DefaultAmplitudeDb;
    private double _iqImbalancePhaseDeg = IqImbalancePolicy.DefaultPhaseDeg;
    private double _dcOffsetManualI;
    private double _dcOffsetManualQ;
    private double _dcOffsetAppliedI;
    private double _dcOffsetAppliedQ;
    private bool _biasTee;
    private string _selectedManufacturer = SdrReceiverCatalog.Default.Manufacturer;
    private string _selectedModelId = SdrReceiverCatalog.Default.Id;
    private bool _swapIq;
    private bool _fmStereoEnabled = true;
    private FmDeEmphasisMode _fmDeEmphasis = FmDeEmphasisMode.Us50;
    private double _fmPilotLockThresholdPercent = FmStereoPolicy.DefaultPilotLockThresholdPercent;
    private double _fmStereoBlendPercent = FmStereoPolicy.DefaultStereoBlendPercent;
    private double _ssbOffsetHz = 1500.0;
    private double _ssbLowCutHz = SsbPassbandPolicy.DefaultLowCutHz;
    private double _ssbHighCutHz = SsbPassbandPolicy.DefaultHighCutHz;
    private double _fmNoiseReductionPercent = FmNoiseReductionPolicy.DefaultPercent;
    private DemodMode _lastFmIfMode = DemodMode.WFM;
    private double _cwPitchHz = CwPolicy.DefaultPitchHz;
    private double _cwBandwidthHz = CwPolicy.DefaultBandwidthHz;
    private bool _cwDecoderEnabled = true;
    private double _cwWpm = CwPolicy.DefaultWpm;
    private double _cwThresholdPercent = CwPolicy.DefaultThresholdPercent;
    private bool _updatingCw;
    private CwDecoderWindow? _cwDecoderWindow;
    private bool _cwDecoderUserHidden;
    private DemodMode _lastCwAutoMode = DemodMode.WFM;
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
    private bool _gpuRenderingEnabled = GpuRenderingPolicy.DefaultEnabled;
    private bool _signalScaleSPoints;
    private bool _signalScaleDbm;
    private double _signalDbmOffsetDb;
    private double _antennaOffsetDb;
    private double _signalMeterOffsetDb;
    private Dictionary<string, double> _gainCalibration = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, double> _s9ReceiverOffsets = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, double> _s9BandOffsets = new(StringComparer.OrdinalIgnoreCase);
    private string _gainCalibrationSummary = string.Empty;
    private string _s9CalibrationSummary = string.Empty;
    private double _lastSignalDbfs = -120.0;
    private int _toastDurationMs = ToastDurationPolicy.DefaultMs;
    private bool _waterfallTimeAxisEnabled = true;
    private SquelchMode _squelchMode = SquelchMode.Level;
    private double _ctcssToneHz = 100.0;
    private string _dcsCode = "023";
    private DcsPolarity _dcsPolarity = DcsPolarity.Normal;
    private double _detectedCtcssHz;
    private string _detectedDcsCode = string.Empty;
    private bool _detectedDcsInverted;
    private bool _updatingToneSquelch;
    private bool _scanToneFilterEnabled = true;
    private int _toneScanDurationSeconds = 6;
    private bool _toneScanActive;
    private DateTime _toneScanEndsAt;
    private int _toneScanLastShownRemaining = -1;
    private readonly Dictionary<string, int> _toneScanCounts = new(StringComparer.Ordinal);
    private bool _updatingToneScan;
    private RepeaterShiftMode _repeaterShift = RepeaterShiftMode.Simplex;
    private double _repeaterOffsetHz = RepeaterShiftPolicy.DefaultOffsetHz;
    private bool _updatingRepeater;
    private bool _bandwidthMarkersEnabled = true;
    private string _waterfallCustomMap = string.Empty;
    private bool _updatingWaterfallPalette;
    private bool _scanHistoryLogEnabled;
    private StreamWriter? _scanHistoryWriter;
    private string? _scanHistoryPath;
    private long _scanHistoryRows;
    private readonly List<ScanHistoryEntry> _scanHistoryEntries = new();
    private double _lastScanHitFrequency;
    private DateTime _lastScanHitAt = DateTime.MinValue;
    private string _startupProfile = string.Empty;
    private string _startupProfileMissingWarning = string.Empty;
    private bool _profileAutoSelectByBand;
    private bool _profileAutoSelectBySerial;
    private List<ScheduledAction> _scheduledActions = new();
    private readonly HashSet<string> _scheduledActionFired = new(StringComparer.Ordinal);
    private bool _scheduledActionRunning;
    private bool _controlApiEnabled;
    private int _controlApiPort = 7356;
    private bool _tciEnabled;
    private int _tciPort = 50001;
    private bool _catEnabled;
    private int _catPort = 4532;
    private string _controlToken = string.Empty;
    private string _controlInterfaceError = string.Empty;
    private bool _controlPtt;
    private bool _controlRitEnabled;
    private double _controlRitOffsetHz;
    private bool _controlSplit;
    private readonly ControlServerHost _controlServerHost = new();
    private ControlHandlerAdapter? _controlHandlerAdapter;
    private StreamWriter? _signalHistoryWriter;
    private string? _signalHistoryPath;
    private DateTimeOffset _signalHistoryStartedAt;
    private DateTimeOffset _nextSignalHistoryWrite = DateTimeOffset.MinValue;
    private long _signalHistoryRows;
    private bool _autoNoiseFloorEnabled;
    private bool _updatingAutoNoiseFloor;
    private bool _noiseFloorLineEnabled = true;
    private readonly NoiseFloorTracker _noiseFloorTracker = new();
    private List<PanadapterZoomPreset> _zoomPresets = new();
    private bool _updatingZoomPresets;
    private int _fftSize = FftPolicy.DefaultSize;
    private FftWindow _fftWindow = FftWindow.Hann;
    private int _fftAveraging = FftPolicy.DefaultAveraging;
    private int _fftOverlapPercent = FftPolicy.DefaultOverlapPercent;
    private int _displayFftSize = FftPolicy.DefaultSize;
    private string _fftSettingsHintText = string.Empty;
    private RdsState _rdsState = RdsState.Empty;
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
    private bool _stereoIndicatorVisible;
    private DateTime _stereoLostSince = DateTime.MinValue;
    private string? _lastRecordPath;
    private bool _startupComplete;
    private bool _iqRecording;
    private bool _iqPlaybackActive;
    private string? _lastIqRecordPath;
    private string? _iqPlaybackPath;
    private RecordingFormat _recordFormat = RecordingFormat.Wav;
    private string _recordFormatHintText = string.Empty;
    private bool _recordFormatHintIsError;
    private bool _recordScheduleEnabled;
    private int _recordScheduleStartMinutes = RecordSchedulePolicy.DefaultStartMinutes;
    private int _recordScheduleStopMinutes = RecordSchedulePolicy.DefaultStopMinutes;
    private bool _recordScheduleWasInWindow;
    private bool _scheduledRecordingActive;
    private string _recordScheduleError = string.Empty;
    private string _recordScheduleHintText = string.Empty;
    private bool _recordScheduleHintIsError;
    private RecordingSplitMode _recordSplitMode = RecordingSplitMode.None;
    private int _recordSplitDurationSeconds = RecordingSplitPolicy.DefaultDurationSeconds;
    private int _recordSplitSizeMb = RecordingSplitPolicy.DefaultSizeMb;
    private string _recordSplitError = string.Empty;
    private string _recordSplitHintText = string.Empty;
    private bool _recordSplitHintIsError;
    private bool _miniMode;
    private bool _fullScreen;
    private AppTheme _theme = AppTheme.Dark;
    private AppAccent _accent = AppAccent.Cyan;
    private WheelBehavior _wheelMode = WheelBehavior.SelectedStep;
    private DpiAwarenessMode _dpiAwareness = DpiAwarenessMode.PerMonitorV2;
    private int _fontScalePercent = 100;
    private double _leftPanelWidth = PanelLayoutPresetStore.DefaultLeftPanelWidth;
    private double _rightPanelWidth = PanelLayoutPresetStore.DefaultRightPanelWidth;
    private List<PanelLayoutPreset> _panelLayoutPresets = new();
    private readonly List<MenuItem> _panelLayoutPresetMenuItems = new();
    private double _normalMinWidth = 1200;
    private double _normalMinHeight = 760;
    private Dictionary<string, MonitorLayout> _monitorLayouts = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, DetachedPanelLayout> _detachedPanelLayouts = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _detachedPanelIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DetachedPanelWindow> _detachedWindows = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DetachablePanel> _detachablePanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DockedPanelSlot> _dockedPanelSlots = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _panelIdByVisibilityKey = new(StringComparer.Ordinal);
    private static readonly string[] DetachedPanelOrder =
    {
        "Spectrum", "Frequency", "Demodulation", "NoiseReduction", "Compressor", "Audio",
        "Hardware", "BandPresets", "BandScanner", "DisplayControls",
    };
    private bool _fullScreenReattachSpectrum;
    private bool _shuttingDown;
    private string _lastMonitorId = string.Empty;
    private string _trackedMonitorId = string.Empty;
    private MonitorLayout? _trackedLayout;
    private bool _applyingMonitorLayout;
    private bool _inSizeMove;
    private bool _pendingMonitorLayoutApply;
    private readonly DispatcherTimer _monitorLayoutTimer;
    private bool _exitConfirmed;
    private readonly Dictionary<string, bool> _panelVisible = new(StringComparer.Ordinal)
    {
        ["Frequency"] = true,
        ["Demodulation"] = true,
        ["Noise reduction"] = true,
        ["Compressor"] = true,
        ["Audio"] = true,
        ["Hardware"] = true,
        ["Band presets"] = true,
        ["Band scanner"] = true,
        ["Display controls"] = true,
    };
    private readonly Dictionary<string, bool> _statusVisible = new(StringComparer.Ordinal)
    {
        ["Receiver status"] = true,
        ["Sample rate"] = true,
        ["Tuner"] = true,
        ["FFT size"] = true,
        ["Hint"] = true,
        ["Audio output"] = true,
        ["Buffer status"] = true,
    };
    private Dictionary<ShortcutAction, string> _shortcuts = KeyboardShortcuts.Defaults();
    private Dictionary<string, ShortcutAction> _shortcutActions = new(StringComparer.OrdinalIgnoreCase);
    private string _lastTunerShort = string.Empty;
    private bool _lastAudioAvailable = true;
    private long _lastDroppedBytes;

    public bool SuppressExitConfirmation { get; set; }
    public bool HeadlessMode { get; set; }
    private LogLevel _logLevel = LogPolicy.DefaultLevel;
    private int _logRotationSizeMb = LogPolicy.DefaultRotationSizeMb;
    private int _logMaxFiles = LogPolicy.DefaultMaxFiles;
    private DispatcherTimer? _exitAfterTimer;
    private bool _normalWindowMaximized;
    private double _normalWindowLeft;
    private double _normalWindowTop;
    private double _normalWindowWidth = 1480;
    private double _normalWindowHeight = 980;
    private WindowState _preFullScreenWindowState = WindowState.Normal;
    private WindowStyle _preFullScreenWindowStyle = WindowStyle.SingleBorderWindow;
    private ResizeMode _preFullScreenResizeMode = ResizeMode.CanResize;
    private Rect _preFullScreenBounds = new(0, 0, 1480, 980);
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private System.Windows.Forms.ToolStripMenuItem? _trayMiniItem;
    private System.Windows.Forms.ToolStripMenuItem? _trayTopItem;
    private System.Windows.Forms.ToolStripMenuItem? _trayFullItem;

    public MainWindow()
    {
        InitializeComponent();
        InitializeDetachablePanels();
        _controlServerHost.Error += ControlServerHost_Error;

        _uiTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(40) };
        _uiTimer.Tick += UiTimer_Tick;
        _ppmTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        _ppmTimer.Tick += PpmTimer_Tick;
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.2) };
        _toastTimer.Tick += ToastTimer_Tick;
        _monitorLayoutTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _monitorLayoutTimer.Tick += MonitorLayoutTimer_Tick;
        _watchdogTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _watchdogTimer.Tick += WatchdogTimer_Tick;
        _recoveryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _recoveryTimer.Tick += RecoveryTimer_Tick;

        Display.TuneRequested += Display_TuneRequested;
        Display.RecenterRequested += Display_RecenterRequested;
        Display.StepRequested += Display_StepRequested;
        Display.ZoomChanged += UpdateSpectrumInfo;
        Display.MarkersChanged += Display_MarkersChanged;

        InitializeDefaults();
        BuildBandButtons();
        ApplyShortcutMap();

        _uiTimer.Start();
    }

    private void InitializeDefaults()
    {
        _initializing = true;
        Array.Fill(_displaySpectrum, -110f);

        _bandPresets = BandPlanStore.CreateDefaults();
        _currentBand = _bandPresets[0];
        _currentMode = DemodMode.WFM;
        _amDetector = AmDetectorMode.Envelope;
        _lastDtmfDigits = string.Empty;
        _currentBandwidth = 200_000;
        _currentCenter = DefaultFrequency;
        _currentVfo = DefaultFrequency;
        _actualSampleRate = _selectedSampleRate;
        Display.SampleRate = _actualSampleRate;

        SampleRateCombo.SelectedIndex = 2;
        CustomSampleRatePanel.Visibility = Visibility.Collapsed;
        CustomSampleRateBox.Text = "2.000";
        BandwidthSlider.Minimum = 100;
        BandwidthSlider.Maximum = 250;
        BandwidthSlider.Value = 200;
        SquelchSlider.Value = -100;
        VolumeSlider.Value = 70;
        PpmSlider.Value = 0;
        _ppmHfOffset = 0;
        _ppmVhfOffset = 0;
        _ppmUhfOffset = 0;
        PpmHfSlider.Value = 0;
        PpmVhfSlider.Value = 0;
        PpmUhfSlider.Value = 0;
        AutoGainSwitch.IsChecked = true;
        _rtlGainTable.Clear();
        _builtInTunerGains = Array.Empty<int>();
        _r82xxGainDistribution = null;
        _r82xxGainStagesSupported = false;
        _r82xxLnaIndex = 0;
        _r82xxMixerIndex = 0;
        _r82xxVgaIndex = R82xxGainPolicy.VgaAgcIndex;
        RtlAgcSwitch.IsChecked = false;
        RtlAgcSwitch.IsEnabled = true;
        _rtlAgcSupported = true;
        _rtlAgcTuningSupported = false;
        _rtlAgcThreshold = RtlAgcTuningPolicy.DefaultThreshold;
        _rtlAgcAttack = RtlAgcTuningPolicy.DefaultAttack;
        _rtlAgcDecay = RtlAgcTuningPolicy.DefaultDecay;
        RtlAgcThresholdSlider.Value = _rtlAgcThreshold;
        RtlAgcAttackSlider.Value = _rtlAgcAttack;
        RtlAgcDecaySlider.Value = _rtlAgcDecay;
        UpdateRtlAgcTuningUi();
        _directSamplingMode = DirectSamplingMode.Off;
        DirectSamplingCombo.SelectedIndex = 0;
        DirectSamplingCombo.IsEnabled = true;
        _upconverterEnabled = false;
        _upconverterLoHz = UpconverterPolicy.DefaultLoHz;
        _upconverterMode = UpconverterMode.Sum;
        _upconverterSupported = true;
        _hardwareCenterFrequency = 0;
        _sensorsSupported = false;
        UpdateGpioUi();
        _sensors = Array.Empty<SdrSensor>();
        _gpioBandSwitchingEnabled = false;
        _gpioBandMappings.Clear();
        _gpioDirections.Clear();
        _gpioSupported = false;
        _gpioBanks = Array.Empty<SdrGpioBank>();
        _gpioSelectedBank = string.Empty;
        _gpioLastAppliedSignature = string.Empty;
        _gpioInputsDirty = false;
        _gpioAutoErrorShown = false;
        GpioBandSwitch.IsChecked = false;
        UpconverterSwitch.IsChecked = false;
        UpconverterLoBox.Text = UpconverterPolicy.FormatLoMhz(_upconverterLoHz);
        UpconverterModeCombo.SelectedIndex = 0;
        UpdateUpconverterUi();
        UpdateSensorsUi();
        _deviceOpenRetries = DeviceOpenPolicy.DefaultRetries;
        _deviceOpenTimeoutMs = DeviceOpenPolicy.DefaultTimeoutMs;
        OpenRetriesSlider.Value = _deviceOpenRetries;
        OpenTimeoutSlider.Value = _deviceOpenTimeoutMs / 1000.0;
        UpdateDeviceOpenUi();
        _usbBufferCount = RtlUsbBufferPolicy.DefaultBufferCount;
        _usbBufferSizeKb = RtlUsbBufferPolicy.DefaultBufferSizeKb;
        _usbTransferSupported = true;
        _activeUsbBufferCount = _usbBufferCount;
        _activeUsbBufferSizeKb = _usbBufferSizeKb;
        UsbBufferCountSlider.Value = _usbBufferCount;
        UsbBufferSizeSlider.Value = _usbBufferSizeKb;
        UpdateUsbBufferUi();
        _soapyStreamArgs.Clear();
        _activeSoapyStreamArgs = Array.Empty<string>();
        SoapyStreamArgsBox.Text = string.Empty;
        UpdateSoapyStreamArgsUi();
        _soapyModuleSearchPaths = new List<string>();
        SoapyModulePathsBox.Text = string.Empty;
        ApplySoapyModuleSearchPathsToEnvironment();
        UpdateSoapyModulePathsUi();
        _tunerFilterBandwidth = TunerFilterBandwidthMode.Auto;
        _tunerFilterBandwidthSupported = true;
        TunerFilterBandwidthCombo.SelectedIndex = 0;
        UpdateTunerFilterBandwidthUi();
        _clockSourceSupported = false;
        _clockSources = Array.Empty<string>();
        _clockSource = "Internal";
        PopulateClockSourceCombo(_clockSources, _clockSource, _clockSourceSupported);
        _timeSourceSupported = false;
        _timeSources = Array.Empty<string>();
        _timeSource = "Internal";
        PopulateTimeSourceCombo(_timeSources, _timeSource, _timeSourceSupported);
        _antennaSupported = false;
        _antennas = Array.Empty<string>();
        _antenna = string.Empty;
        PopulateAntennaCombo(_antennas, _antenna, _antennaSupported);
        Display.MinFrequencyHz = MinFrequency;
        _offsetTuningEnabled = false;
        _offsetTuningHz = 500_000.0;
        OffsetTuningSwitch.IsChecked = false;
        OffsetTuningSlider.Value = 500;
        _dcOffsetMode = DcOffsetMode.Off;
        _dcOffsetManualI = 0.0;
        _dcOffsetManualQ = 0.0;
        _dcOffsetAppliedI = 0.0;
        _dcOffsetAppliedQ = 0.0;
        DcOffsetModeCombo.SelectedIndex = 0;
        DcOffsetISlider.Value = 0;
        DcOffsetQSlider.Value = 0;
        _iqImbalanceEnabled = false;
        _iqImbalanceAmplitudeDb = IqImbalancePolicy.DefaultAmplitudeDb;
        _iqImbalancePhaseDeg = IqImbalancePolicy.DefaultPhaseDeg;
        IqImbalanceSwitch.IsChecked = false;
        IqImbalanceAmplitudeSlider.Value = _iqImbalanceAmplitudeDb;
        IqImbalancePhaseSlider.Value = _iqImbalancePhaseDeg;
        UpdateIqImbalanceUi();
        BiasTeeSwitch.IsChecked = false;
        BiasTeeSwitch.IsEnabled = false;
        _biasTeeProfiles.Clear();
        SwapIqSwitch.IsChecked = false;
        _fmStereoEnabled = true;
        _fmPilotLockThresholdPercent = FmStereoPolicy.DefaultPilotLockThresholdPercent;
        _fmStereoBlendPercent = FmStereoPolicy.DefaultStereoBlendPercent;
        _ssbLowCutHz = SsbPassbandPolicy.DefaultLowCutHz;
        _ssbHighCutHz = SsbPassbandPolicy.DefaultHighCutHz;
        _ssbOffsetHz = SsbPassbandPolicy.CenterHz(_ssbLowCutHz, _ssbHighCutHz);
        _updatingSsbPassband = true;
        SsbLowCutSlider.Value = _ssbLowCutHz;
        SsbHighCutSlider.Value = _ssbHighCutHz;
        _updatingSsbPassband = false;
        UpdateSsbPassbandLabels();
        _fmNoiseReductionPercent = FmNoiseReductionPolicy.DefaultPercent;
        FmNrSlider.Value = _fmNoiseReductionPercent;
        UpdateFmNrLabel();
        _cwPitchHz = CwPolicy.DefaultPitchHz;
        _cwBandwidthHz = CwPolicy.DefaultBandwidthHz;
        _cwDecoderEnabled = true;
        _cwWpm = CwPolicy.DefaultWpm;
        _cwThresholdPercent = CwPolicy.DefaultThresholdPercent;
        _updatingCw = true;
        CwPitchSlider.Value = _cwPitchHz;
        _updatingCw = false;
        UpdateCwPitchLabel();
        FmStereoSwitch.IsChecked = true;
        _fmDeEmphasis = FmDeEmphasisMode.Us50;
        DeEmphasisCombo.SelectedIndex = 0;
        _autoModeEnabled = false;
        AutoModeSwitch.IsChecked = false;
        _agcMode = AgcMode.Medium;
        _agcTargetLevelPercent = AgcPolicy.DefaultTargetPercent;
        _agcAttackMs = 25.0;
        _agcReleaseMs = 300.0;
        _agcDecayMs = 500.0;
        AgcCombo.SelectedIndex = 2;
        UpdateAgcSettingsUi();
        _rdsState = RdsState.Empty;
        _signalScaleSPoints = false;
        _signalScaleDbm = false;
        _signalDbmOffsetDb = SignalScale.DefaultDbmOffsetDb;
        _antennaOffsetDb = SignalScale.DefaultAntennaOffsetDb;
        _signalMeterOffsetDb = 0.0;
        _gainCalibration.Clear();
        _gainCalibrationSummary = string.Empty;
        _frequencyCalibration.Clear();
        _frequencyCalibrationSummary = string.Empty;
        _gpuRenderingEnabled = GpuRenderingPolicy.DefaultEnabled;
        GpuRenderingSwitch.IsChecked = _gpuRenderingEnabled;
        Display.SetGpuRenderingEnabled(_gpuRenderingEnabled);
        UpdateGpuRenderingUi();
        _dspThreadPriority = DspThreadPriority.Normal;
        _dspThreadAffinityCore = -1;
        _watchdogEnabled = StreamWatchdogPolicy.DefaultEnabled;
        _watchdogStallSeconds = StreamWatchdogPolicy.DefaultStallSeconds;
        _watchdogRestartCount = 0;
        _lastWatchdogRestartTickMs = 0;
        _recoveryDirty = false;
        _lastRecoveredAt = null;
        PopulateDspThreadCoreCombo();
        DspThreadPriorityCombo.SelectedIndex = 2;
        DspThreadCoreCombo.SelectedIndex = 0;
        WatchdogSwitch.IsChecked = _watchdogEnabled;
        WatchdogTimeoutSlider.Value = _watchdogStallSeconds;
        UpdateDspThreadUi();
        UpdateWatchdogUi();
        _lastSignalDbfs = -120.0;
        SignalScaleCombo.SelectedIndex = 0;
        SignalSensitivitySlider.Value = 0;
        SpectrumHueSlider.Value = 188;
        SpectrumContrastSlider.Value = 1;
        SpectrumBrightnessSlider.Value = 0;
        SpectrumSensitivitySlider.Value = -100;
        WaterfallHueSlider.Value = 0;
        WaterfallContrastSlider.Value = 1;
        WaterfallBrightnessSlider.Value = 0;
        WaterfallSensitivitySlider.Value = -100;
        WaterfallPaletteCombo.SelectedIndex = 0;
        WaterfallGammaSlider.Value = SpectrumDisplayPolicy.DefaultGamma;
        WaterfallSpeedSlider.Value = SpectrumDisplayPolicy.DefaultRowsPerSecond;
        WaterfallHistorySlider.Value = SpectrumDisplayPolicy.DefaultHistoryRows;
        TraceModeCombo.SelectedIndex = 0;
        PeakDecaySlider.Value = SpectrumDisplayPolicy.DefaultPeakDecayDbPerSecond;
        SpectrumSmoothingSlider.Value = SpectrumDisplayPolicy.DefaultSmoothing;
        GridDensityCombo.SelectedIndex = 1;
        FrequencyUnitCombo.SelectedIndex = 0;
        LabelFormatCombo.SelectedIndex = 0;
        TraceThicknessSlider.Value = SpectrumDisplayPolicy.DefaultTraceThickness;
        _noiseFloorLineEnabled = true;
        NoiseFloorLineSwitch.IsChecked = true;
        _waterfallTimeAxisEnabled = true;
        WaterfallTimeAxisSwitch.IsChecked = true;
        WaterfallTimeAxisValue.Text = "On";
        _toastDurationMs = ToastDurationPolicy.DefaultMs;
        _toastTimer.Interval = TimeSpan.FromMilliseconds(_toastDurationMs);
        ToastDurationSlider.Value = _toastDurationMs;
        ToastDurationValue.Text = ToastDurationPolicy.FormatSummary(_toastDurationMs);
        DtmfDigitsText.Text = "—";
        SignalHistoryStatusText.Text = "Not logging";
        AmDetectorCombo.SelectedIndex = 0;
        AmDetectorHint.Text = AmDetectorPolicy.FormatSummary(AmDetectorMode.Envelope);
        _zoomPresets = new List<PanadapterZoomPreset>();
        RefreshZoomPresetCombo();
        _autoNoiseFloorEnabled = false;
        AutoNoiseFloorSwitch.IsChecked = false;
        _noiseFloorTracker.Reset();
        UpdateAutoNoiseFloorUi();
        _fftSize = FftPolicy.DefaultSize;
        _fftWindow = FftWindow.Hann;
        _fftAveraging = FftPolicy.DefaultAveraging;
        _fftOverlapPercent = FftPolicy.DefaultOverlapPercent;
        _fftSettingsHintText = string.Empty;
        FftWindowCombo.SelectedIndex = 0;
        FftSizeCombo.SelectedIndex = 2;
        FftAveragingCombo.SelectedIndex = 2;
        FftOverlapCombo.SelectedIndex = 2;
        _engine.SetFftSettings(_fftSize, _fftWindow, _fftAveraging, _fftOverlapPercent);
        UpdateFftUi();
        _nbEnabled = false;
        _nbLevel = 50.0;
        _anlEnabled = false;
        _anlLevel = 50.0;
        _notchEnabled = false;
        _notchFrequencyHz = 1000.0;
        _autoNotchEnabled = false;
        _autoNotchLevel = 50.0;
        _spectralNrEnabled = false;
        _spectralNrMode = SpectralNoiseReductionMode.Wiener;
        _spectralNrStrength = SpectralNoiseReductionPolicy.DefaultStrength;
        SpectralNrSwitch.IsChecked = false;
        SpectralNrModeCombo.SelectedIndex = 0;
        SpectralNrSlider.Value = _spectralNrStrength;
        _adaptiveFilterEnabled = false;
        _adaptiveFilterMode = AdaptiveFilterMode.Lms;
        _adaptiveFilterStrength = AdaptiveFilterPolicy.DefaultStrength;
        AdaptiveFilterSwitch.IsChecked = false;
        AdaptiveFilterModeCombo.SelectedIndex = 0;
        AdaptiveFilterSlider.Value = _adaptiveFilterStrength;
        _equalizerEnabled = false;
        _equalizerGains = AudioEqualizerPolicy.CreateFlatGains();
        EqualizerSwitch.IsChecked = false;
        SetEqualizerSliders();
        UpdateEqualizerUi();
        NbSwitch.IsChecked = false;
        NbSlider.Value = 50;
        AnlSwitch.IsChecked = false;
        AnlSlider.Value = 50;
        NotchSwitch.IsChecked = false;
        NotchSlider.Value = 1000;
        AutoNotchSwitch.IsChecked = false;
        AutoNotchSlider.Value = 50;
        _compressorEnabled = false;
        _compressorThresholdDb = -18.0;
        _compressorRatio = 4.0;
        _compressorAttackMs = 10.0;
        _compressorReleaseMs = 150.0;
        CompressorSwitch.IsChecked = false;
        CompressorThresholdSlider.Value = -18;
        CompressorRatioSlider.Value = 4;
        CompressorAttackSlider.Value = 10;
        CompressorReleaseSlider.Value = 150;
        UpdateCompressorUi();
        _muted = false;
        _scanAudioMuted = false;
        MuteToggle.IsChecked = false;
        _audioExclusiveMode = false;
        _audioLatencyMs = AudioOutputPolicy.SharedLatencyMs;
        _audioJitterBufferMs = AudioOutputPolicy.SharedBufferMs;
        _audioOutputSampleRate = AudioOutputPolicy.DefaultSampleRateHz;
        _audioChannelMode = AudioChannelMode.Stereo;
        _audioChannelMapping = AudioChannelMapping.Stereo;
        _audioBufferError = string.Empty;
        AudioSampleRateCombo.SelectedIndex = 1;
        AudioExclusiveSwitch.IsChecked = false;
        AudioChannelModeCombo.SelectedIndex = 0;
        AudioChannelMappingCombo.SelectedIndex = 0;
        AudioLatencyBox.Text = _audioLatencyMs.ToString(CultureInfo.InvariantCulture);
        AudioJitterBufferBox.Text = _audioJitterBufferMs.ToString(CultureInfo.InvariantCulture);
        UpdateAudioOutputUi();
        RecordToggle.IsChecked = false;
        _recordFormat = RecordingFormat.Wav;
        _recordFormatHintText = string.Empty;
        _recordFormatHintIsError = false;
        RecordFormatCombo.SelectedIndex = 0;
        UpdateRecordFormatUi();
        _recordScheduleEnabled = false;
        _recordScheduleStartMinutes = RecordSchedulePolicy.DefaultStartMinutes;
        _recordScheduleStopMinutes = RecordSchedulePolicy.DefaultStopMinutes;
        _recordScheduleWasInWindow = false;
        _scheduledRecordingActive = false;
        _recordScheduleError = string.Empty;
        _recordScheduleHintText = string.Empty;
        _recordScheduleHintIsError = false;
        RecordScheduleStartBox.Text = RecordSchedulePolicy.FormatTime(_recordScheduleStartMinutes);
        RecordScheduleStopBox.Text = RecordSchedulePolicy.FormatTime(_recordScheduleStopMinutes);
        RecordScheduleSwitch.IsChecked = false;
        UpdateRecordScheduleUi(DateTime.Now);
        _recordSplitMode = RecordingSplitMode.None;
        _recordSplitDurationSeconds = RecordingSplitPolicy.DefaultDurationSeconds;
        _recordSplitSizeMb = RecordingSplitPolicy.DefaultSizeMb;
        _recordSplitError = string.Empty;
        _recordSplitHintText = string.Empty;
        _recordSplitHintIsError = false;
        RecordSplitModeCombo.SelectedIndex = 0;
        RecordSplitValueBox.Text = _recordSplitDurationSeconds.ToString(CultureInfo.InvariantCulture);
        UpdateRecordSplitUi();
        _iqRecording = false;
        _iqPlaybackActive = false;
        _lastIqRecordPath = null;
        _iqPlaybackPath = null;
        UpdateIqUi();
        ScanToggle.IsChecked = false;
        _scanDwellMs = ScanDwellPolicy.DefaultDwellMs;
        _scanResumeDelayMs = ScanResumePolicy.DefaultResumeDelayMs;
        _scanHoldingSignal = false;
        _scanResumeAt = null;
        ScanDwellSlider.Value = _scanDwellMs;
        ScanResumeSlider.Value = _scanResumeDelayMs;
        _scanSkipRanges.Clear();
        _scanMode = ScanMode.Pause;
        _scanAutoThreshold = false;
        _autoScanThresholdDbfs = ScanThresholdPolicy.DefaultThresholdDbfs;
        _autoScanNoiseFloorDbfs = -100.0;
        _scanRanges.Clear();
        _memoryBanks.Clear();
        _activeScanRange = null;
        _activeMemoryBank = null;
        _scanBankIndex = 0;
        _scanSourceKey = "band";
        _priorityEnabled = false;
        _priorityFrequencyHz = PriorityPolicy.DefaultFrequencyHz;
        _priorityIntervalMs = PriorityPolicy.DefaultIntervalMs;
        _priorityChecking = false;
        ScanModeCombo.SelectedIndex = 1;
        AutoThresholdSwitch.IsChecked = false;
        PrioritySwitch.IsChecked = false;
        UpdateAutoThresholdSummary();
        UpdateScanTimingUi();
        UpdateScanSkipSummary();
        UpdatePriorityUi();
        RebuildScanSources();
        ModeWfm.IsChecked = true;
        _pinnedDeviceSerial = string.Empty;
        InitializeReceiverSelectors();
        UpdateDeviceSerialPinUi();

        UpdateBandwidthLabel();
        UpdateSsbPassbandUi();
        UpdateCwUi();
        UpdateFmStereoUi();
        UpdateRdsUi();
        UpdateSquelchLabel();
        UpdateVolumeLabel();
        UpdatePpmLabel();
        UpdateGainUi();
        UpdateGainStageUi();
        UpdateGainTableUi();
        UpdateScanInfo();
        UpdateFrequencyReadouts(_currentCenter, _currentVfo);
        UpdateSpectrumInfo();
        UpdateUiState();

        ApplyDisplayAppearance();
        Display.ClearTraces();
        UpdateSignalScaleUi();
        UpdateSignalSensitivityLabel();
        UpdateSignalDisplay(_lastSignalDbfs);
        UpdateNoiseReductionLabels();
        ApplyNoiseReduction();
        UpdateEqualizerUi();
        ApplyEqualizer();
        UpdateOffsetTuningLabel();
        UpdateDcOffsetUi();
        InitializeToneSquelchCombos();
        _updatingToneSquelch = true;
        _squelchMode = SquelchMode.Level;
        _ctcssToneHz = 100.0;
        _dcsCode = "023";
        _dcsPolarity = DcsPolarity.Normal;
        _detectedDcsInverted = false;
        _scanToneFilterEnabled = true;
        _toneScanDurationSeconds = 6;
        SquelchModeCombo.SelectedIndex = 1;
        SelectCtcssTone(_ctcssToneHz);
        SelectDcsCode(_dcsCode);
        SelectDcsPolarity(_dcsPolarity);
        if (ToneScanDurationBox != null) ToneScanDurationBox.Text = "6";
        if (ScanToneFilterSwitch != null) ScanToneFilterSwitch.IsChecked = true;
        ToneSquelchPanel.Visibility = Visibility.Collapsed;
        ToneDetectedText.Text = "Tone detected: —";
        ToneSquelchHint.Text = "Tone squelch off";
        _updatingToneSquelch = false;
        _updatingRepeater = true;
        _repeaterShift = RepeaterShiftMode.Simplex;
        _repeaterOffsetHz = RepeaterShiftPolicy.DefaultOffsetHz;
        RepeaterShiftCombo.SelectedIndex = 0;
        RepeaterOffsetBox.Text = "600";
        UpdateRepeaterUi();
        _updatingRepeater = false;
        _bandwidthMarkersEnabled = true;
        BandwidthMarkersSwitch.IsChecked = true;
        BandwidthMarkersValue.Text = "On";
        _waterfallCustomMap = string.Empty;
        Display.SetMarkers(null, null);
        Display.SetBandwidthMarkersEnabled(true);
        UpdateMarkerSummary();
        _scanHistoryLogEnabled = false;
        _scanHistoryEntries.Clear();
        _startupProfileMissingWarning = string.Empty;
        _profileAutoSelectByBand = false;
        _profileAutoSelectBySerial = false;
        _controlPtt = false;
        _controlRitEnabled = false;
        _controlRitOffsetHz = 0;
        _controlSplit = false;
        ScanHistoryList.ItemsSource = null;
        SetScanHistorySwitch(false);
        ScanHistoryStatusText.Text = "Not logging scan history";
        _scheduledActions = new List<ScheduledAction>();
        _scheduledActionFired.Clear();
        _startupProfile = string.Empty;
        _controlApiEnabled = false;
        _tciEnabled = false;
        _catEnabled = false;
        _controlApiPort = 7356;
        _tciPort = 50001;
        _catPort = 4532;
        _controlToken = string.Empty;
        _controlInterfaceError = string.Empty;
        ControlApiSwitch.IsChecked = false;
        TciSwitch.IsChecked = false;
        CatSwitch.IsChecked = false;
        ControlApiPortBox.Text = "7356";
        TciPortBox.Text = "50001";
        CatPortBox.Text = "4532";
        ControlTokenBox.Text = string.Empty;
        ControlInterfacesStatusText.Text = "Control interfaces off";
        _initializing = false;
    }

    private void InitializeReceiverSelectors()
    {
        _selectedManufacturer = SdrReceiverCatalog.Default.Manufacturer;
        _selectedModelId = SdrReceiverCatalog.Default.Id;
        ManufacturerCombo.ItemsSource = SdrReceiverCatalog.Manufacturers;
        ManufacturerCombo.SelectedItem = _selectedManufacturer;
        var models = SdrReceiverCatalog.ForManufacturer(_selectedManufacturer);
        ModelCombo.ItemsSource = models;
        ModelCombo.DisplayMemberPath = "Model";
        ModelCombo.SelectedItem = models.First(model => model.Id == _selectedModelId);
    }

    private void BuildBandButtons()
    {
        BandsPanel.Children.Clear();
        for (var i = 0; i < _bandPresets.Count; i++)
        {
            var preset = _bandPresets[i];
            var nameText = new TextBlock
            {
                Text = preset.Name,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
            };
            nameText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            var rangeText = new TextBlock
            {
                Text = preset.RangeLabel,
                FontSize = 9.5,
                Margin = new Thickness(0, 1, 0, 0),
            };
            rangeText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            var button = new Button
            {
                Style = (Style)FindResource("BandButton"),
                Tag = i,
                Content = new StackPanel
                {
                    Children = { nameText, rangeText },
                },
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(button, $"BandButton{i}");
            System.Windows.Automation.AutomationProperties.SetName(button, $"{preset.Name} {preset.RangeLabel}");
            System.Windows.Automation.AutomationProperties.SetHelpText(button, $"Tune to {preset.Name} ({preset.RangeLabel}) with {FormatStep(preset.StepHz)} step.");
            button.Click += BandButton_Click;
            BandsPanel.Children.Add(button);
        }
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        InitializeTrayIcon();
        LoadSettings();
        ApplyCommandLineOverrides();
        _watchdogTimer?.Start();
        _recoveryTimer?.Start();
        RefreshAudioDevices();
        RefreshDevices(showToast: true);
        InitializeReceiverProfileSwap();
        if (_devices.Count > 0 && _selectedDeviceIndex >= 0)
        {
            StartReceiver();
        }
        else
        {
            UpdateUiState();
        }

        WriteRecoveryCheckpoint();
        if (App.RecoveredSnapshot != null)
        {
            var recovered = App.RecoveredSnapshot;
            App.RecoveredSnapshot = null;
            _lastRecoveredAt = recovered.SavedAt;
            AppLog.Info($"Crash recovery: restored checkpoint saved at {recovered.SavedAt:O}");
            ShowToast("Recovered state after unexpected exit");
        }

        ApplyControlInterfaces(showToast: false, save: false);
        _startupComplete = true;
        if (HeadlessMode)
        {
            AppLog.Info("Headless mode: hiding main window");
            MinimizeToTray();
        }
        StartCommandLineExitTimer();
    }

    private void ApplyCommandLineOverrides()
    {
        var options = CommandLineRuntime.Options;
        if (options.Mode.HasValue)
        {
            var mode = options.Mode.Value;
            _autoModeEnabled = false;
            AutoModeSwitch.IsChecked = false;
            UpdateAutoModeUi();
            _currentMode = mode;
            SetModeRadio(mode);
            ConfigureBandwidthForMode(mode, null);
            AppLog.Info($"Applied command-line mode: {mode}");
        }

        if (options.StartFrequencyHz.HasValue)
        {
            var frequencyHz = Math.Clamp(options.StartFrequencyHz.Value, MinFrequency, MaxFrequency);
            ApplyTuneTo(frequencyHz);
            AppLog.Info(string.Create(CultureInfo.InvariantCulture,
                $"Applied command-line start frequency: {frequencyHz / 1e6:F6} MHz"));
        }
    }

    private void StartCommandLineExitTimer()
    {
        var seconds = CommandLineRuntime.Options.ExitAfterSeconds;
        if (!seconds.HasValue) return;
        _exitAfterTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds.Value) };
        _exitAfterTimer.Tick += (_, _) =>
        {
            _exitAfterTimer?.Stop();
            AppLog.Info($"Auto-exit after {seconds.Value} seconds");
            SuppressExitConfirmation = true;
            Close();
        };
        _exitAfterTimer.Start();
        AppLog.Info($"Auto-exit timer started for {seconds.Value} seconds");
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_exitConfirmed && !SuppressExitConfirmation)
        {
            var message = _recording
                ? "Exit AetherSDR? The current recording will be stopped and saved."
                : _running
                    ? "Exit AetherSDR? The receiver will stop and audio will end."
                    : "Exit AetherSDR?";
            if (!ConfirmDialog.Show(this, "Exit AetherSDR?", message, "Exit"))
            {
                e.Cancel = true;
                return;
            }

            _exitConfirmed = true;
        }

        _shuttingDown = true;
        _exitAfterTimer?.Stop();
        _watchdogTimer?.Stop();
        _recoveryTimer?.Stop();
        AppLog.Info("Main window closing");
        SaveSettings();
        if (string.IsNullOrEmpty(CommandLineRuntime.Options.ProfilePath)) CrashRecoveryStore.Clear();
        CloseCwDecoderWindowForShutdown();
        CloseDetachedWindowsForShutdown();
        _uiTimer.Stop();
        _ppmTimer.Stop();
        _toastTimer.Stop();
        _monitorLayoutTimer.Stop();
        StopSignalHistoryLog();
        StopScanHistoryLog(showToast: false, updateSwitch: false);
        _controlServerHost.Dispose();
        DisposeTrayIcon();
        _engine.Dispose();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
        {
            HwndSource.FromHwnd(handle)?.AddHook(WindowMessageHook);
        }
    }

    private IntPtr WindowMessageHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WmEnterSizeMove = 0x0231;
        const int WmExitSizeMove = 0x0232;
        if (message == WmEnterSizeMove)
        {
            _inSizeMove = true;
        }
        else if (message == WmExitSizeMove)
        {
            _inSizeMove = false;
            OnWindowMoveCompleted();
        }

        return IntPtr.Zero;
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized)
        {
            AppLog.Info("Window minimized: minimizing to tray");
            MinimizeToTray();
            return;
        }

        HandleWindowGeometryChanged();
    }

    private void Window_LocationChanged(object? sender, EventArgs e) => HandleWindowGeometryChanged();

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e) => HandleWindowGeometryChanged();

    private void MonitorLayoutTimer_Tick(object? sender, EventArgs e)
    {
        _monitorLayoutTimer.Stop();
        if (_inSizeMove) return;
        OnWindowMoveCompleted();
    }

    private void HandleWindowGeometryChanged()
    {
        if (_initializing || _applyingMonitorLayout || _miniMode || _fullScreen) return;
        if (WindowState == WindowState.Minimized) return;
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        if (!MonitorLayoutInterop.TryCaptureLayout(handle, out var monitor, out var layout)) return;

        if (!string.Equals(_trackedMonitorId, monitor.DeviceId, StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrEmpty(_trackedMonitorId) && _trackedLayout != null)
            {
                _monitorLayouts[_trackedMonitorId] = _trackedLayout;
            }

            _trackedMonitorId = monitor.DeviceId;
            _trackedLayout = layout;
            _lastMonitorId = monitor.DeviceId;
            _pendingMonitorLayoutApply = true;
            _monitorLayoutTimer.Stop();
            _monitorLayoutTimer.Start();
            return;
        }

        _trackedLayout = layout;
        _lastMonitorId = monitor.DeviceId;
        if (_pendingMonitorLayoutApply && !_inSizeMove)
        {
            _monitorLayoutTimer.Stop();
            _monitorLayoutTimer.Start();
        }
    }

    private void OnWindowMoveCompleted()
    {
        if (_initializing || _applyingMonitorLayout || _miniMode || _fullScreen) return;
        if (!_pendingMonitorLayoutApply) return;
        _pendingMonitorLayoutApply = false;
        _monitorLayoutTimer.Stop();

        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        if (!MonitorLayoutInterop.TryGetMonitorForWindow(handle, out var monitor)) return;
        if (!string.Equals(_trackedMonitorId, monitor.DeviceId, StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrEmpty(_trackedMonitorId) && _trackedLayout != null)
            {
                _monitorLayouts[_trackedMonitorId] = _trackedLayout;
            }

            _trackedMonitorId = monitor.DeviceId;
        }

        if (_monitorLayouts.TryGetValue(monitor.DeviceId, out var saved))
        {
            var bounds = MonitorLayoutInterop.ClampToWorkArea(saved, monitor);
            ApplyWindowPlacement(bounds, saved.Maximized, monitor);
        }
        else if (MonitorLayoutInterop.TryCaptureLayout(handle, out _, out var current))
        {
            _trackedLayout = current;
            _lastMonitorId = monitor.DeviceId;
            _monitorLayouts[monitor.DeviceId] = current;
        }
    }

    private bool TryRestoreMonitorLayout(out bool maximized)
    {
        maximized = false;
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return false;

        MonitorInfo monitor;
        MonitorLayout? layout = null;
        if (!string.IsNullOrWhiteSpace(_lastMonitorId) &&
            MonitorLayoutInterop.TryGetMonitorById(_lastMonitorId, out monitor))
        {
            _monitorLayouts.TryGetValue(_lastMonitorId, out layout);
        }
        else if (MonitorLayoutInterop.TryGetPrimaryMonitor(out monitor))
        {
            _monitorLayouts.TryGetValue(monitor.DeviceId, out layout);
            if (layout != null) _lastMonitorId = monitor.DeviceId;
        }
        else
        {
            return false;
        }

        if (layout == null) return false;
        var bounds = MonitorLayoutInterop.ClampToWorkArea(layout, monitor);
        ApplyWindowPlacement(bounds, layout.Maximized, monitor);
        maximized = layout.Maximized;
        return true;
    }

    private void ApplyWindowPlacement(PixelRect bounds, bool maximized, MonitorInfo monitor)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        _applyingMonitorLayout = true;
        try
        {
            if (WindowState != WindowState.Normal)
            {
                WindowState = WindowState.Normal;
            }

            MonitorLayoutInterop.MoveWindow(handle, bounds);
            _trackedMonitorId = monitor.DeviceId;
            _lastMonitorId = monitor.DeviceId;
            _trackedLayout = new MonitorLayout(
                monitor.DeviceId,
                bounds.Left,
                bounds.Top,
                bounds.Width,
                bounds.Height,
                maximized);
            _monitorLayouts[monitor.DeviceId] = _trackedLayout;
            if (maximized)
            {
                WindowState = WindowState.Maximized;
            }
        }
        finally
        {
            _applyingMonitorLayout = false;
        }
    }

    private void CaptureCurrentLayoutCandidate()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        if (WindowState == WindowState.Minimized) return;
        if (!MonitorLayoutInterop.TryCaptureLayout(handle, out var monitor, out var layout)) return;
        if (!string.Equals(_trackedMonitorId, monitor.DeviceId, StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrEmpty(_trackedMonitorId) && _trackedLayout != null)
            {
                _monitorLayouts[_trackedMonitorId] = _trackedLayout;
            }

            _trackedMonitorId = monitor.DeviceId;
        }

        _trackedLayout = layout;
        _lastMonitorId = monitor.DeviceId;
    }

    private void SaveTrackedLayout()
    {
        if (string.IsNullOrEmpty(_trackedMonitorId) || _trackedLayout == null) return;
        _monitorLayouts[_trackedMonitorId] = _trackedLayout;
        _lastMonitorId = _trackedMonitorId;
    }

    private void InitializeTrayIcon()
    {
        if (_trayIcon != null) return;
        try
        {
            var menu = new System.Windows.Forms.ContextMenuStrip();
            var showItem = new System.Windows.Forms.ToolStripMenuItem("Show AetherSDR");
            showItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(RestoreFromTray));
            var miniItem = new System.Windows.Forms.ToolStripMenuItem("Mini mode");
            miniItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
            {
                RestoreFromTray();
                SetMiniMode(!_miniMode);
            }));
            var topItem = new System.Windows.Forms.ToolStripMenuItem("Always on top");
            topItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() => SetAlwaysOnTop(!Topmost)));
            var fullItem = new System.Windows.Forms.ToolStripMenuItem("Full screen");
            fullItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
            {
                RestoreFromTray();
                SetFullScreen(!_fullScreen);
            }));
            var exitItem = new System.Windows.Forms.ToolStripMenuItem("Exit");
            exitItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(Close));
            menu.Items.Add(showItem);
            menu.Items.Add(miniItem);
            menu.Items.Add(topItem);
            menu.Items.Add(fullItem);
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add(exitItem);
            _trayMiniItem = miniItem;
            _trayTopItem = topItem;
            _trayFullItem = fullItem;
            _trayIcon = new System.Windows.Forms.NotifyIcon
            {
                Icon = LoadTrayIcon(),
                Text = "AetherSDR — RTL-SDR Receiver",
                Visible = true,
                ContextMenuStrip = menu,
            };
            _trayIcon.DoubleClick += (_, _) => Dispatcher.BeginInvoke(new Action(RestoreFromTray));
            _trayIcon.MouseClick += (_, args) =>
            {
                if (args.Button == System.Windows.Forms.MouseButtons.Left)
                {
                    Dispatcher.BeginInvoke(new Action(RestoreFromTray));
                }
            };
            UpdateTrayMenuState();
        }
        catch
        {
            // Tray icon is optional; never block startup.
        }
    }

    private static System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/aether.ico"));
            if (resource?.Stream != null)
            {
                using var stream = resource.Stream;
                return new System.Drawing.Icon(stream);
            }
        }
        catch
        {
            // Fall through to the executable icon.
        }

        try
        {
            var path = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(path))
            {
                var icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
                if (icon != null) return icon;
            }
        }
        catch
        {
            // Fall through to the system icon.
        }

        return System.Drawing.SystemIcons.Application;
    }

    private void DisposeTrayIcon()
    {
        if (_trayIcon == null) return;
        try
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        catch
        {
            // Best-effort cleanup.
        }
        _trayIcon = null;
    }

    private void UpdateTrayMenuState()
    {
        if (_trayMiniItem != null) _trayMiniItem.Checked = _miniMode;
        if (_trayTopItem != null) _trayTopItem.Checked = Topmost;
        if (_trayFullItem != null) _trayFullItem.Checked = _fullScreen;
    }

    private void MinimizeToTray()
    {
        AppLog.Info("MinimizeToTray invoked");
        if (_trayIcon == null) InitializeTrayIcon();
        if (_trayIcon != null) _trayIcon.Visible = true;
        ShowInTaskbar = false;
        Hide();
        UpdateDetachedWindowVisibility();
    }

    private void RestoreFromTray()
    {
        if (!IsVisible) Show();
        ShowInTaskbar = true;
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Focus();
        UpdateDetachedWindowVisibility();
    }

    private void ViewButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = ViewButton.ContextMenu;
        if (menu == null) return;
        UpdateViewMenuState();
        menu.PlacementTarget = ViewButton;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void ViewMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu menu) UiFontScale.ApplyToElement(menu);
        UpdateViewMenuState();
    }

    private void UpdateViewMenuState()
    {
        RebuildPanelLayoutsMenu();
        var menu = ViewButton.ContextMenu;
        if (menu == null) return;
        foreach (var item in menu.Items)
        {
            if (item is not MenuItem menuItem) continue;
            switch (menuItem.Header?.ToString())
            {
                case "Mini mode":
                    menuItem.IsChecked = _miniMode;
                    break;
                case "Always on top":
                    menuItem.IsChecked = Topmost;
                    break;
                case "Full screen":
                    menuItem.IsChecked = _fullScreen;
                    break;
                case "Theme":
                    foreach (var themeItem in menuItem.Items)
                    {
                        if (themeItem is MenuItem themeMenuItem)
                        {
                            themeMenuItem.IsChecked = string.Equals(
                                themeMenuItem.Header?.ToString(),
                                ThemeManager.DisplayName(_theme),
                                StringComparison.OrdinalIgnoreCase);
                        }
                    }
                    break;
                case "Accent color":
                    foreach (var accentItem in menuItem.Items)
                    {
                        if (accentItem is MenuItem accentMenuItem &&
                            accentMenuItem.Tag is string accentTag &&
                            Enum.TryParse<AppAccent>(accentTag, out var accent))
                        {
                            accentMenuItem.IsChecked = accent == _accent;
                        }
                    }
                    break;
                case "Panels":
                    foreach (var panelItem in menuItem.Items)
                    {
                        if (panelItem is MenuItem panelMenuItem &&
                            panelMenuItem.Tag is string panelKey &&
                            _panelVisible.TryGetValue(panelKey, out var panelShown))
                        {
                            panelMenuItem.IsChecked = panelShown;
                        }
                    }
                    break;
                case "Detached windows":
                    foreach (var detachedItem in menuItem.Items)
                    {
                        if (detachedItem is MenuItem detachedMenuItem &&
                            detachedMenuItem.Tag is string panelId &&
                            _detachablePanels.ContainsKey(panelId))
                        {
                            detachedMenuItem.IsChecked = IsPanelDetached(panelId);
                        }
                    }
                    break;
                case "Mouse wheel":
                    foreach (var wheelItem in menuItem.Items)
                    {
                        if (wheelItem is MenuItem wheelMenuItem &&
                            wheelMenuItem.Tag is string wheelTag &&
                            Enum.TryParse<WheelBehavior>(wheelTag, out var wheelMode))
                        {
                            wheelMenuItem.IsChecked = wheelMode == _wheelMode;
                        }
                    }
                    break;
                case "Status bar":
                    foreach (var statusItem in menuItem.Items)
                    {
                        if (statusItem is MenuItem statusMenuItem &&
                            statusMenuItem.Tag is string statusKey &&
                            _statusVisible.TryGetValue(statusKey, out var statusShown))
                        {
                            statusMenuItem.IsChecked = statusShown;
                        }
                    }
                    break;
                case "High-DPI scaling":
                    foreach (var dpiItem in menuItem.Items)
                    {
                        if (dpiItem is not MenuItem dpiMenuItem) continue;
                        if (dpiMenuItem.Tag is string dpiTag &&
                            Enum.TryParse<DpiAwarenessMode>(dpiTag, out var dpiMode))
                        {
                            dpiMenuItem.IsChecked = dpiMode == _dpiAwareness;
                        }
                        else if (string.Equals(dpiMenuItem.Header?.ToString(), "Restart to apply", StringComparison.Ordinal))
                        {
                            dpiMenuItem.IsEnabled = _dpiAwareness != DpiAwareness.ActiveMode;
                        }
                    }
                    break;
                case "Font scale":
                    foreach (var fontItem in menuItem.Items)
                    {
                        if (fontItem is MenuItem fontMenuItem &&
                            fontMenuItem.Tag is string fontTag &&
                            int.TryParse(fontTag, out var fontPercent))
                        {
                            fontMenuItem.IsChecked = fontPercent == _fontScalePercent;
                        }
                    }
                    break;
            }
        }
    }

    private void LogsButton_Click(object sender, RoutedEventArgs e) => OpenLoggingDialog();

    private void AboutButton_Click(object sender, RoutedEventArgs e) => AboutDialog.Show(this);

    private void LoggingDialogMenuItem_Click(object sender, RoutedEventArgs e) => OpenLoggingDialog();

    private void OpenLoggingDialog()
    {
        var result = LoggingDialog.Show(this, _logLevel, _logRotationSizeMb, _logMaxFiles);
        if (result == null) return;
        _logLevel = LogPolicy.NormalizeLevel(result.Level);
        _logRotationSizeMb = LogPolicy.NormalizeRotationSizeMb(result.RotationSizeMb);
        _logMaxFiles = LogPolicy.NormalizeMaxFiles(result.MaxFiles);
        ApplyLoggingConfiguration();
        AppLog.Info($"Logging configured: {LogPolicy.FormatSummary(_logLevel, _logRotationSizeMb, _logMaxFiles)}");
        ShowToast($"Logging: {LogPolicy.FormatSummary(_logLevel, _logRotationSizeMb, _logMaxFiles)}");
    }

    private void ApplyLoggingConfiguration()
    {
        AppLog.Configure(_logLevel, _logRotationSizeMb, _logMaxFiles);
    }

    private void MiniModeMenuItem_Click(object sender, RoutedEventArgs e) => SetMiniMode(!_miniMode);

    private void AlwaysOnTopMenuItem_Click(object sender, RoutedEventArgs e) => SetAlwaysOnTop(!Topmost);

    private void FullScreenMenuItem_Click(object sender, RoutedEventArgs e) => SetFullScreen(!_fullScreen);

    private void MinimizeToTrayMenuItem_Click(object sender, RoutedEventArgs e) => MinimizeToTray();

    private void SetAlwaysOnTop(bool enabled, bool showToast = true)
    {
        Topmost = enabled;
        foreach (var window in _detachedWindows.Values)
        {
            window.Topmost = enabled;
        }
        UpdateViewMenuState();
        UpdateTrayMenuState();
        UpdateMiniView();
        if (showToast) ShowToast(enabled ? "Always on top enabled" : "Always on top disabled");
    }

    private void ThemeMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } && Enum.TryParse<AppTheme>(tag, out var theme))
        {
            ApplyTheme(theme);
        }
    }

    private void ApplyTheme(AppTheme theme, bool showToast = true)
    {
        _theme = theme;
        ThemeManager.Apply(theme, _accent);
        DwmInterop.ApplyTheme(this, theme);
        foreach (var window in _detachedWindows.Values)
        {
            DwmInterop.ApplyTheme(window, theme);
        }
        Display.ApplyTheme();
        SignalMeter.ApplyTheme();
        UpdateViewMenuState();
        UpdateUiState();
        UpdateMiniView();
        if (showToast) ShowToast($"Theme: {ThemeManager.DisplayName(theme)}");
    }

    private void AccentMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } && Enum.TryParse<AppAccent>(tag, out var accent))
        {
            ApplyAccent(accent);
        }
    }

    private void ApplyAccent(AppAccent accent, bool showToast = true)
    {
        _accent = accent;
        ThemeManager.ApplyAccent(accent);
        UpdateViewMenuState();
        UpdateUiState();
        UpdateMiniView();
        if (showToast) ShowToast($"Accent: {ThemeManager.DisplayAccentName(accent)}");
    }

    private void PanelMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string key } && _panelVisible.ContainsKey(key))
        {
            if (_panelIdByVisibilityKey.TryGetValue(key, out var detachedId) && IsPanelDetached(detachedId))
            {
                ShowToast($"{key} is detached in its own window");
                return;
            }
            _panelVisible[key] = !_panelVisible[key];
            ApplyPanelVisibility();
            UpdateViewMenuState();
            ShowToast($"{key} panel {(_panelVisible[key] ? "shown" : "hidden")}");
        }
    }

    private void ShowAllPanelsMenuItem_Click(object sender, RoutedEventArgs e)
    {
        foreach (var key in _panelVisible.Keys.ToArray())
        {
            _panelVisible[key] = true;
        }

        ApplyPanelVisibility();
        UpdateViewMenuState();
        ShowToast("All panels shown");
    }

    private void ApplyPanelVisibility()
    {
        ApplyCardVisibility(FrequencyCard, "Frequency", "Frequency");
        ApplyCardVisibility(DemodulationCard, "Demodulation", "Demodulation");
        ApplyCardVisibility(NoiseReductionCard, "NoiseReduction", "Noise reduction");
        ApplyCardVisibility(CompressorCard, "Compressor", "Compressor");
        ApplyCardVisibility(AudioCard, "Audio", "Audio");
        ApplyCardVisibility(HardwareCard, "Hardware", "Hardware");
        ApplyCardVisibility(BandPresetsCard, "BandPresets", "Band presets");
        ApplyCardVisibility(BandScannerCard, "BandScanner", "Band scanner");
        ApplyCardVisibility(DisplayControlsPanel, "DisplayControls", "Display controls");
        if (_fullScreen) return;

        var anyLeft = IsPanelDockedAndVisible("Frequency", "Frequency") ||
                      IsPanelDockedAndVisible("Demodulation", "Demodulation") ||
                      IsPanelDockedAndVisible("NoiseReduction", "Noise reduction") ||
                      IsPanelDockedAndVisible("Compressor", "Compressor") ||
                      IsPanelDockedAndVisible("Audio", "Audio");
        var anyRight = IsPanelDockedAndVisible("Hardware", "Hardware") ||
                       IsPanelDockedAndVisible("BandPresets", "Band presets") ||
                       IsPanelDockedAndVisible("BandScanner", "Band scanner");
        LeftPanel.Visibility = anyLeft ? Visibility.Visible : Visibility.Collapsed;
        LeftColumn.MinWidth = anyLeft ? PanelLayoutPresetStore.MinPanelWidth : 0;
        LeftColumn.MaxWidth = anyLeft ? PanelLayoutPresetStore.MaxPanelWidth : double.PositiveInfinity;
        LeftColumn.Width = new GridLength(anyLeft ? _leftPanelWidth : 0);
        LeftSplitterColumn.Width = new GridLength(anyLeft ? 10 : 0);
        LeftSplitter.Visibility = anyLeft ? Visibility.Visible : Visibility.Collapsed;
        RightPanel.Visibility = anyRight ? Visibility.Visible : Visibility.Collapsed;
        RightColumn.MinWidth = anyRight ? PanelLayoutPresetStore.MinPanelWidth : 0;
        RightColumn.MaxWidth = anyRight ? PanelLayoutPresetStore.MaxPanelWidth : double.PositiveInfinity;
        RightColumn.Width = new GridLength(anyRight ? _rightPanelWidth : 0);
        RightSplitterColumn.Width = new GridLength(anyRight ? 10 : 0);
        RightSplitter.Visibility = anyRight ? Visibility.Visible : Visibility.Collapsed;
        CenterColumn.Width = new GridLength(1, GridUnitType.Star);
        DetachedSpectrumPlaceholder.Visibility = IsPanelDetached("Spectrum") ? Visibility.Visible : Visibility.Collapsed;
        DisplayControlsPanel.Visibility = IsPanelDetached("DisplayControls")
            ? Visibility.Visible
            : PanelVisibility("Display controls");
    }

    private void ApplyCardVisibility(FrameworkElement element, string panelId, string visibilityKey)
    {
        element.Visibility = IsPanelDetached(panelId) ? Visibility.Visible : PanelVisibility(visibilityKey);
    }

    private bool IsPanelDockedAndVisible(string panelId, string visibilityKey) =>
        !IsPanelDetached(panelId) &&
        _panelVisible.TryGetValue(visibilityKey, out var visible) &&
        visible;

    private Visibility PanelVisibility(string key) =>
        _panelVisible.TryGetValue(key, out var visible) && visible ? Visibility.Visible : Visibility.Collapsed;

    private void PanelSplitter_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        UpdatePanelWidthsFromColumns();
        ApplyPanelVisibility();
    }

    private void UpdatePanelWidthsFromColumns()
    {
        if (_fullScreen) return;
        if (LeftColumn.Width.IsAbsolute && LeftColumn.Width.Value > 0)
        {
            _leftPanelWidth = PanelLayoutPresetStore.NormalizeWidth(LeftColumn.Width.Value, _leftPanelWidth);
        }

        if (RightColumn.Width.IsAbsolute && RightColumn.Width.Value > 0)
        {
            _rightPanelWidth = PanelLayoutPresetStore.NormalizeWidth(RightColumn.Width.Value, _rightPanelWidth);
        }
    }

    private void RebuildPanelLayoutsMenu()
    {
        if (PanelLayoutsMenu == null) return;
        foreach (var item in _panelLayoutPresetMenuItems)
        {
            PanelLayoutsMenu.Items.Remove(item);
        }

        _panelLayoutPresetMenuItems.Clear();
        if (PanelLayoutsSavedSeparator != null)
        {
            PanelLayoutsSavedSeparator.Visibility = _panelLayoutPresets.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        for (var i = 0; i < _panelLayoutPresets.Count; i++)
        {
            var preset = _panelLayoutPresets[i];
            var item = new MenuItem
            {
                Header = preset.Name,
                Tag = preset,
                ToolTip = $"Restore saved panel layout '{preset.Name}'",
            };
            item.Click += SavedPanelLayoutMenuItem_Click;
            PanelLayoutsMenu.Items.Insert(1 + i, item);
            _panelLayoutPresetMenuItems.Add(item);
        }
    }

    private void DefaultPanelLayoutMenuItem_Click(object sender, RoutedEventArgs e) => ApplyDefaultPanelLayout();

    private void ApplyDefaultPanelLayout()
    {
        foreach (var key in _panelVisible.Keys.ToArray())
        {
            _panelVisible[key] = true;
        }

        _leftPanelWidth = PanelLayoutPresetStore.DefaultLeftPanelWidth;
        _rightPanelWidth = PanelLayoutPresetStore.DefaultRightPanelWidth;
        RedockAllDetachedPanels();
        _detachedPanelLayouts.Clear();
        ApplyPanelVisibility();
        UpdateViewMenuState();
        SaveSettings();
        ShowToast("Default layout applied");
    }

    private void SavePanelLayoutMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var defaultName = "Layout 1";
        for (var i = 2; _panelLayoutPresets.Any(preset => string.Equals(preset.Name, defaultName, StringComparison.OrdinalIgnoreCase)); i++)
        {
            defaultName = $"Layout {i}";
        }

        var name = LayoutPresetDialog.Show(this, defaultName);
        if (string.IsNullOrWhiteSpace(name)) return;
        var normalized = PanelLayoutPresetStore.NormalizeName(name);
        var existing = _panelLayoutPresets.FirstOrDefault(preset =>
            string.Equals(preset.Name, normalized, StringComparison.OrdinalIgnoreCase));
        if (existing != null &&
            !ConfirmDialog.Show(this, "Replace panel layout?", $"A layout preset named \"{normalized}\" already exists. Replace it?", "Replace"))
        {
            return;
        }

        var captured = CapturePanelLayoutPreset(normalized);
        if (existing != null)
        {
            _panelLayoutPresets[_panelLayoutPresets.IndexOf(existing)] = captured;
        }
        else
        {
            _panelLayoutPresets.Add(captured);
        }

        SaveSettings();
        RebuildPanelLayoutsMenu();
        UpdateViewMenuState();
        ShowToast($"Layout saved: {normalized}");
    }

    private void DeletePanelLayoutMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (_panelLayoutPresets.Count == 0)
        {
            ShowToast("No saved layouts");
            return;
        }

        var dialog = new PanelLayoutsDialog(_panelLayoutPresets.Select(preset => preset.Name).ToList())
        {
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        dialog.ShowDialog();
        var deleted = dialog.DeletedNames;
        if (deleted.Count == 0) return;
        foreach (var name in deleted)
        {
            _panelLayoutPresets.RemoveAll(preset => string.Equals(preset.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        SaveSettings();
        RebuildPanelLayoutsMenu();
        UpdateViewMenuState();
        ShowToast(deleted.Count == 1 ? $"Layout deleted: {deleted[0]}" : $"{deleted.Count} layouts deleted");
    }

    private void SavedPanelLayoutMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: PanelLayoutPreset preset })
        {
            ApplyPanelLayoutPreset(preset);
        }
    }

    private PanelLayoutPreset CapturePanelLayoutPreset(string name)
    {
        foreach (var id in _detachedWindows.Keys.ToArray())
        {
            CaptureDetachedWindowLayout(id);
        }

        return new PanelLayoutPreset
        {
            Name = PanelLayoutPresetStore.NormalizeName(name),
            ShowFrequencyPanel = _panelVisible["Frequency"],
            ShowDemodulationPanel = _panelVisible["Demodulation"],
            ShowNoiseReductionPanel = _panelVisible["Noise reduction"],
            ShowCompressorPanel = _panelVisible["Compressor"],
            ShowAudioPanel = _panelVisible["Audio"],
            ShowHardwarePanel = _panelVisible["Hardware"],
            ShowBandPresetsPanel = _panelVisible["Band presets"],
            ShowBandScannerPanel = _panelVisible["Band scanner"],
            ShowDisplayControlsPanel = _panelVisible["Display controls"],
            LeftPanelWidth = _leftPanelWidth,
            RightPanelWidth = _rightPanelWidth,
            DetachedPanels = SerializeDetachedPanels(),
            DetachedPanelLayouts = DetachedPanelLayoutStore.Serialize(_detachedPanelLayouts),
        };
    }

    private void ApplyPanelLayoutPreset(PanelLayoutPreset preset)
    {
        var name = PanelLayoutPresetStore.NormalizeName(preset.Name);
        RedockAllDetachedPanels();
        _panelVisible["Frequency"] = preset.ShowFrequencyPanel;
        _panelVisible["Demodulation"] = preset.ShowDemodulationPanel;
        _panelVisible["Noise reduction"] = preset.ShowNoiseReductionPanel;
        _panelVisible["Compressor"] = preset.ShowCompressorPanel;
        _panelVisible["Audio"] = preset.ShowAudioPanel;
        _panelVisible["Hardware"] = preset.ShowHardwarePanel;
        _panelVisible["Band presets"] = preset.ShowBandPresetsPanel;
        _panelVisible["Band scanner"] = preset.ShowBandScannerPanel;
        _panelVisible["Display controls"] = preset.ShowDisplayControlsPanel;
        _leftPanelWidth = PanelLayoutPresetStore.NormalizeWidth(preset.LeftPanelWidth, PanelLayoutPresetStore.DefaultLeftPanelWidth);
        _rightPanelWidth = PanelLayoutPresetStore.NormalizeWidth(preset.RightPanelWidth, PanelLayoutPresetStore.DefaultRightPanelWidth);
        _detachedPanelLayouts = DetachedPanelLayoutStore.Parse(preset.DetachedPanelLayouts);
        ApplyPanelVisibility();
        var targetDetached = ParseDetachedPanelIds(preset.DetachedPanels);
        foreach (var id in DetachedPanelOrder)
        {
            if (targetDetached.Contains(id)) DetachPanel(id, showToast: false);
        }

        ApplyPanelVisibility();
        UpdateViewMenuState();
        SaveSettings();
        ShowToast($"Layout applied: {name}");
    }

    private bool RedockAllDetachedPanels()
    {
        var dockedAny = false;
        foreach (var id in DetachedPanelOrder)
        {
            if (!IsPanelDetached(id) && !_detachedWindows.ContainsKey(id)) continue;
            RedockPanel(id, showToast: false);
            dockedAny = true;
        }

        return dockedAny;
    }

    private HashSet<string> ParseDetachedPanelIds(string? text)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(text)) return ids;
        foreach (var raw in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (_detachablePanels.ContainsKey(raw)) ids.Add(raw);
        }

        return ids;
    }

    private void InitializeDetachablePanels()
    {
        AddDetachablePanel(new DetachablePanel("Spectrum", "Spectrum & waterfall", null, CenterPanel, 1000, 680, 560, 360, false));
        AddDetachablePanel(new DetachablePanel("Frequency", "Frequency", "Frequency", FrequencyCard, 360, 300, 320, 220, true));
        AddDetachablePanel(new DetachablePanel("Demodulation", "Demodulation", "Demodulation", DemodulationCard, 360, 620, 320, 320, true));
        AddDetachablePanel(new DetachablePanel("NoiseReduction", "Noise reduction", "Noise reduction", NoiseReductionCard, 360, 360, 320, 240, true));
        AddDetachablePanel(new DetachablePanel("Compressor", "Compressor", "Compressor", CompressorCard, 360, 420, 320, 280, true));
        AddDetachablePanel(new DetachablePanel("Audio", "Audio", "Audio", AudioCard, 360, 320, 320, 240, true));
        AddDetachablePanel(new DetachablePanel("Hardware", "Hardware", "Hardware", HardwareCard, 380, 760, 340, 360, true));
        AddDetachablePanel(new DetachablePanel("BandPresets", "Band presets", "Band presets", BandPresetsCard, 360, 360, 320, 240, true));
        AddDetachablePanel(new DetachablePanel("BandScanner", "Band scanner", "Band scanner", BandScannerCard, 360, 260, 320, 240, true));
        AddDetachablePanel(new DetachablePanel("DisplayControls", "Display controls", "Display controls", DisplayControlsPanel, 900, 280, 560, 260, true));
    }

    private void AddDetachablePanel(DetachablePanel panel)
    {
        _detachablePanels[panel.Id] = panel;
        if (panel.VisibilityKey != null) _panelIdByVisibilityKey[panel.VisibilityKey] = panel.Id;
        DependencyObject? parent = LogicalTreeHelper.GetParent(panel.Element) ?? VisualTreeHelper.GetParent(panel.Element);
        if (parent == null) return;
        var index = parent is Panel panelParent ? panelParent.Children.IndexOf(panel.Element) : -1;
        _dockedPanelSlots[panel.Id] = new DockedPanelSlot(parent, panel.Element, index);
    }

    private bool IsPanelDetached(string panelId) => _detachedPanelIds.Contains(panelId);

    private void DetachedPanelMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string id } && _detachablePanels.ContainsKey(id))
        {
            if (IsPanelDetached(id) || _detachedWindows.ContainsKey(id)) RedockPanel(id);
            else DetachPanel(id);
        }
    }

    private void DockAllPanelsMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var dockedAny = false;
        foreach (var id in DetachedPanelOrder)
        {
            if (!IsPanelDetached(id) && !_detachedWindows.ContainsKey(id)) continue;
            RedockPanel(id, showToast: false);
            dockedAny = true;
        }

        if (dockedAny)
        {
            ApplyPanelVisibility();
            UpdateViewMenuState();
            ShowToast("All panels docked");
        }
    }

    private void DockSpectrumButton_Click(object sender, RoutedEventArgs e) => RedockPanel("Spectrum");

    private void DetachPanel(string id, bool showToast = true)
    {
        if (!_detachablePanels.TryGetValue(id, out var def)) return;
        if (_detachedWindows.ContainsKey(id)) return;
        if (def.VisibilityKey != null && _panelVisible.TryGetValue(def.VisibilityKey, out var visible) && !visible)
        {
            _panelVisible[def.VisibilityKey] = true;
        }

        if (!RemoveFromDock(def)) return;
        _detachedPanelIds.Add(id);
        var window = new DetachedPanelWindow(
            id,
            def.Title,
            def.Element,
            def.ScrollContent,
            def.Width,
            def.Height,
            def.MinWidth,
            def.MinHeight,
            Icon)
        {
            Owner = this,
            Topmost = Topmost,
            SuppressLayoutCapture = true,
        };
        window.RedockRequested += (_, _) => RedockPanel(id);
        window.PreviewKeyDown += (_, args) => Window_PreviewKeyDown(this, args);
        window.LocationChanged += (_, _) => CaptureDetachedWindowLayout(id);
        window.SizeChanged += (_, _) => CaptureDetachedWindowLayout(id);
        window.StateChanged += (_, _) => CaptureDetachedWindowLayout(id);
        _detachedWindows[id] = window;
        window.Show();
        PositionDetachedWindow(window, id, def);
        Dispatcher.BeginInvoke(new Action(() => window.SuppressLayoutCapture = false), DispatcherPriority.ApplicationIdle);
        ApplyPanelVisibility();
        UpdateViewMenuState();
        UpdateDetachedWindowVisibility();
        if (showToast) ShowToast($"{def.Title} detached");
    }

    private void RedockPanel(string id, bool showToast = true)
    {
        if (!_detachablePanels.TryGetValue(id, out var def)) return;
        if (!_detachedPanelIds.Contains(id) && !_detachedWindows.ContainsKey(id)) return;
        if (_detachedWindows.TryGetValue(id, out var window))
        {
            CaptureDetachedWindowLayout(id);
            _detachedWindows.Remove(id);
            try
            {
                window.ReleaseContent();
                window.CloseForRedock();
            }
            catch
            {
                // Best-effort cleanup of the detached window.
            }
        }

        _detachedPanelIds.Remove(id);
        RestoreToDock(def);
        ApplyPanelVisibility();
        UpdateViewMenuState();
        if (showToast) ShowToast($"{def.Title} docked");
    }

    private bool RemoveFromDock(DetachablePanel def)
    {
        if (!_dockedPanelSlots.TryGetValue(def.Id, out var slot)) return false;
        if (slot.Parent is Panel panel)
        {
            if (panel.Children.Contains(def.Element)) panel.Children.Remove(def.Element);
        }
        else if (slot.Parent is ContentControl contentControl && ReferenceEquals(contentControl.Content, def.Element))
        {
            contentControl.Content = null;
        }
        else if (slot.Parent is Decorator decorator && ReferenceEquals(decorator.Child, def.Element))
        {
            decorator.Child = null;
        }

        return true;
    }

    private void RestoreToDock(DetachablePanel def)
    {
        if (!_dockedPanelSlots.TryGetValue(def.Id, out var slot)) return;
        var element = def.Element;
        if (slot.Parent is Panel panel)
        {
            if (panel.Children.Contains(element)) return;
            var index = Math.Clamp(slot.Index, 0, panel.Children.Count);
            panel.Children.Insert(index, element);
        }
        else if (slot.Parent is ContentControl contentControl)
        {
            if (!ReferenceEquals(contentControl.Content, element)) contentControl.Content = element;
        }
        else if (slot.Parent is Decorator decorator)
        {
            if (!ReferenceEquals(decorator.Child, element)) decorator.Child = element;
        }
    }

    private void CaptureDetachedWindowLayout(string id)
    {
        if (!_detachedWindows.TryGetValue(id, out var window)) return;
        if (window.SuppressLayoutCapture) return;
        if (window.WindowState == WindowState.Minimized) return;
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;
        if (!MonitorLayoutInterop.TryCaptureLayout(hwnd, out _, out var layout)) return;
        _detachedPanelLayouts[id] = new DetachedPanelLayout(
            id,
            layout.MonitorId,
            layout.Left,
            layout.Top,
            layout.Width,
            layout.Height,
            layout.Maximized);
    }

    private void PositionDetachedWindow(DetachedPanelWindow window, string id, DetachablePanel def)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;
        MonitorInfo monitor;
        if (_detachedPanelLayouts.TryGetValue(id, out var saved))
        {
            if (!MonitorLayoutInterop.TryGetMonitorById(saved.MonitorId, out monitor) &&
                !MonitorLayoutInterop.TryGetPrimaryMonitor(out monitor))
            {
                return;
            }

            var savedLayout = new MonitorLayout(saved.MonitorId, saved.Left, saved.Top, saved.Width, saved.Height, saved.Maximized);
            var bounds = MonitorLayoutInterop.ClampToWorkArea(savedLayout, monitor);
            MonitorLayoutInterop.MoveWindow(hwnd, bounds);
            if (saved.Maximized) window.WindowState = WindowState.Maximized;
            return;
        }

        if (!MonitorLayoutInterop.TryGetMonitorForWindow(new WindowInteropHelper(this).Handle, out monitor) &&
            !MonitorLayoutInterop.TryGetPrimaryMonitor(out monitor))
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(window);
        var work = monitor.WorkArea;
        var width = (int)Math.Round(Math.Min(Math.Max(def.MinWidth, def.Width) * dpi.DpiScaleX, work.Width));
        var height = (int)Math.Round(Math.Min(Math.Max(def.MinHeight, def.Height) * dpi.DpiScaleY, work.Height));
        var cascade = 32 * (Math.Max(0, _detachedWindows.Count - 1) % 6);
        var left = work.Left + Math.Max(0, (work.Width - width) / 2) + cascade;
        var top = work.Top + Math.Max(0, (work.Height - height) / 2) + cascade;
        var layout = new MonitorLayout(monitor.DeviceId, left, top, width, height, false);
        var clamped = MonitorLayoutInterop.ClampToWorkArea(layout, monitor);
        MonitorLayoutInterop.MoveWindow(hwnd, clamped);
    }

    private void UpdateDetachedWindowVisibility()
    {
        if (_shuttingDown) return;
        var visible = IsVisible && !_miniMode && !_fullScreen && WindowState != WindowState.Minimized;
        foreach (var window in _detachedWindows.Values)
        {
            if (visible)
            {
                if (!window.IsVisible) window.Show();
            }
            else if (window.IsVisible)
            {
                window.Hide();
            }
        }

        UpdateCwDecoderWindowVisibility();
    }

    private void CloseDetachedWindowsForShutdown()
    {
        foreach (var window in _detachedWindows.Values.ToArray())
        {
            try
            {
                window.CloseForShutdown();
            }
            catch
            {
                // Best-effort cleanup of detached windows.
            }
        }

        _detachedWindows.Clear();
    }

    private string SerializeDetachedPanels()
    {
        var ids = new HashSet<string>(_detachedPanelIds, StringComparer.Ordinal);
        if (_fullScreen && _fullScreenReattachSpectrum) ids.Add("Spectrum");
        return string.Join(";", DetachedPanelOrder.Where(ids.Contains));
    }

    private void LoadDetachedPanels(string? text)
    {
        _detachedPanelIds.Clear();
        if (string.IsNullOrWhiteSpace(text)) return;
        foreach (var raw in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (_detachablePanels.ContainsKey(raw)) _detachedPanelIds.Add(raw);
        }
    }

    private void RestoreDetachedPanels()
    {
        if (_detachedPanelIds.Count == 0) return;
        foreach (var id in DetachedPanelOrder.ToArray())
        {
            if (_detachedPanelIds.Contains(id)) DetachPanel(id, showToast: false);
        }

        UpdateDetachedWindowVisibility();
    }

    private void MouseWheelMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } && Enum.TryParse<WheelBehavior>(tag, out var mode))
        {
            ApplyWheelMode(mode);
        }
    }

    private void ApplyWheelMode(WheelBehavior mode, bool showToast = true)
    {
        _wheelMode = mode;
        Display.MouseWheelMode = mode;
        UpdateWheelHint();
        UpdateViewMenuState();
        if (showToast) ShowToast($"Mouse wheel: {WheelModeDisplayName(mode)}");
    }

    private void UpdateWheelHint()
    {
        if (DisplayHintText == null) return;
        DisplayHintText.Text = _wheelMode switch
        {
            WheelBehavior.Zoom => "Click to tune · Scroll to zoom · Ctrl+scroll step · Double-click recenter",
            WheelBehavior.SelectedStep => "Click to tune · Scroll to step · Ctrl+scroll zoom · Double-click recenter",
            _ => $"Click to tune · Scroll to step {FormatStep(GetMouseWheelStepHz())} · Ctrl+scroll zoom · Double-click recenter",
        };
    }

    private double GetMouseWheelStepHz() => _wheelMode switch
    {
        WheelBehavior.Step1kHz => 1_000,
        WheelBehavior.Step5kHz => 5_000,
        WheelBehavior.Step12_5kHz => 12_500,
        WheelBehavior.Step25kHz => 25_000,
        WheelBehavior.Step100kHz => 100_000,
        WheelBehavior.Step1MHz => 1_000_000,
        _ => GetSelectedStepHz(),
    };

    private static string WheelModeDisplayName(WheelBehavior mode) => mode switch
    {
        WheelBehavior.Step1kHz => "1 kHz",
        WheelBehavior.Step5kHz => "5 kHz",
        WheelBehavior.Step12_5kHz => "12.5 kHz",
        WheelBehavior.Step25kHz => "25 kHz",
        WheelBehavior.Step100kHz => "100 kHz",
        WheelBehavior.Step1MHz => "1 MHz",
        WheelBehavior.Zoom => "Zoom spectrum",
        _ => "Selected step",
    };

    private void StatusMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string key } && _statusVisible.ContainsKey(key))
        {
            _statusVisible[key] = !_statusVisible[key];
            ApplyStatusVisibility();
            UpdateViewMenuState();
            ShowToast($"{key} {(_statusVisible[key] ? "shown" : "hidden")}");
        }
    }

    private void ShowAllStatusMenuItem_Click(object sender, RoutedEventArgs e)
    {
        foreach (var key in _statusVisible.Keys.ToArray())
        {
            _statusVisible[key] = true;
        }

        ApplyStatusVisibility();
        UpdateViewMenuState();
        ShowToast("All status items shown");
    }

    private void DpiAwarenessMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } && Enum.TryParse<DpiAwarenessMode>(tag, out var mode))
        {
            ApplyDpiAwareness(mode);
        }
    }

    private void ApplyDpiAwareness(DpiAwarenessMode mode, bool showToast = true)
    {
        _dpiAwareness = mode;
        SaveSettings();
        UpdateViewMenuState();
        if (showToast)
        {
            var name = DpiAwareness.DisplayName(mode);
            ShowToast(mode == DpiAwareness.ActiveMode
                ? $"High-DPI scaling: {name}"
                : $"High-DPI scaling: {name} — restart to apply");
        }
    }

    private void RestartForDpiMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (_dpiAwareness == DpiAwareness.ActiveMode) return;
        SaveSettings();
        if (Application.Current is App app) app.RestartRequested = true;
        SuppressExitConfirmation = true;
        Close();
    }

    private void Window_DpiChanged(object sender, DpiChangedEventArgs e)
    {
        Display?.InvalidateVisual();
        SignalMeter?.InvalidateVisual();
        HandleWindowGeometryChanged();
        UpdateViewMenuState();
    }

    private void FontScaleMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } && int.TryParse(tag, out var percent))
        {
            ApplyFontScale(percent);
        }
    }

    private void ApplyFontScale(int percent, bool showToast = true)
    {
        _fontScalePercent = UiFontScale.NormalizePercent(percent);
        UiFontScale.Apply(_fontScalePercent / 100.0);
        UiFontScale.ApplyToElement(ViewButton?.ContextMenu);
        Display.RefreshFontScale();
        SaveSettings();
        UpdateViewMenuState();
        if (showToast) ShowToast($"Font scale: {_fontScalePercent}%");
    }

    private void KeyboardShortcutsMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var result = ShortcutEditorDialog.Show(this, _shortcuts);
        if (result == null) return;
        _shortcuts = KeyboardShortcuts.Normalize(result.ToDictionary(pair => pair.Key, pair => (string?)pair.Value));
        ApplyShortcutMap();
        SaveSettings();
        ShowToast("Keyboard shortcuts saved");
    }

    private void ApplyShortcutMap()
    {
        _shortcutActions = new Dictionary<string, ShortcutAction>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in _shortcuts)
        {
            if (KeyboardShortcuts.TryNormalize(pair.Value, out var canonical))
            {
                _shortcutActions[canonical] = pair.Key;
            }
        }

        UpdateShortcutHints();
    }

    private string ShortcutText(ShortcutAction action) =>
        _shortcuts.TryGetValue(action, out var shortcut) && !string.IsNullOrWhiteSpace(shortcut)
            ? shortcut
            : string.Empty;

    private void SetShortcutToolTip(FrameworkElement? element, string baseText, ShortcutAction action)
    {
        if (element == null) return;
        var shortcut = ShortcutText(action);
        element.ToolTip = string.IsNullOrEmpty(shortcut) ? baseText : $"{baseText} ({shortcut})";
    }

    private void UpdateShortcutHints()
    {
        var menu = ViewButton?.ContextMenu;
        if (menu != null)
        {
            foreach (var item in menu.Items)
            {
                if (item is not MenuItem menuItem) continue;
                switch (menuItem.Header?.ToString())
                {
                    case "Mini mode":
                        menuItem.InputGestureText = ShortcutText(ShortcutAction.ToggleMiniMode);
                        break;
                    case "Always on top":
                        menuItem.InputGestureText = ShortcutText(ShortcutAction.ToggleAlwaysOnTop);
                        break;
                    case "Full screen":
                        menuItem.InputGestureText = ShortcutText(ShortcutAction.ToggleFullScreen);
                        break;
                    case "Minimize to tray":
                        menuItem.InputGestureText = ShortcutText(ShortcutAction.MinimizeToTray);
                        break;
                }
            }
        }

        var fullScreen = ShortcutText(ShortcutAction.ToggleFullScreen);
        if (ExitFullScreenButton != null)
        {
            ExitFullScreenButton.Content = string.IsNullOrEmpty(fullScreen) ? "Exit full screen" : $"Exit full screen ({fullScreen})";
            ExitFullScreenButton.ToolTip = string.IsNullOrEmpty(fullScreen) ? "Exit full screen (Esc)" : $"Exit full screen ({fullScreen} or Esc)";
            System.Windows.Automation.AutomationProperties.SetHelpText(ExitFullScreenButton,
                string.IsNullOrEmpty(fullScreen)
                    ? "Exit full screen and restore the normal window. Escape."
                    : $"Exit full screen and restore the normal window. {fullScreen} or Escape.");
        }

        if (MiniShortcutHintText != null)
        {
            MiniShortcutHintText.Text = string.IsNullOrEmpty(fullScreen)
                ? "Esc restore"
                : $"{fullScreen} full screen · Esc restore";
        }

        SetShortcutToolTip(ZoomInButton, "Zoom in", ShortcutAction.ZoomIn);
        SetShortcutToolTip(ZoomOutButton, "Zoom out", ShortcutAction.ZoomOut);
        SetShortcutToolTip(ZoomResetButton, "Reset zoom", ShortcutAction.ResetZoom);
        SetShortcutToolTip(StepUpButton, "Step up", ShortcutAction.StepUp);
        SetShortcutToolTip(StepDownButton, "Step down", ShortcutAction.StepDown);
        SetShortcutToolTip(MuteToggle, "Mute audio", ShortcutAction.ToggleMute);
        UpdateRecordToggleHelp();
        SetShortcutToolTip(RefreshDevicesButton, "Refresh device list", ShortcutAction.RefreshDevices);
        SetShortcutToolTip(MiniStepUpButton, "Step up", ShortcutAction.StepUp);
        SetShortcutToolTip(MiniStepDownButton, "Step down", ShortcutAction.StepDown);

        var muteShortcut = ShortcutText(ShortcutAction.ToggleMute);
        if (MuteToggle != null)
        {
            System.Windows.Automation.AutomationProperties.SetHelpText(MuteToggle,
                string.IsNullOrEmpty(muteShortcut) ? "Mute or unmute audio output." : $"Mute or unmute audio output. {muteShortcut}.");
        }

        var refreshShortcut = ShortcutText(ShortcutAction.RefreshDevices);
        if (RefreshDevicesButton != null)
        {
            System.Windows.Automation.AutomationProperties.SetHelpText(RefreshDevicesButton,
                string.IsNullOrEmpty(refreshShortcut)
                    ? "Refresh the SDR device list."
                    : $"Refresh the SDR device list. {refreshShortcut}.");
        }
    }

    private bool ExecuteShortcut(ShortcutAction action)
    {
        switch (action)
        {
            case ShortcutAction.StepUp:
                StepFrequency(1);
                return true;
            case ShortcutAction.StepDown:
                StepFrequency(-1);
                return true;
            case ShortcutAction.StepPageUp:
                StepFrequency(10);
                return true;
            case ShortcutAction.StepPageDown:
                StepFrequency(-10);
                return true;
            case ShortcutAction.ToggleRecord:
                RecordToggle.IsChecked = !(RecordToggle.IsChecked == true);
                return true;
            case ShortcutAction.ToggleMute:
                MuteToggle.IsChecked = !(MuteToggle.IsChecked == true);
                return true;
            case ShortcutAction.ZoomIn:
                Display.ZoomIn();
                return true;
            case ShortcutAction.ZoomOut:
                Display.ZoomOut();
                return true;
            case ShortcutAction.ResetZoom:
                Display.ResetZoom();
                return true;
            case ShortcutAction.RefreshDevices:
                RefreshDevicesButton_Click(this, new RoutedEventArgs());
                return true;
            case ShortcutAction.ToggleFullScreen:
                SetFullScreen(!_fullScreen);
                return true;
            case ShortcutAction.ToggleMiniMode:
                SetMiniMode(!_miniMode);
                return true;
            case ShortcutAction.ToggleAlwaysOnTop:
                SetAlwaysOnTop(!Topmost);
                return true;
            case ShortcutAction.MinimizeToTray:
                MinimizeToTray();
                return true;
            case ShortcutAction.ShowAbout:
                AboutDialog.Show(this);
                return true;
            case ShortcutAction.ShowProfiles:
                ProfilesButton_Click(this, new RoutedEventArgs());
                return true;
            case ShortcutAction.ShowScheduledActions:
                ScheduledActionsMenuItem_Click(this, new RoutedEventArgs());
                return true;
            case ShortcutAction.ScanTones:
                if (!_running)
                {
                    ShowToast("Start the receiver before scanning tones.", error: true);
                    return true;
                }

                if (_toneScanActive) CancelToneScan();
                else
                {
                    SetToneScanToggle(true);
                    StartToneScan();
                }

                return true;
            case ShortcutAction.CycleSquelchMode:
                CycleSquelchMode();
                return true;
            case ShortcutAction.SetMarkerA:
                Display.SetMarkers(_currentVfo, Display.MarkerBFrequency);
                UpdateMarkerSummary();
                ShowToast($"Marker A: {SpectrumMarkerPolicy.FormatFrequency(_currentVfo)}");
                return true;
            case ShortcutAction.SetMarkerB:
                Display.SetMarkers(Display.MarkerAFrequency, _currentVfo);
                UpdateMarkerSummary();
                ShowToast($"Marker B: {SpectrumMarkerPolicy.FormatFrequency(_currentVfo)}");
                return true;
            case ShortcutAction.ClearMarkers:
                Display.SetMarkers(null, null);
                UpdateMarkerSummary();
                ShowToast("Markers cleared");
                return true;
            default:
                return false;
        }
    }

    private void ApplyStatusVisibility()
    {
        StatusCenterText.Visibility = _statusVisible["Hint"] ? Visibility.Visible : Visibility.Collapsed;
        UpdateStatusTexts();
    }

    private void UpdateStatusTexts()
    {
        var left = new List<string>();
        if (_statusVisible["Receiver status"]) left.Add(_running ? "● LIVE" : "● STOPPED");
        var statusRate = _running ? _actualSampleRate : GetRequestedSampleRate();
        if (_statusVisible["Sample rate"])
        {
            left.Add($"{statusRate / 1e6:F3} MS/s");
        }
        if (_statusVisible["Tuner"] && _running && !string.IsNullOrEmpty(_lastTunerShort)) left.Add(_lastTunerShort);
        if (_statusVisible["FFT size"])
        {
            left.Add($"{_fftSize}-pt FFT · RBW {FftPolicy.FormatRbw(FftPolicy.ResolutionBandwidthHz(statusRate, _fftSize, _fftWindow))}");
        }
        StatusLeftText.Text = string.Join("  ·  ", left);

        var right = new List<string>();
        if (_statusVisible["Audio output"])
        {
            right.Add(_running && !_lastAudioAvailable ? "Audio unavailable" : "Audio 48 kHz");
        }
        if (_statusVisible["Buffer status"] && _running && _lastAudioAvailable)
        {
            right.Add(_lastDroppedBytes > 0 ? $"Dropped {_lastDroppedBytes} B" : "Buffer OK");
        }
        StatusRightText.Text = string.Join("  ·  ", right);
    }

    private void SetMiniMode(bool enabled, bool showToast = true)
    {
        if (_miniMode == enabled) return;
        if (enabled)
        {
            if (_fullScreen) ExitFullScreen();
            SaveNormalWindowState();
            CaptureCurrentLayoutCandidate();
            _miniMode = true;
            WindowState = WindowState.Normal;
            MinWidth = 420;
            MinHeight = 180;
            Width = 560;
            Height = 260;
            TopBar.Visibility = Visibility.Collapsed;
            MainContent.Visibility = Visibility.Collapsed;
            StatusBar.Visibility = Visibility.Collapsed;
            MiniView.Visibility = Visibility.Visible;
            UpdateMiniView();
            if (showToast)
            {
                var shortcut = ShortcutText(ShortcutAction.ToggleMiniMode);
                ShowToast(string.IsNullOrEmpty(shortcut)
                    ? "Mini mode — press Esc to restore"
                    : $"Mini mode — press Esc or {shortcut} to restore");
            }
        }
        else
        {
            _miniMode = false;
            MiniView.Visibility = Visibility.Collapsed;
            TopBar.Visibility = Visibility.Visible;
            MainContent.Visibility = Visibility.Visible;
            StatusBar.Visibility = Visibility.Visible;
            MinWidth = _normalMinWidth;
            MinHeight = _normalMinHeight;
            RestoreNormalWindowState();
            UpdateMiniView();
        }

        UpdateDetachedWindowVisibility();
        UpdateViewMenuState();
        UpdateTrayMenuState();
    }

    private void SaveNormalWindowState()
    {
        _normalWindowMaximized = WindowState == WindowState.Maximized;
        if (_normalWindowMaximized && !RestoreBounds.IsEmpty)
        {
            _normalWindowLeft = RestoreBounds.Left;
            _normalWindowTop = RestoreBounds.Top;
            _normalWindowWidth = RestoreBounds.Width;
            _normalWindowHeight = RestoreBounds.Height;
        }
        else
        {
            _normalWindowLeft = Left;
            _normalWindowTop = Top;
            _normalWindowWidth = Width;
            _normalWindowHeight = Height;
        }
    }

    private void RestoreNormalWindowState()
    {
        WindowState = WindowState.Normal;
        Left = _normalWindowLeft;
        Top = _normalWindowTop;
        Width = _normalWindowWidth;
        Height = _normalWindowHeight;
        if (_normalWindowMaximized) WindowState = WindowState.Maximized;
    }

    private void SetFullScreen(bool enabled)
    {
        if (enabled) EnterFullScreen();
        else ExitFullScreen();
    }

    private void EnterFullScreen()
    {
        if (_fullScreen) return;
        if (_miniMode) SetMiniMode(false);
        _fullScreenReattachSpectrum = IsPanelDetached("Spectrum");
        if (_fullScreenReattachSpectrum) RedockPanel("Spectrum", showToast: false);
        _preFullScreenWindowState = WindowState;
        _preFullScreenWindowStyle = WindowStyle;
        _preFullScreenResizeMode = ResizeMode;
        _preFullScreenBounds = WindowState == WindowState.Maximized && !RestoreBounds.IsEmpty
            ? RestoreBounds
            : new Rect(Left, Top, Width, Height);
        CaptureCurrentLayoutCandidate();
        _fullScreen = true;
        WindowState = WindowState.Normal;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        TopRow.Height = new GridLength(0);
        StatusRow.Height = new GridLength(0);
        TopBar.Visibility = Visibility.Collapsed;
        StatusBar.Visibility = Visibility.Collapsed;
        LeftColumn.Width = new GridLength(0);
        RightColumn.Width = new GridLength(0);
        LeftSplitterColumn.Width = new GridLength(0);
        RightSplitterColumn.Width = new GridLength(0);
        LeftSplitter.Visibility = Visibility.Collapsed;
        RightSplitter.Visibility = Visibility.Collapsed;
        CenterColumn.Width = new GridLength(1, GridUnitType.Star);
        LeftPanel.Visibility = Visibility.Collapsed;
        RightPanel.Visibility = Visibility.Collapsed;
        DisplayHeader.Visibility = Visibility.Collapsed;
        DisplayControlsPanel.Visibility = Visibility.Collapsed;
        Display.Margin = new Thickness(0);
        MainContent.Margin = new Thickness(0);
        CenterPanel.Margin = new Thickness(0);
        CenterPanel.CornerRadius = new CornerRadius(0);
        CenterPanel.BorderThickness = new Thickness(0);
        FullScreenOverlay.Visibility = Visibility.Visible;
        WindowState = WindowState.Maximized;
        UpdateDetachedWindowVisibility();
        UpdateMiniView();
        UpdateViewMenuState();
        UpdateTrayMenuState();
        var fullScreenShortcut = ShortcutText(ShortcutAction.ToggleFullScreen);
        ShowToast(string.IsNullOrEmpty(fullScreenShortcut)
            ? "Full screen — press Esc to exit"
            : $"Full screen — press {fullScreenShortcut} or Esc to exit");
    }

    private void ExitFullScreen()
    {
        if (!_fullScreen) return;
        _fullScreen = false;
        FullScreenOverlay.Visibility = Visibility.Collapsed;
        WindowState = WindowState.Normal;
        WindowStyle = _preFullScreenWindowStyle;
        ResizeMode = _preFullScreenResizeMode;
        TopRow.Height = new GridLength(1, GridUnitType.Auto);
        TopRow.MinHeight = 64;
        StatusRow.Height = new GridLength(30);
        TopBar.Visibility = Visibility.Visible;
        StatusBar.Visibility = Visibility.Visible;
        LeftColumn.Width = new GridLength(_leftPanelWidth);
        RightColumn.Width = new GridLength(_rightPanelWidth);
        LeftSplitterColumn.Width = new GridLength(10);
        RightSplitterColumn.Width = new GridLength(10);
        LeftSplitter.Visibility = Visibility.Visible;
        RightSplitter.Visibility = Visibility.Visible;
        CenterColumn.Width = new GridLength(1, GridUnitType.Star);
        LeftPanel.Visibility = Visibility.Visible;
        RightPanel.Visibility = Visibility.Visible;
        DisplayHeader.Visibility = Visibility.Visible;
        DisplayControlsPanel.Visibility = Visibility.Visible;
        Display.Margin = new Thickness(0, 10, 0, 0);
        MainContent.Margin = new Thickness(16, 14, 16, 10);
        CenterPanel.Margin = new Thickness(14, 0, 14, 0);
        CenterPanel.CornerRadius = new CornerRadius(12);
        CenterPanel.BorderThickness = new Thickness(1);
        Left = _preFullScreenBounds.Left;
        Top = _preFullScreenBounds.Top;
        Width = _preFullScreenBounds.Width;
        Height = _preFullScreenBounds.Height;
        if (_preFullScreenWindowState == WindowState.Maximized) WindowState = WindowState.Maximized;
        ApplyPanelVisibility();
        if (_fullScreenReattachSpectrum)
        {
            _fullScreenReattachSpectrum = false;
            DetachPanel("Spectrum", showToast: false);
        }
        UpdateDetachedWindowVisibility();
        UpdateMiniView();
        UpdateViewMenuState();
        UpdateTrayMenuState();
    }

    private void UpdateMiniView()
    {
        if (MiniFrequencyReadout == null) return;
        var adjusted = _lastSignalDbfs + GetEffectiveSignalOffsetDb();
        var signalText = FormatSignalValue(adjusted);
        var modeText = $"{_currentMode} · {FormatBandwidth(_currentBandwidth)}";
        MiniFrequencyReadout.Text = FormatFrequencySpaced(_currentVfo);
        MiniModeText.Text = modeText;
        MiniSignalText.Text = signalText;
        var liveText = _iqPlaybackActive ? "PLAYBACK" : (_running ? "LIVE" : "STOPPED");
        MiniLiveStatusText.Text = liveText;
        MiniLiveStatusText.Foreground = _running ? (Brush)FindResource("GreenBrush") : (Brush)FindResource("MutedBrush");
        var startLabel = _running ? "Stop" : "Start";
        if (!Equals(MiniStartStopButton.Content, startLabel))
        {
            MiniStartStopButton.Content = startLabel;
            MiniStartStopButton.Style = (Style)FindResource(_running ? "DangerButton" : "PrimaryButton");
        }
        MiniStatusText.Text = _running ? $"{GetRequestedSampleRate() / 1e6:F3} MS/s" : "Stopped";
        var topLabel = Topmost ? "Top ✓" : "Top";
        if (!Equals(MiniAlwaysOnTopButton.Content, topLabel)) MiniAlwaysOnTopButton.Content = topLabel;
        FullScreenFrequencyText.Text = FormatFrequencySpaced(_currentVfo);
        FullScreenModeText.Text = modeText;
        FullScreenSignalText.Text = signalText;
        FullScreenStatusText.Text = liveText;
    }

    private void MiniRestoreButton_Click(object sender, RoutedEventArgs e) => SetMiniMode(false);

    private void MiniAlwaysOnTopButton_Click(object sender, RoutedEventArgs e) => SetAlwaysOnTop(!Topmost);

    private void MiniStartStopButton_Click(object sender, RoutedEventArgs e) => StartStopButton_Click(sender, e);

    private void MiniStepDownButton_Click(object sender, RoutedEventArgs e) => StepFrequency(-1);

    private void MiniStepUpButton_Click(object sender, RoutedEventArgs e) => StepFrequency(1);

    private void MiniTuneButton_Click(object sender, RoutedEventArgs e) => ApplyFrequencyEntry(MiniFrequencyEntry);

    private void MiniFrequencyEntry_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyFrequencyEntry(MiniFrequencyEntry);
            e.Handled = true;
        }
    }

    private void ExitFullScreenButton_Click(object sender, RoutedEventArgs e) => SetFullScreen(false);

    private static string FormatBandwidth(double bandwidthHz) =>
        bandwidthHz >= 1000 ? $"{bandwidthHz / 1000.0:0.##} kHz" : $"{bandwidthHz:0} Hz";

    private static string CurrentVersion
    {
        get
        {
            var assembly = typeof(MainWindow).Assembly;
            var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(informational))
            {
                var text = informational.Trim();
                var plus = text.IndexOf('+');
                if (plus >= 0) text = text[..plus];
                if (text.Length > 0) return text;
            }

            var version = assembly.GetName().Version;
            return version == null ? "1.0.0" : $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";
        }
    }

    private async void UpdateCheckButton_Click(object sender, RoutedEventArgs e)
    {
        if (!UpdateCheckButton.IsEnabled) return;
        UpdateCheckButton.IsEnabled = false;
        var original = UpdateCheckButton.Content;
        UpdateCheckButton.Content = "Checking...";
        try
        {
            var result = await UpdateChecker.CheckAsync(CurrentVersion);
            if (result.UpdateAvailable)
            {
                var answer = MessageBox.Show(
                    this,
                    $"AetherSDR {result.LatestVersion} is available (you have {result.CurrentVersion}).{Environment.NewLine}{Environment.NewLine}Open the release page?",
                    "Update available",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);
                if (answer == MessageBoxResult.Yes && !string.IsNullOrWhiteSpace(result.ReleaseUrl))
                {
                    Process.Start(new ProcessStartInfo(result.ReleaseUrl) { UseShellExecute = true });
                }
            }
            else
            {
                ShowToast($"AetherSDR is up to date (v{result.CurrentVersion})");
            }
        }
        catch (Exception ex)
        {
            ShowToast($"Update check failed: {ex.Message}", error: true);
        }
        finally
        {
            UpdateCheckButton.Content = original;
            UpdateCheckButton.IsEnabled = true;
        }
    }

    private void DiagnosticsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = CreateDiagnosticsBundle();
            AppLog.Info($"Diagnostics saved: {path}");
            ShowToast($"Diagnostics saved: {Path.GetFileName(path)}");
        }
        catch (Exception ex)
        {
            AppLog.Error("Diagnostics failed", ex);
            ShowToast($"Diagnostics failed: {ex.Message}", error: true);
        }
    }

    private void ConfigButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var info = ConfigFile.EnsureExists(CaptureSettings());
            ConfigButton.ToolTip = $"Config file: {info.Path}";
            ShowToast($"Config file: {info.Path}");
        }
        catch (Exception ex)
        {
            ShowToast($"Config file failed: {ex.Message}", error: true);
        }
    }

    private string CreateDiagnosticsBundle()
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(documents)) documents = AppContext.BaseDirectory;
        var outputDirectory = Path.Combine(documents, "AetherSDR", "Diagnostics");
        var textFiles = new Dictionary<string, string>
        {
            ["README.txt"] = BuildDiagnosticsReadme(),
            ["app-info.txt"] = BuildAppInfo(),
            ["receiver-status.json"] = JsonSerializer.Serialize(_engine.GetStatus(), new JsonSerializerOptions { WriteIndented = true }),
            ["device-info.txt"] = BuildDeviceInfo(),
            ["audio-devices.txt"] = BuildAudioDeviceInfo(),
            ["receiver-catalog.txt"] = BuildReceiverCatalogInfo(),
        };

        var existingFiles = new List<string>();
        var settingsPath = SettingsStore.DefaultPath;
        if (File.Exists(settingsPath)) existingFiles.Add(settingsPath);
        var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AetherSDR");
        if (Directory.Exists(appData))
        {
            foreach (var log in Directory.GetFiles(appData, "*.log"))
            {
                if (!existingFiles.Contains(log)) existingFiles.Add(log);
            }
        }

        foreach (var log in AppLog.GetLogFiles())
        {
            if (!existingFiles.Contains(log)) existingFiles.Add(log);
        }

        return DiagnosticsBundle.Create(outputDirectory, textFiles, existingFiles);
    }

    private string BuildDiagnosticsReadme()
    {
        var sb = new StringBuilder();
        sb.AppendLine("AetherSDR diagnostics bundle");
        sb.AppendLine($"Generated by AetherSDR {CurrentVersion} at {DateTimeOffset.Now:O}");
        sb.AppendLine();
        sb.AppendLine("Contents:");
        sb.AppendLine("- app-info.txt: versions, runtime, OS, and current receiver settings");
        sb.AppendLine("- receiver-status.json: full engine status snapshot");
        sb.AppendLine("- device-info.txt: selected receiver, detected devices, tuner, and capabilities");
        sb.AppendLine("- audio-devices.txt: audio output devices");
        sb.AppendLine("- receiver-catalog.txt: supported receiver catalog");
        sb.AppendLine("- settings.json: saved settings (if present)");
        sb.AppendLine("- crash.log: crash log (if present)");
        sb.AppendLine("- aether.log and rotated logs: application log files (if present)");
        return sb.ToString();
    }

    private string BuildAppInfo()
    {
        var sb = new StringBuilder();
        sb.AppendLine("AetherSDR diagnostics");
        sb.AppendLine($"Generated: {DateTimeOffset.Now:O}");
        sb.AppendLine($"App version: {CurrentVersion}");
        sb.AppendLine($"Build date: {AppBuildInfo.BuildDate}");
        sb.AppendLine($"Logging: {LogPolicy.FormatSummary(_logLevel, _logRotationSizeMb, _logMaxFiles)}");
        sb.AppendLine($"Log directory: {AppLog.LogDirectory}");
        sb.AppendLine($"Log files: {string.Join(", ", AppLog.GetLogFiles().Select(Path.GetFileName))}");
        sb.AppendLine($"Command line: {string.Join(" ", Environment.GetCommandLineArgs().Skip(1))}");
        sb.AppendLine($"Headless mode: {HeadlessMode}");
        sb.AppendLine($"Assembly version: {typeof(MainWindow).Assembly.GetName().Version}");
        sb.AppendLine($"Runtime: {RuntimeInformation.FrameworkDescription}");
        sb.AppendLine($"OS: {RuntimeInformation.OSDescription}");
        sb.AppendLine($"Process architecture: {RuntimeInformation.ProcessArchitecture}");
        sb.AppendLine($"64-bit process: {Environment.Is64BitProcess}");
        sb.AppendLine($"Processor count: {Environment.ProcessorCount}");
        sb.AppendLine($"Machine: {Environment.MachineName}");
        sb.AppendLine($"Culture: {CultureInfo.CurrentCulture.Name}");
        sb.AppendLine($"Executable: {Environment.ProcessPath}");
        sb.AppendLine($"Base directory: {AppContext.BaseDirectory}");
        sb.AppendLine($"Settings path: {SettingsStore.DefaultPath}");
        var dpi = VisualTreeHelper.GetDpi(this);
        var windowDpiMode = DpiAwareness.GetWindowMode(new WindowInteropHelper(this).Handle);
        sb.AppendLine($"High-DPI scaling: configured={DpiAwareness.DisplayName(_dpiAwareness)}, active={DpiAwareness.DisplayName(windowDpiMode)}");
        sb.AppendLine($"Display scale: {dpi.DpiScaleX * 100:0}% ({dpi.PixelsPerInchX:0} DPI)");
        sb.AppendLine($"Font scale: {_fontScalePercent}%");
        var detachedText = SerializeDetachedPanels();
        sb.AppendLine($"Detached panels: {(string.IsNullOrEmpty(detachedText) ? "none" : detachedText)}");
        sb.AppendLine($"Running: {_running}");
        var controlOptions = _controlServerHost.ActiveOptions;
        sb.AppendLine($"Control interfaces: {(controlOptions != null ? string.Join(" · ", FormatControlParts(controlOptions)) : "none")}");
        sb.AppendLine($"Control servers running: API={_controlServerHost.ApiRunning}, TCI={_controlServerHost.TciRunning}, CAT={_controlServerHost.CatRunning}");
        sb.AppendLine($"Control interface last error: {(_controlInterfaceError.Length == 0 ? "none" : _controlInterfaceError)}");
        sb.AppendLine($"Receiver: {_selectedManufacturer} / {SdrReceiverCatalog.Get(_selectedModelId).Model}");
        sb.AppendLine($"Device serial pin: {(_pinnedDeviceSerial.Length == 0 ? "none" : _pinnedDeviceSerial)}");
        sb.AppendLine($"VFO: {_currentVfo / 1e6:F6} MHz");
        sb.AppendLine($"Band plan: {_bandPresets.Count} bands ({(BandPlanStore.IsDefault(_bandPresets) ? "default" : "custom")})");
        sb.AppendLine($"Center: {_currentCenter / 1e6:F6} MHz");
        sb.AppendLine($"Scan dwell: {_scanDwellMs} ms, resume delay: {_scanResumeDelayMs} ms");
        sb.AppendLine($"Scan auto threshold: {(_scanAutoThreshold ? "on" : "off")}, threshold: {_autoScanThresholdDbfs:0.0} dBFS, noise floor: {_autoScanNoiseFloorDbfs:0.0} dBFS");
        var skipListText = ScanSkipListStore.Serialize(_scanSkipRanges);
        sb.AppendLine($"Scan skip list: {(string.IsNullOrEmpty(skipListText) ? "none" : skipListText)}");
        sb.AppendLine($"Scan mode: {_scanMode}, source: {_scanSourceKey}, ranges: {_scanRanges.Count}, banks: {_memoryBanks.Count}");
        sb.AppendLine($"Priority channel: {(_priorityEnabled ? "on" : "off")}, {_priorityFrequencyHz / 1e6:F6} MHz every {_priorityIntervalMs} ms");
        sb.AppendLine($"Mode: {_currentMode}");
        sb.AppendLine($"Bandwidth: {_currentBandwidth:0} Hz");
        sb.AppendLine($"Sample rate requested: {GetRequestedSampleRate()} Hz, actual: {_actualSampleRate} Hz");
        sb.AppendLine($"FFT: {FftPolicy.FormatSummary(_fftSize, _fftWindow, _fftAveraging, _fftOverlapPercent)}");
        var diagRate = _running ? _actualSampleRate : GetRequestedSampleRate();
        sb.AppendLine($"RBW: {FftPolicy.FormatRbw(FftPolicy.ResolutionBandwidthHz(diagRate, _fftSize, _fftWindow))}");
        sb.AppendLine($"Center offset: {SpectrumDisplayPolicy.FormatCenterOffsetLabel(_currentVfo - _currentCenter)}");
        sb.AppendLine($"Zoom presets: {_zoomPresets.Count}");
        sb.AppendLine($"Trace thickness: {SpectrumDisplayPolicy.FormatTraceThickness(TraceThicknessSlider.Value)}");
        sb.AppendLine($"Waterfall: {SpectrumDisplayPolicy.FormatWaterfallSummary(GetSelectedWaterfallPalette(), WaterfallGammaSlider.Value, WaterfallSpeedSlider.Value, (int)Math.Round(WaterfallHistorySlider.Value))}");
        sb.AppendLine($"Traces: {SpectrumDisplayPolicy.FormatTraceSummary(GetSelectedTraceMode(), PeakDecaySlider.Value)}");
        sb.AppendLine($"Spectrum smoothing: {SpectrumDisplayPolicy.FormatSmoothing(SpectrumSmoothingSlider.Value)}");
        sb.AppendLine($"Grid: {SpectrumDisplayPolicy.FormatGridSummary(GetSelectedGridDensity(), GetSelectedFrequencyUnit(), GetSelectedLabelFormat())}");
        sb.AppendLine($"Direct sampling: {_directSamplingMode}");
        sb.AppendLine($"Sensors: supported={_sensorsSupported}, count={_sensors.Length}, readings={SensorPolicy.FormatSummary(_sensors)}");
        var gpioBandText = GpioBandStore.Serialize(_gpioBandMappings);
        var gpioDirectionText = GpioDirectionStore.Serialize(_gpioDirections);
        sb.AppendLine($"GPIO: supported={_gpioSupported}, banks={_gpioBanks.Length}, readings={GpioPolicy.FormatSummary(_gpioBanks)}");
        sb.AppendLine($"GPIO band switching: enabled={_gpioBandSwitchingEnabled}, active band={GetActiveCalibrationBand()?.Name ?? "outside band presets"}, mappings={(string.IsNullOrEmpty(gpioBandText) ? "none" : gpioBandText)}, directions={(string.IsNullOrEmpty(gpioDirectionText) ? "none" : gpioDirectionText)}");
        sb.AppendLine($"Upconverter: enabled={_upconverterEnabled}, LO={UpconverterPolicy.FormatLoMhz(_upconverterLoHz)} MHz, mode={UpconverterPolicy.Label(_upconverterMode)}, spectrum inverted={UpconverterPolicy.InvertsSpectrum(_upconverterMode)}, target range={UpconverterPolicy.FormatRangeMHz(_upconverterLoHz, _upconverterMode)}, hardware center={_hardwareCenterFrequency / 1e6:F6} MHz, supported={_upconverterSupported}");
        sb.AppendLine($"Offset tuning: {_offsetTuningEnabled} ({_offsetTuningHz:0} Hz)");
        sb.AppendLine($"DC offset: {_dcOffsetMode}, applied I={FormatSignedDcOffset(_dcOffsetAppliedI)} Q={FormatSignedDcOffset(_dcOffsetAppliedQ)} codes, manual I={FormatSignedDcOffset(_dcOffsetManualI)} Q={FormatSignedDcOffset(_dcOffsetManualQ)}");
        sb.AppendLine($"I/Q imbalance: enabled={_iqImbalanceEnabled}, amplitude={IqImbalancePolicy.FormatAmplitudeDb(_iqImbalanceAmplitudeDb)}, phase={IqImbalancePolicy.FormatPhaseDeg(_iqImbalancePhaseDeg)}");
        sb.AppendLine($"Clock source: {_clockSource}");
        sb.AppendLine($"Time source: {_timeSource} (supported={_timeSourceSupported}, available={string.Join(", ", _timeSources)})");
        sb.AppendLine($"Antenna port: {(_antenna.Length == 0 ? "Default" : _antenna)} (supported={_antennaSupported}, available={string.Join(", ", _antennas)})");
        sb.AppendLine($"AGC: {_agcMode}");
        sb.AppendLine($"AGC settings: target={_agcTargetLevelPercent.ToString("0.#", CultureInfo.InvariantCulture)}% attack={_agcAttackMs.ToString("0.#", CultureInfo.InvariantCulture)} ms release={_agcReleaseMs.ToString("0.#", CultureInfo.InvariantCulture)} ms decay={_agcDecayMs.ToString("0.#", CultureInfo.InvariantCulture)} ms");
        sb.AppendLine($"Compressor: {_compressorEnabled} threshold={_compressorThresholdDb:0.0} dB ratio={_compressorRatio:0.0}:1 attack={_compressorAttackMs:0.0} ms release={_compressorReleaseMs:0} ms");
        sb.AppendLine($"De-emphasis: {_fmDeEmphasis}");
        sb.AppendLine($"Audio device: {_selectedAudioDeviceId ?? "system default"}");
        var audioStatus = _engine.GetStatus();
        sb.AppendLine($"Audio output: {AudioOutputPolicy.FormatSummary(_audioExclusiveMode, _audioLatencyMs, _audioJitterBufferMs, _audioOutputSampleRate)}");
        sb.AppendLine($"Audio exclusive: requested={_audioExclusiveMode}, active={audioStatus.AudioExclusiveActive}, fallback={audioStatus.AudioExclusiveFallback}, reason={(string.IsNullOrWhiteSpace(audioStatus.AudioFallbackReason) ? "none" : audioStatus.AudioFallbackReason)}");
        sb.AppendLine($"Audio channel routing: {AudioChannelRoutingPolicy.FormatSummary(_audioChannelMode, _audioChannelMapping)}");
        sb.AppendLine($"Volume: {_volume:0.00}, muted: {_muted}, scan audio muted: {_scanAudioMuted}");
        sb.AppendLine($"Recording format: {RecordingFormatPolicy.FormatSummary(_recordFormat)}");
        sb.AppendLine($"Recording schedule: enabled={_recordScheduleEnabled}, start={RecordSchedulePolicy.FormatTime(_recordScheduleStartMinutes)}, stop={RecordSchedulePolicy.FormatTime(_recordScheduleStopMinutes)}, active={_scheduledRecordingActive}");
        sb.AppendLine($"Recording split: {RecordingSplitPolicy.FormatSummary(_recordSplitMode, _recordSplitDurationSeconds, _recordSplitSizeMb)}");
        sb.AppendLine($"Recording metadata: {RecordingFormatPolicy.Extension(_recordFormat)}.json sidecar with frequency, mode, start and end time");
        sb.AppendLine($"IQ recording: active={_iqRecording}, last={(_lastIqRecordPath != null ? Path.GetFileName(_lastIqRecordPath) : "none")}");
        sb.AppendLine($"IQ playback: active={_iqPlaybackActive}, file={(_iqPlaybackPath != null ? Path.GetFileName(_iqPlaybackPath) : "none")}");
        sb.AppendLine("IQ format: raw unsigned 8-bit interleaved I/Q (.iq) with .iq.json sidecar");
        sb.AppendLine($"Squelch: {_squelch:0.0} dBFS");
        var ppmBand = GetActivePpmBand();
        var ppmBandOffset = GetPpmBandOffset(ppmBand);
        var effectivePpm = GetEffectivePpm();
        sb.AppendLine($"PPM: base={_ppm}, band={PpmBandCalibrationPolicy.Label(ppmBand)}, offset={ppmBandOffset}, effective={effectivePpm}, offsets: HF={_ppmHfOffset}, VHF={_ppmVhfOffset}, UHF={_ppmUhfOffset}");
        var freqCalBand = FindBandPreset(_currentVfo);
        var freqCalOffset = GetFrequencyCalibrationOffset(_currentVfo);
        var freqCalText = FrequencyCalibrationStore.Serialize(_frequencyCalibration);
        var hardwareVfo = CalibratedToHardwareFrequency(_currentVfo);
        sb.AppendLine($"Frequency calibration: offset={FrequencyCalibrationStore.FormatOffsetHz(freqCalOffset)} ({freqCalBand?.Name ?? "outside band presets"}), tuned={_currentVfo / 1e6:F6} MHz, hardware={hardwareVfo / 1e6:F6} MHz");
        sb.AppendLine($"Frequency calibration table: {(string.IsNullOrEmpty(freqCalText) ? "flat" : freqCalText)}");
        var renderTier = RenderCapability.Tier >> 16;
        var gpuRestartPending = GpuRenderingPolicy.IsRestartRequired(_gpuRenderingEnabled, App.AppliedGpuRenderingEnabled);
        sb.AppendLine($"GPU rendering: enabled={_gpuRenderingEnabled}, appliedEnabled={App.AppliedGpuRenderingEnabled}, processRenderMode={RenderOptions.ProcessRenderMode}, renderTier={renderTier}, hardwareAccelerated={GpuRenderingPolicy.IsHardwareAccelerated(App.AppliedGpuRenderingEnabled, renderTier)}, restartRequired={gpuRestartPending}, summary={GpuRenderingPolicy.FormatSummary(_gpuRenderingEnabled, renderTier)}");
        var lastWatchdogText = _lastWatchdogRestartTickMs > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{Math.Max(0.0, (Environment.TickCount64 - _lastWatchdogRestartTickMs) / 1000.0):0.0} s ago")
            : "none";
        sb.AppendLine($"DSP thread tuning: configured={ThreadTuningPolicy.FormatSummary(_dspThreadPriority, _dspThreadAffinityCore)} (priority={_dspThreadPriority}, affinityCore={_dspThreadAffinityCore}), active={ThreadTuningPolicy.FormatSummary(audioStatus.ActiveDspThreadPriority, audioStatus.ActiveDspThreadAffinityCore)} (priority={audioStatus.ActiveDspThreadPriority}, affinityCore={audioStatus.ActiveDspThreadAffinityCore}), logicalCores={Environment.ProcessorCount}");
        sb.AppendLine($"Watchdog: enabled={_watchdogEnabled}, stallSeconds={_watchdogStallSeconds}, restarts={_watchdogRestartCount}, lastRestart={lastWatchdogText}, dataAge={audioStatus.DataAgeSeconds:0.0} s, dspAge={audioStatus.DspAgeSeconds:0.0} s, stalled={_engine.IsStreamStalled(_watchdogStallSeconds)}");
        sb.AppendLine($"Crash recovery: checkpoint={CrashRecoveryStore.DefaultPath}, present={CrashRecoveryStore.Exists()}, lastRecovered={(_lastRecoveredAt.HasValue ? _lastRecoveredAt.Value.ToString("O", CultureInfo.InvariantCulture) : "none")}");
        sb.AppendLine($"Gain: auto={_gainAuto}, tenthDb={_gainTenthDb}");
        sb.AppendLine($"RTL gain table: {RtlGainTablePolicy.FormatSummary(_rtlGainTable)} (built-in steps={_builtInTunerGains.Length}, effective steps={_tunerGains.Length})");
        var r82xxVgaText = _r82xxVgaIndex >= R82xxGainPolicy.VgaAgcIndex
            ? "AGC"
            : $"{_r82xxVgaIndex} ({R82xxGainPolicy.FormatStageGain(R82xxGainPolicy.VgaStage, _r82xxVgaIndex)})";
        sb.AppendLine($"R82xx gain distribution: supported={_r82xxGainStagesSupported}, configured={R82xxGainPolicy.FormatSummary(_r82xxGainDistribution)}, active LNA={_r82xxLnaIndex} ({R82xxGainPolicy.FormatStageGain(R82xxGainPolicy.LnaStage, _r82xxLnaIndex)}), Mixer={_r82xxMixerIndex} ({R82xxGainPolicy.FormatStageGain(R82xxGainPolicy.MixerStage, _r82xxMixerIndex)}), VGA={r82xxVgaText}");
        var gainStageText = _gainStages.Length == 0
            ? "none"
            : string.Join(", ", _gainStages.Select(s => $"{s.Label}={GainStagePolicy.FormatDb(s.TenthDb)} [{s.MinTenthDb / 10.0:0.0}-{s.MaxTenthDb / 10.0:0.0} dB step {s.StepTenthDb / 10.0:0.0}]"));
        sb.AppendLine($"Frontend gain stages: supported={_gainStagesSupported}, {gainStageText}");
        sb.AppendLine($"RTL AGC: {_rtlAgc}, tuning supported={_rtlAgcTuningSupported}, threshold={_rtlAgcThreshold}, attack={_rtlAgcAttack}, decay={_rtlAgcDecay}, Bias-T: {_biasTee}, Swap I/Q: {_swapIq}");
        sb.AppendLine($"Receiver profile: {_activeReceiverProfileKey}, I/Q swap profiles: {SwapIqProfileStore.Serialize(_swapIqProfiles)}, Bias-T profiles: {BiasTeeProfileStore.Serialize(_biasTeeProfiles)}");
        sb.AppendLine($"USB transfer buffers: configured={_usbBufferCount} x {_usbBufferSizeKb} KB, active={_activeUsbBufferCount} x {_activeUsbBufferSizeKb} KB, supported={_usbTransferSupported}");
        var streamArgsConfigured = SoapyStreamArgsPolicy.FormatSummary(SoapyStreamArgsPolicy.ToArray(_soapyStreamArgs));
        sb.AppendLine($"SoapySDR stream args: configured={streamArgsConfigured}, active={SoapyStreamArgsPolicy.FormatSummary(_activeSoapyStreamArgs)}, supported={SdrReceiverCatalog.Get(_selectedModelId).Backend == SdrBackendKind.SoapySdr}");
        var moduleSearchPathsConfigured = SoapyModuleSearchPathPolicy.FormatSummary(_soapyModuleSearchPaths);
        var moduleSearchPathsActive = SoapyModuleSearchPathPolicy.FormatSummary(SoapySdrNative.GetModuleSearchPaths());
        var moduleCount = SoapySdrNative.GetModules().Count;
        var pluginPathEnv = Environment.GetEnvironmentVariable(SoapyModuleSearchPathPolicy.PluginPathEnvironmentVariable);
        sb.AppendLine($"SoapySDR module search paths: configured={moduleSearchPathsConfigured}, active={moduleSearchPathsActive}, modules={moduleCount}, supported={SdrReceiverCatalog.Get(_selectedModelId).Backend == SdrBackendKind.SoapySdr}");
        sb.AppendLine($"SoapySDR plugin path env: {(string.IsNullOrWhiteSpace(pluginPathEnv) ? "none" : pluginPathEnv)}");
        sb.AppendLine($"Tuner IF filter: {TunerFilterBandwidthPolicy.Label(_tunerFilterBandwidth)} ({TunerFilterBandwidthPolicy.FormatHz(TunerFilterBandwidthPolicy.ResolveHz(_tunerFilterBandwidth))}), supported={_tunerFilterBandwidthSupported}");
        sb.AppendLine($"FM stereo: {_fmStereoEnabled}, pilot threshold={_fmPilotLockThresholdPercent.ToString("0.0#", CultureInfo.InvariantCulture)}%, blend={_fmStereoBlendPercent.ToString("0", CultureInfo.InvariantCulture)}%, SSB offset: {_ssbOffsetHz:0} Hz");
        var cwWindowText = _cwDecoderWindow?.IsVisible == true ? "visible" : "hidden";
        sb.AppendLine($"CW: pitch={_cwPitchHz.ToString("0", CultureInfo.InvariantCulture)} Hz, bandwidth={_cwBandwidthHz.ToString("0", CultureInfo.InvariantCulture)} Hz, decoder={(_cwDecoderEnabled ? "on" : "off")}, WPM={_cwWpm.ToString("0", CultureInfo.InvariantCulture)}, threshold={_cwThresholdPercent.ToString("0", CultureInfo.InvariantCulture)}%, window={cwWindowText}");
        sb.AppendLine($"SSB passband: low={_ssbLowCutHz.ToString("0", CultureInfo.InvariantCulture)} Hz, high={_ssbHighCutHz.ToString("0", CultureInfo.InvariantCulture)} Hz, width={(_ssbHighCutHz - _ssbLowCutHz).ToString("0", CultureInfo.InvariantCulture)} Hz");
        sb.AppendLine($"FM IF bandwidth: {_currentBandwidth:0} Hz, FM noise reduction: {_fmNoiseReductionPercent.ToString("0", CultureInfo.InvariantCulture)}%");
        sb.AppendLine($"Auto noise floor: enabled={_autoNoiseFloorEnabled}, line={_noiseFloorLineEnabled}, noiseFloor={_noiseFloorTracker.NoiseFloorDb:0.0} dBFS, reference={_noiseFloorTracker.ReferenceFloorDb:0} dB");
        var rds = _rdsState;
        sb.AppendLine($"RDS: synced={rds.Synced}, PI=0x{rds.PiCode:X4}, station={rds.ProgramService}, PTY={rds.ProgramType} {rds.ProgramTypeName}, clock={(rds.Clock.HasValue ? rds.Clock.Value.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture) : "none")}, radiotext={rds.RadioText}, groups={rds.GroupsDecoded}");
        sb.AppendLine($"Noise reduction: NB={_nbEnabled}/{_nbLevel:0} ANL={_anlEnabled}/{_anlLevel:0} Notch={_notchEnabled}/{_notchFrequencyHz:0} AutoNotch={_autoNotchEnabled}/{_autoNotchLevel:0}");
        sb.AppendLine($"Spectral NR: {SpectralNoiseReductionPolicy.FormatSummary(_spectralNrEnabled, _spectralNrMode, _spectralNrStrength)}");
        sb.AppendLine($"Adaptive filter: {AdaptiveFilterPolicy.FormatSummary(_adaptiveFilterEnabled, _adaptiveFilterMode, _adaptiveFilterStrength)}");
        sb.AppendLine($"Audio equalizer: {AudioEqualizerPolicy.FormatDiagnostics(_equalizerEnabled, _equalizerGains)}");
        var calibrationBand = GetActiveCalibrationBand();
        var calibrationCorrection = calibrationBand == null ? 0.0 : GainCalibrationStore.GetCorrection(_gainCalibration, calibrationBand.Name);
        var calibrationText = GainCalibrationStore.Serialize(_gainCalibration);
        var scaleName = _signalScaleDbm ? "dBm" : _signalScaleSPoints ? "S Points" : "dBFS";
        sb.AppendLine($"Signal scale: {scaleName}, sensitivity offset: {_signalMeterOffsetDb:0} dB, band correction: {FormatSignedDb(calibrationCorrection)} ({calibrationBand?.Name ?? "outside band presets"}), antenna/cable offset: {SignalScale.FormatSignedOffsetDb(_antennaOffsetDb)}, dBm offset: {SignalScale.FormatSignedOffsetDb(_signalDbmOffsetDb)}");
        sb.AppendLine($"Gain calibration: {(string.IsNullOrEmpty(calibrationText) ? "flat" : calibrationText)}");
        var receiverS9 = GetReceiverS9OffsetDb();
        var bandS9 = GetBandS9OffsetDb();
        var s9Text = S9CalibrationStore.Serialize(_s9ReceiverOffsets);
        var bandS9Text = S9CalibrationStore.Serialize(_s9BandOffsets);
        sb.AppendLine($"S9 calibration: nominal={SignalScale.S9Dbfs:0.0} dBFS, receiver offset={SignalScale.FormatSignedOffsetDb(receiverS9)} ({(_activeReceiverProfileKey.Length == 0 ? "no profile" : _activeReceiverProfileKey)}), band offset={SignalScale.FormatSignedOffsetDb(bandS9)} ({calibrationBand?.Name ?? "outside band presets"}), effective={GetEffectiveS9ReferenceDbfs():0.0} dBFS");
        sb.AppendLine($"S9 receiver offsets: {(string.IsNullOrEmpty(s9Text) ? "flat" : s9Text)}");
        sb.AppendLine($"S9 band offsets: {(string.IsNullOrEmpty(bandS9Text) ? "flat" : bandS9Text)}");
        sb.AppendLine($"Device open retries: {_deviceOpenRetries}, timeout: {_deviceOpenTimeoutMs} ms");
        return sb.ToString();
    }

    private string BuildDeviceInfo()
    {
        var sb = new StringBuilder();
        var model = SdrReceiverCatalog.Get(_selectedModelId);
        sb.AppendLine($"Selected manufacturer: {_selectedManufacturer}");
        sb.AppendLine($"Selected model: {model.Model} ({model.Id})");
        sb.AppendLine($"Selected device index: {_selectedDeviceIndex}");
        sb.AppendLine($"Pinned device serial: {(_pinnedDeviceSerial.Length == 0 ? "none" : _pinnedDeviceSerial)}");
        var selectedDevice = _devices.Count > 0 && _selectedDeviceIndex >= 0 && _selectedDeviceIndex < _devices.Count
            ? _devices[_selectedDeviceIndex].DisplayName
            : "none";
        sb.AppendLine($"Selected device: {selectedDevice}");
        sb.AppendLine();
        sb.AppendLine("Detected devices for selected model:");
        try
        {
            var devices = SdrReceiverFactory.GetDevices(model);
            if (devices.Count == 0) sb.AppendLine("  (none)");
            foreach (var device in devices)
            {
                sb.AppendLine($"  [{device.Index}] {device.DisplayName} | manufacturer={device.Manufacturer} | product={device.Product} | serial={device.Serial} | driver={device.DriverKey}");
            }
        }
        catch (Exception ex)
        {
            sb.AppendLine($"  Error: {ex.Message}");
        }

        sb.AppendLine();
        sb.AppendLine("Tuner info:");
        var status = _engine.GetStatus();
        sb.AppendLine($"  Tuner: {status.TunerName}");
        var devicePpmBand = GetActivePpmBand();
        sb.AppendLine($"  PPM: base={_ppm}, band={PpmBandCalibrationPolicy.Label(devicePpmBand)}, offset={GetPpmBandOffset(devicePpmBand)}, effective={GetEffectivePpm()}, engine={status.Ppm}");
        sb.AppendLine($"  Gain steps: {string.Join(", ", status.TunerGainsTenthDb.Select(g => (g / 10.0).ToString("0.0", CultureInfo.InvariantCulture)))}");
        sb.AppendLine($"  Built-in gain steps: {string.Join(", ", status.BuiltInTunerGainsTenthDb.Select(g => (g / 10.0).ToString("0.0", CultureInfo.InvariantCulture)))}");
        var statusR82xxVgaText = status.R82xxVgaIndex >= R82xxGainPolicy.VgaAgcIndex
            ? "AGC"
            : $"{status.R82xxVgaIndex} ({R82xxGainPolicy.FormatStageGain(R82xxGainPolicy.VgaStage, status.R82xxVgaIndex)})";
        sb.AppendLine($"  R82xx gain distribution supported: {status.R82xxGainStagesSupported}, LNA={status.R82xxLnaIndex} ({R82xxGainPolicy.FormatStageGain(R82xxGainPolicy.LnaStage, status.R82xxLnaIndex)}), Mixer={status.R82xxMixerIndex} ({R82xxGainPolicy.FormatStageGain(R82xxGainPolicy.MixerStage, status.R82xxMixerIndex)}), VGA={statusR82xxVgaText}");
        sb.AppendLine($"  Frontend gain stages supported: {status.GainStagesSupported} ({string.Join(", ", status.GainStages.Select(s => $"{s.Name} {s.MinTenthDb / 10.0:0.0}-{s.MaxTenthDb / 10.0:0.0} dB step {s.StepTenthDb / 10.0:0.0}"))})");
        sb.AppendLine($"  USB transfer buffers supported: {status.UsbTransferSupported}, active={status.UsbBufferCount} x {status.UsbBufferSizeKb} KB");
        sb.AppendLine($"  SoapySDR stream args: {SoapyStreamArgsPolicy.FormatSummary(status.StreamArgs)}");
        sb.AppendLine($"  SoapySDR module search paths: configured={SoapyModuleSearchPathPolicy.FormatSummary(_soapyModuleSearchPaths)}, active={SoapyModuleSearchPathPolicy.FormatSummary(SoapySdrNative.GetModuleSearchPaths())}, modules={SoapySdrNative.GetModules().Count}");
        sb.AppendLine($"  Tuner IF filter supported: {status.TunerFilterBandwidthSupported}, mode={TunerFilterBandwidthPolicy.Label(status.TunerFilterBandwidth)}");
        sb.AppendLine($"  Sensors supported: {status.SensorsSupported}, count: {status.Sensors.Length}");
        if (status.Sensors.Length == 0) sb.AppendLine("    (none)");
        foreach (var sensor in status.Sensors) sb.AppendLine($"    {SensorPolicy.FormatLine(sensor)}");
        sb.AppendLine($"  GPIO supported: {status.GpioSupported}, banks: {status.GpioBanks.Length}");
        if (status.GpioBanks.Length == 0) sb.AppendLine("    (none)");
        foreach (var bank in status.GpioBanks) sb.AppendLine($"    {GpioPolicy.FormatBankLine(bank)}");
        sb.AppendLine($"  Upconverter supported: {status.UpconverterSupported}, enabled: {status.UpconverterEnabled}, LO: {UpconverterPolicy.FormatLoMhz(status.UpconverterLoHz)} MHz, mode: {UpconverterPolicy.Label(status.UpconverterMode)}, spectrum inverted: {UpconverterPolicy.InvertsSpectrum(status.UpconverterMode)}, hardware center: {status.HardwareCenterFrequency / 1e6:F6} MHz");
        sb.AppendLine($"  I/Q imbalance correction: enabled={status.IqImbalanceEnabled}, amplitude={IqImbalancePolicy.FormatAmplitudeDb(status.IqImbalanceAmplitudeDb)}, phase={IqImbalancePolicy.FormatPhaseDeg(status.IqImbalancePhaseDeg)}");
        sb.AppendLine($"  RTL AGC supported: {status.RtlAgcSupported}, tuning supported: {status.RtlAgcTuningSupported}");
        sb.AppendLine($"  Bias-T supported: {status.BiasTeeSupported}");
        sb.AppendLine($"  Direct sampling supported: {status.DirectSamplingSupported}");
        sb.AppendLine($"  Clock source supported: {status.ClockSourceSupported} ({string.Join(", ", status.ClockSources)})");
        sb.AppendLine($"  Time source supported: {status.TimeSourceSupported} ({string.Join(", ", status.TimeSources)})");
        sb.AppendLine($"  Antenna port supported: {status.AntennaSupported} ({string.Join(", ", status.Antennas)}), current: {(string.IsNullOrWhiteSpace(status.Antenna) ? "Default" : status.Antenna)}");
        return sb.ToString();
    }

    private string BuildAudioDeviceInfo()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Audio output devices:");
        try
        {
            var devices = SdrEngine.GetAudioOutputDevices();
            foreach (var device in devices)
            {
                sb.AppendLine($"  {(device.IsDefault ? "* " : "  ")}{device.Name} | id={device.DeviceId ?? "default"}");
            }
        }
        catch (Exception ex)
        {
            sb.AppendLine($"  Error: {ex.Message}");
        }

        sb.AppendLine($"Selected audio device id: {_selectedAudioDeviceId ?? "system default"}");
        return sb.ToString();
    }

    private static string BuildReceiverCatalogInfo()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Receiver catalog:");
        foreach (var model in SdrReceiverCatalog.All)
        {
            sb.AppendLine($"  {model.Manufacturer} | {model.Model} | id={model.Id} | backend={model.Backend} | driver={model.DriverKey} | tuner={model.TunerName}");
        }

        return sb.ToString();
    }

    private void LoadSettings()
    {
        AppSettings settings;
        var profilePath = CommandLineRuntime.Options.ProfilePath;
        string settingsSource;
        if (!string.IsNullOrEmpty(profilePath))
        {
            settings = ProfileStore.Load(profilePath);
            settingsSource = $"profile {profilePath}";
            AppLog.Info($"Loading profile: {profilePath}");
        }
        else if (App.RecoveredSnapshot != null)
        {
            settings = App.RecoveredSnapshot.Settings;
            settingsSource = "recovery checkpoint";
        }
        else
        {
            var config = ConfigFile.FindExisting();
            if (config == null || !ConfigFile.TryLoad(config, out settings))
            {
                settings = SettingsStore.Load();
                settingsSource = "settings.json fallback";
            }
            else
            {
                settingsSource = config.Path;
            }
        }

        var startupProfileName = ProfileStore.NormalizeName(settings.StartupProfile);
        AppLog.Info($"Settings source: {settingsSource}");
        _startupProfileMissingWarning = string.Empty;
        if (string.IsNullOrEmpty(profilePath) && App.RecoveredSnapshot == null)
        {
            var startupPath = ProfileStore.ResolveStartupProfilePath(settings);
            if (startupPath != null)
            {
                settings = ProfileStore.Load(startupPath);
                settings.StartupProfile = startupProfileName;
                AppLog.Info($"Loading startup profile: {startupPath}");
            }
            else if (ProfileStore.IsStartupProfileMissing(settings))
            {
                _startupProfileMissingWarning = $"Startup profile '{startupProfileName}' not found — using saved settings";
                AppLog.Warning(_startupProfileMissingWarning);
            }
        }

        _startupProfile = startupProfileName;
        _profileAutoSelectByBand = settings.ProfileAutoSelectByBand;
        _profileAutoSelectBySerial = settings.ProfileAutoSelectBySerial;
        if (string.IsNullOrEmpty(profilePath) && App.RecoveredSnapshot == null && _startupProfileMissingWarning.Length == 0)
        {
            var autoPath = ProfileStore.AutoSelectProfile(
                settings.VfoFrequencyHz,
                settings.PinnedDeviceSerial,
                _profileAutoSelectByBand,
                _profileAutoSelectBySerial);
            if (autoPath != null)
            {
                var autoSettings = ProfileStore.Load(autoPath);
                autoSettings.StartupProfile = startupProfileName;
                autoSettings.ProfileAutoSelectByBand = _profileAutoSelectByBand;
                autoSettings.ProfileAutoSelectBySerial = _profileAutoSelectBySerial;
                settings = autoSettings;
                AppLog.Info($"Auto-selected profile: {autoPath}");
            }
        }

        ApplySettings(settings, hotApply: false);
        if (_startupProfileMissingWarning.Length > 0) ShowToast(_startupProfileMissingWarning, error: true);
    }

    private void ApplySettings(AppSettings settings, bool hotApply)
    {
        _logLevel = LogPolicy.NormalizeLevel(settings.LogLevel);
        _logRotationSizeMb = LogPolicy.NormalizeRotationSizeMb(settings.LogRotationSizeMb);
        _logMaxFiles = LogPolicy.NormalizeMaxFiles(settings.LogMaxFiles);
        ApplyLoggingConfiguration();
        _theme = settings.Theme;
        _accent = settings.AccentColor;
        _wheelMode = settings.WheelMode;
        _dpiAwareness = settings.DpiAwareness;
        _fontScalePercent = UiFontScale.NormalizePercent(settings.FontScalePercent);
        _profileAutoSelectByBand = settings.ProfileAutoSelectByBand;
        _profileAutoSelectBySerial = settings.ProfileAutoSelectBySerial;
        if (!hotApply)
        {
            _monitorLayouts = MonitorLayoutStore.Parse(settings.MonitorLayouts);
            _lastMonitorId = settings.LastMonitorId ?? string.Empty;
            _detachedPanelLayouts = DetachedPanelLayoutStore.Parse(settings.DetachedPanelLayouts);
            LoadDetachedPanels(settings.DetachedPanels);
        }
        _leftPanelWidth = PanelLayoutPresetStore.NormalizeWidth(settings.LeftPanelWidth, PanelLayoutPresetStore.DefaultLeftPanelWidth);
        _rightPanelWidth = PanelLayoutPresetStore.NormalizeWidth(settings.RightPanelWidth, PanelLayoutPresetStore.DefaultRightPanelWidth);
        _panelLayoutPresets = PanelLayoutPresetStore.Parse(settings.PanelLayoutPresets);
        _shortcuts = KeyboardShortcuts.Read(settings);
        _panelVisible["Frequency"] = settings.ShowFrequencyPanel;
        _panelVisible["Demodulation"] = settings.ShowDemodulationPanel;
        _panelVisible["Noise reduction"] = settings.ShowNoiseReductionPanel;
        _panelVisible["Compressor"] = settings.ShowCompressorPanel;
        _panelVisible["Audio"] = settings.ShowAudioPanel;
        _panelVisible["Hardware"] = settings.ShowHardwarePanel;
        _panelVisible["Band presets"] = settings.ShowBandPresetsPanel;
        _panelVisible["Band scanner"] = settings.ShowBandScannerPanel;
        _panelVisible["Display controls"] = settings.ShowDisplayControlsPanel;
        _statusVisible["Receiver status"] = settings.ShowStatusReceiver;
        _statusVisible["Sample rate"] = settings.ShowStatusSampleRate;
        _statusVisible["Tuner"] = settings.ShowStatusTuner;
        _statusVisible["FFT size"] = settings.ShowStatusFft;
        _statusVisible["Hint"] = settings.ShowStatusHint;
        _statusVisible["Audio output"] = settings.ShowStatusAudio;
        _statusVisible["Buffer status"] = settings.ShowStatusBuffer;
        Display.MouseWheelMode = _wheelMode;
        ApplyShortcutMap();
        UiFontScale.Initialize();
        UiFontScale.Apply(_fontScalePercent / 100.0);
        UiFontScale.ApplyToElement(ViewButton?.ContextMenu);
        Display.RefreshFontScale();
        ThemeManager.Apply(_theme, _accent);
        DwmInterop.ApplyTheme(this, _theme);
        Display.ApplyTheme();
        SignalMeter.ApplyTheme();

        _initializing = true;
        try
        {
            _selectedManufacturer = SdrReceiverCatalog.Manufacturers.Contains(settings.SelectedManufacturer)
                ? settings.SelectedManufacturer
                : SdrReceiverCatalog.Default.Manufacturer;
            var models = SdrReceiverCatalog.ForManufacturer(_selectedManufacturer);
            var model = models.FirstOrDefault(m => m.Id == settings.SelectedModelId) ?? models[0];
            _selectedModelId = model.Id;
            ManufacturerCombo.ItemsSource = SdrReceiverCatalog.Manufacturers;
            ManufacturerCombo.SelectedItem = _selectedManufacturer;
            ModelCombo.ItemsSource = models;
            ModelCombo.DisplayMemberPath = "Model";
            ModelCombo.SelectedItem = model;

            _selectedDeviceIndex = Math.Max(0, settings.SelectedDeviceIndex);
            _pinnedDeviceSerial = DeviceSerialPinPolicy.NormalizeSerial(settings.PinnedDeviceSerial);
            UpdateDeviceSerialPinUi();
            _selectedAudioDeviceId = settings.SelectedAudioDeviceId;
            _audioExclusiveMode = settings.AudioExclusiveMode;
            _audioLatencyMs = AudioOutputPolicy.NormalizeLatencyMs(settings.AudioLatencyMs);
            _audioJitterBufferMs = AudioOutputPolicy.NormalizeJitterBufferMs(settings.AudioJitterBufferMs);
            _audioOutputSampleRate = AudioOutputPolicy.NormalizeSampleRate(settings.AudioOutputSampleRate);
            _audioChannelMode = AudioChannelRoutingPolicy.NormalizeMode(settings.AudioChannelMode);
            _audioChannelMapping = AudioChannelRoutingPolicy.NormalizeMapping(settings.AudioChannelMapping);
            _audioBufferError = string.Empty;
            AudioSampleRateCombo.SelectedIndex = _audioOutputSampleRate switch
            {
                44_100 => 0,
                96_000 => 2,
                _ => 1,
            };
            AudioExclusiveSwitch.IsChecked = _audioExclusiveMode;
            AudioChannelModeCombo.SelectedIndex = _audioChannelMode switch
            {
                AudioChannelMode.Left => 1,
                AudioChannelMode.Right => 2,
                AudioChannelMode.MonoMix => 3,
                _ => 0,
            };
            AudioChannelMappingCombo.SelectedIndex = _audioChannelMapping switch
            {
                AudioChannelMapping.Swap => 1,
                AudioChannelMapping.LeftOnly => 2,
                AudioChannelMapping.RightOnly => 3,
                _ => 0,
            };
            AudioLatencyBox.Text = _audioLatencyMs.ToString(CultureInfo.InvariantCulture);
            AudioJitterBufferBox.Text = _audioJitterBufferMs.ToString(CultureInfo.InvariantCulture);
            _engine.SetAudioChannelRouting(_audioChannelMode, _audioChannelMapping);
            _engine.SetAudioOutputSettings(_audioExclusiveMode, _audioLatencyMs, _audioJitterBufferMs, _audioOutputSampleRate);
            UpdateAudioOutputUi();

            _upconverterEnabled = settings.UpconverterEnabled && model.Backend == SdrBackendKind.RtlSdr;
            _upconverterLoHz = UpconverterPolicy.NormalizeLoHz(settings.UpconverterLoHz);
            _upconverterMode = UpconverterPolicy.NormalizeModeForLo(_upconverterLoHz, settings.UpconverterMode);
            _directSamplingMode = _upconverterEnabled ? DirectSamplingMode.Off : settings.DirectSampling;
            DirectSamplingCombo.SelectedIndex = _directSamplingMode switch
            {
                DirectSamplingMode.I => 1,
                DirectSamplingMode.Q => 2,
                DirectSamplingMode.Auto => 3,
                _ => 0,
            };
            Display.MinFrequencyHz = MinFrequency;

            _currentVfo = Math.Clamp(settings.VfoFrequencyHz, MinFrequency, MaxFrequency);
            _currentCenter = _currentVfo;
            _currentMode = settings.Mode;
            _amDetector = Enum.IsDefined(typeof(AmDetectorMode), settings.AmDetector)
                ? settings.AmDetector
                : AmDetectorMode.Envelope;
            var ssbCuts = SsbPassbandPolicy.Normalize(settings.SsbLowCutHz, settings.SsbHighCutHz);
            _ssbLowCutHz = ssbCuts.LowCutHz;
            _ssbHighCutHz = ssbCuts.HighCutHz;
            _ssbOffsetHz = (_ssbLowCutHz + _ssbHighCutHz) * 0.5;
            _fmNoiseReductionPercent = FmNoiseReductionPolicy.NormalizePercent(settings.FmNoiseReductionPercent);
            _cwPitchHz = CwPolicy.NormalizePitchHz(settings.CwPitchHz);
            _cwBandwidthHz = CwPolicy.NormalizeBandwidthHz(settings.CwBandwidthHz);
            _cwDecoderEnabled = settings.CwDecoderEnabled;
            _cwWpm = CwPolicy.NormalizeWpm(settings.CwDecoderWpm);
            _cwThresholdPercent = CwPolicy.NormalizeThresholdPercent(settings.CwDecoderThresholdPercent);
            _currentBandwidth = _currentMode == DemodMode.CW
                ? CwPolicy.NormalizeBandwidthHz(settings.BandwidthHz)
                : _currentMode is DemodMode.USB or DemodMode.LSB
                    ? _ssbHighCutHz - _ssbLowCutHz
                    : Math.Clamp(settings.BandwidthHz, 500.0, 300000.0);
            if (_currentMode == DemodMode.CW) _cwBandwidthHz = _currentBandwidth;
            _bandPresets = BandPlanStore.Parse(settings.BandPlan);
            BuildBandButtons();
            _currentBand = _bandPresets[Math.Clamp(settings.BandIndex, 0, _bandPresets.Count - 1)];
            _scanDwellMs = ScanDwellPolicy.Normalize(settings.ScanDwellMs);
            _scanResumeDelayMs = ScanResumePolicy.Normalize(settings.ScanResumeDelayMs);
            _scanSkipRanges = ScanSkipListStore.Parse(settings.ScanSkipList);
            _scanMode = settings.ScanMode;
            _scanAutoThreshold = settings.ScanAutoThreshold;
            _scanSourceKey = string.IsNullOrWhiteSpace(settings.ScanSource) ? "band" : settings.ScanSource.Trim();
            _scanRanges = ScanRangeStore.Parse(settings.ScanRanges);
            _memoryBanks = MemoryBankStore.Parse(settings.MemoryBanks);
            _priorityEnabled = settings.PriorityEnabled;
            _priorityFrequencyHz = PriorityPolicy.NormalizeFrequencyHz(settings.PriorityFrequencyHz);
            _priorityIntervalMs = PriorityPolicy.NormalizeIntervalMs(settings.PriorityIntervalMs);
            _priorityChecking = false;
            _scanToneFilterEnabled = settings.ScanToneFilterEnabled;
            if (ScanToneFilterSwitch != null) ScanToneFilterSwitch.IsChecked = _scanToneFilterEnabled;
            _toneScanDurationSeconds = Math.Clamp(settings.ToneScanDurationSeconds, 1, 60);
            if (ToneScanDurationBox != null) ToneScanDurationBox.Text = _toneScanDurationSeconds.ToString(CultureInfo.InvariantCulture);
            _scanHistoryLogEnabled = settings.ScanHistoryLogEnabled;
            SetScanHistorySwitch(_scanHistoryLogEnabled);
            ScanHistoryStatusText.Text = _scanHistoryLogEnabled ? "Scan history logging enabled · starts with receiver" : "Not logging scan history";
            ScanModeCombo.SelectedIndex = _scanMode switch
            {
                ScanMode.Stop => 0,
                ScanMode.Loop => 2,
                _ => 1,
            };
            AutoThresholdSwitch.IsChecked = _scanAutoThreshold;
            PrioritySwitch.IsChecked = _priorityEnabled;
            ScanDwellSlider.Value = _scanDwellMs;
            ScanResumeSlider.Value = _scanResumeDelayMs;
            UpdateAutoThresholdSummary();
            UpdateScanTimingUi();
            UpdateScanSkipSummary();
            UpdatePriorityUi();
            RebuildScanSources();
            UpdateScanInfo();
            SetModeRadio(_currentMode);
            if (_currentMode is DemodMode.USB or DemodMode.LSB)
            {
                _currentBandwidth = _ssbHighCutHz - _ssbLowCutHz;
                Display.BandwidthHz = _currentBandwidth;
            }
            else
            {
                var targetKHz = SetBandwidthUiForMode(_currentMode, _currentBandwidth);
                _currentBandwidth = targetKHz * 1000.0;
                Display.BandwidthHz = _currentBandwidth;
            }

            UpdateBandwidthLabel();
            SetStepCombo(settings.StepHz);
            UpdateScanInfo();

            _squelch = Math.Clamp(settings.SquelchDb, -100.0, 0.0);
            SquelchSlider.Value = _squelch;
            _squelchMode = SquelchPolicy.NormalizeMode(settings.SquelchMode);
            _ctcssToneHz = ToneSquelchPolicy.NormalizeCtcss(settings.CtcssToneHz);
            _dcsCode = ToneSquelchPolicy.NormalizeDcs(settings.DcsCode);
            _dcsPolarity = ToneSquelchPolicy.NormalizePolarity(settings.DcsPolarity);
            _updatingToneSquelch = true;
            SquelchModeCombo.SelectedIndex = _squelchMode switch
            {
                SquelchMode.Off => 0,
                SquelchMode.Ctcss => 2,
                SquelchMode.Dcs => 3,
                _ => 1,
            };
            SelectCtcssTone(_ctcssToneHz);
            SelectDcsCode(_dcsCode);
            SelectDcsPolarity(_dcsPolarity);
            _updatingToneSquelch = false;
            UpdateToneSquelchUi();
            UpdateSquelchLabel();
            ApplyToneSquelchSettings(showToast: false);

            _volume = Math.Clamp(settings.Volume, 0.0, 1.0);
            VolumeSlider.Value = _volume * 100.0;
            UpdateVolumeLabel();

            _repeaterShift = RepeaterShiftPolicy.NormalizeMode(settings.RepeaterShift);
            _repeaterOffsetHz = RepeaterShiftPolicy.NormalizeOffsetHz(settings.RepeaterOffsetHz);
            _updatingRepeater = true;
            RepeaterShiftCombo.SelectedIndex = _repeaterShift switch
            {
                RepeaterShiftMode.Plus => 1,
                RepeaterShiftMode.Minus => 2,
                _ => 0,
            };
            RepeaterOffsetBox.Text = (_repeaterOffsetHz / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
            UpdateRepeaterUi();
            _updatingRepeater = false;

            _muted = settings.Muted;
            _scanAudioMuted = false;
            MuteToggle.IsChecked = _muted;

            _recordFormat = RecordingFormatPolicy.Normalize(settings.RecordFormat);
            _recordFormatHintText = string.Empty;
            _recordFormatHintIsError = false;
            RecordFormatCombo.SelectedIndex = _recordFormat switch
            {
                RecordingFormat.Flac => 1,
                RecordingFormat.Ogg => 2,
                _ => 0,
            };
            UpdateRecordFormatUi();
            _engine.SetRecordingFormat(_recordFormat);

            var scheduleStart = RecordSchedulePolicy.DefaultStartMinutes;
            var scheduleStop = RecordSchedulePolicy.DefaultStopMinutes;
            RecordSchedulePolicy.NormalizeTimes(settings.RecordScheduleStart, settings.RecordScheduleStop, out scheduleStart, out scheduleStop);
            _recordScheduleEnabled = settings.RecordScheduleEnabled;
            _recordScheduleStartMinutes = scheduleStart;
            _recordScheduleStopMinutes = scheduleStop;
            _recordScheduleWasInWindow = false;
            _scheduledRecordingActive = false;
            _recordScheduleError = string.Empty;
            _recordScheduleHintText = string.Empty;
            _recordScheduleHintIsError = false;
            RecordScheduleStartBox.Text = RecordSchedulePolicy.FormatTime(scheduleStart);
            RecordScheduleStopBox.Text = RecordSchedulePolicy.FormatTime(scheduleStop);
            RecordScheduleSwitch.IsChecked = _recordScheduleEnabled;
            UpdateRecordScheduleUi(DateTime.Now);

            _recordSplitMode = RecordingSplitPolicy.NormalizeMode(settings.RecordSplitMode);
            _recordSplitDurationSeconds = RecordingSplitPolicy.NormalizeDurationSeconds(settings.RecordSplitDurationSeconds);
            _recordSplitSizeMb = RecordingSplitPolicy.NormalizeSizeMb(settings.RecordSplitSizeMb);
            _recordSplitError = string.Empty;
            _recordSplitHintText = string.Empty;
            _recordSplitHintIsError = false;
            RecordSplitModeCombo.SelectedIndex = _recordSplitMode switch
            {
                RecordingSplitMode.Duration => 1,
                RecordingSplitMode.Size => 2,
                _ => 0,
            };
            UpdateRecordSplitValueBox();
            UpdateRecordSplitUi();
            _engine.SetRecordingSplit(_recordSplitMode, _recordSplitDurationSeconds, _recordSplitSizeMb);
            _iqRecording = false;
            _iqPlaybackActive = false;
            _lastIqRecordPath = null;
            _iqPlaybackPath = null;
            UpdateIqUi();

            _ppm = Math.Clamp(settings.Ppm, -100, 100);
            PpmSlider.Value = _ppm;
            _ppmHfOffset = PpmBandCalibrationPolicy.NormalizeOffset(settings.PpmHfOffset);
            _ppmVhfOffset = PpmBandCalibrationPolicy.NormalizeOffset(settings.PpmVhfOffset);
            _ppmUhfOffset = PpmBandCalibrationPolicy.NormalizeOffset(settings.PpmUhfOffset);
            PpmHfSlider.Value = _ppmHfOffset;
            PpmVhfSlider.Value = _ppmVhfOffset;
            PpmUhfSlider.Value = _ppmUhfOffset;
            _frequencyCalibration = FrequencyCalibrationStore.Parse(settings.FrequencyCalibrationTable);
            _frequencyCalibrationSummary = string.Empty;
            _gpuRenderingEnabled = settings.GpuRenderingEnabled;
            GpuRenderingSwitch.IsChecked = _gpuRenderingEnabled;
            ApplyGpuRendering(logChange: false);
            _dspThreadPriority = ThreadTuningPolicy.NormalizePriority(settings.DspThreadPriority);
            _dspThreadAffinityCore = ThreadTuningPolicy.NormalizeAffinityCore(settings.DspThreadAffinityCore);
            DspThreadPriorityCombo.SelectedIndex = PriorityToIndex(_dspThreadPriority);
            PopulateDspThreadCoreCombo();
            _watchdogEnabled = settings.WatchdogEnabled;
            _watchdogStallSeconds = StreamWatchdogPolicy.NormalizeStallSeconds(settings.WatchdogStallSeconds);
            _watchdogRestartCount = 0;
            _lastWatchdogRestartTickMs = 0;
            WatchdogSwitch.IsChecked = _watchdogEnabled;
            WatchdogTimeoutSlider.Value = _watchdogStallSeconds;
            UpdateDspThreadUi();
            UpdateWatchdogUi();
            UpdatePpmLabel();

            _gainAuto = settings.GainAuto;
            _gainTenthDb = settings.GainTenthDb;
            AutoGainSwitch.IsChecked = _gainAuto;
            _gainStageTenthDb.Clear();
            foreach (var pair in GainStageStore.Parse(settings.GainStageTable))
            {
                _gainStageTenthDb[pair.Key] = pair.Value;
            }
            _rtlGainTable = RtlGainTableStore.Parse(settings.RtlGainTable).ToList();
            _r82xxGainDistribution = R82xxGainPolicy.TryParseDistribution(settings.RtlGainDistribution, out var parsedDistribution)
                ? parsedDistribution
                : null;
            UpdateGainUi();
            UpdateGainTableUi();

            _rtlAgc = settings.RtlAgc;
            RtlAgcSwitch.IsChecked = _rtlAgc;
            _rtlAgcThreshold = RtlAgcTuningPolicy.NormalizeThreshold(settings.RtlAgcThreshold);
            _rtlAgcAttack = RtlAgcTuningPolicy.NormalizeAttack(settings.RtlAgcAttack);
            _rtlAgcDecay = RtlAgcTuningPolicy.NormalizeDecay(settings.RtlAgcDecay);
            RtlAgcThresholdSlider.Value = _rtlAgcThreshold;
            RtlAgcAttackSlider.Value = _rtlAgcAttack;
            RtlAgcDecaySlider.Value = _rtlAgcDecay;

            _biasTee = settings.BiasTee;
            BiasTeeSwitch.IsChecked = _biasTee;

            _swapIq = settings.SwapIq;
            _swapIqProfiles.Clear();
            foreach (var pair in SwapIqProfileStore.Parse(settings.SwapIqProfiles))
            {
                _swapIqProfiles[pair.Key] = pair.Value;
            }
            SwapIqSwitch.IsChecked = _swapIq;
            _biasTeeProfiles = BiasTeeProfileStore.Parse(settings.BiasTeeProfiles);

            _fmStereoEnabled = settings.FmStereoEnabled;
            FmStereoSwitch.IsChecked = _fmStereoEnabled;

            _fmDeEmphasis = settings.FmDeEmphasis;
            DeEmphasisCombo.SelectedIndex = _fmDeEmphasis switch
            {
                FmDeEmphasisMode.Us75 => 1,
                FmDeEmphasisMode.Off => 2,
                _ => 0,
            };

            _fmPilotLockThresholdPercent = FmStereoPolicy.NormalizePilotLockThresholdPercent(settings.FmPilotLockThresholdPercent);
            _fmStereoBlendPercent = FmStereoPolicy.NormalizeStereoBlendPercent(settings.FmStereoBlendPercent);

            _updatingSsbPassband = true;
            SsbLowCutSlider.Value = _ssbLowCutHz;
            SsbHighCutSlider.Value = _ssbHighCutHz;
            _updatingSsbPassband = false;
            UpdateSsbPassbandLabels();
            _updatingFmNr = true;
            FmNrSlider.Value = Math.Clamp(_fmNoiseReductionPercent, FmNrSlider.Minimum, FmNrSlider.Maximum);
            _updatingFmNr = false;
            UpdateFmNrLabel();
            _updatingCw = true;
            CwPitchSlider.Value = _cwPitchHz;
            _updatingCw = false;
            UpdateCwPitchLabel();

            _autoModeEnabled = settings.AutoModeEnabled;
            AutoModeSwitch.IsChecked = _autoModeEnabled;
            UpdateAutoModeUi();

            _agcMode = settings.AgcMode;
            AgcCombo.SelectedIndex = _agcMode switch
            {
                AgcMode.Off => 0,
                AgcMode.Fast => 1,
                AgcMode.Slow => 3,
                _ => 2,
            };
            _agcTargetLevelPercent = AgcPolicy.NormalizeTargetPercent(settings.AgcTargetLevelPercent);
            _agcAttackMs = AgcPolicy.NormalizeAttackMs(settings.AgcAttackMs);
            _agcReleaseMs = AgcPolicy.NormalizeReleaseMs(settings.AgcReleaseMs);
            _agcDecayMs = AgcPolicy.NormalizeDecayMs(settings.AgcDecayMs);

            _compressorEnabled = settings.CompressorEnabled;
            _compressorThresholdDb = Math.Clamp(settings.CompressorThresholdDb, -60.0, 0.0);
            _compressorRatio = Math.Clamp(settings.CompressorRatio, 1.0, 20.0);
            _compressorAttackMs = Math.Clamp(settings.CompressorAttackMs, 0.1, 100.0);
            _compressorReleaseMs = Math.Clamp(settings.CompressorReleaseMs, 10.0, 1000.0);
            CompressorSwitch.IsChecked = _compressorEnabled;
            CompressorThresholdSlider.Value = _compressorThresholdDb;
            CompressorRatioSlider.Value = _compressorRatio;
            CompressorAttackSlider.Value = _compressorAttackMs;
            CompressorReleaseSlider.Value = _compressorReleaseMs;
            UpdateCompressorUi();

            _signalScaleDbm = settings.SignalScaleDbm;
            _signalScaleSPoints = !_signalScaleDbm && settings.SignalScaleSPoints;
            SignalScaleCombo.SelectedIndex = _signalScaleDbm ? 2 : _signalScaleSPoints ? 1 : 0;
            _signalDbmOffsetDb = SignalScale.NormalizeDbmOffset(settings.SignalDbmOffsetDb);
            _antennaOffsetDb = SignalScale.NormalizeAntennaOffset(settings.AntennaOffsetDb);
            SignalDbmOffsetSlider.Value = _signalDbmOffsetDb;
            AntennaOffsetSlider.Value = _antennaOffsetDb;
            _signalMeterOffsetDb = Math.Clamp(settings.SignalMeterOffsetDb, -100.0, 30.0);
            _gainCalibration = GainCalibrationStore.Parse(settings.GainCalibrationTable);
            _s9ReceiverOffsets = S9CalibrationStore.Parse(settings.S9ReceiverOffsets);
            _s9BandOffsets = S9CalibrationStore.Parse(settings.S9BandOffsets);
            _gainCalibrationSummary = string.Empty;
            _gpioBandSwitchingEnabled = settings.GpioBandSwitchingEnabled;
            _gpioBandMappings = GpioBandStore.Parse(settings.GpioBandTable);
            _gpioDirections = GpioDirectionStore.Parse(settings.GpioDirectionTable);
            _gpioLastAppliedSignature = string.Empty;
            GpioBandSwitch.IsChecked = _gpioBandSwitchingEnabled;
            SignalSensitivitySlider.Value = _signalMeterOffsetDb;
            UpdateSignalScaleUi();
            UpdateSignalSensitivityLabel();
            UpdateSignalOffsetLabels();

            _nbEnabled = settings.NbEnabled;
            _nbLevel = Math.Clamp(settings.NbLevel, 0.0, 100.0);
            _anlEnabled = settings.AnlEnabled;
            _anlLevel = Math.Clamp(settings.AnlLevel, 0.0, 100.0);
            _notchEnabled = settings.NotchEnabled;
            _notchFrequencyHz = Math.Clamp(settings.NotchFrequencyHz, 50.0, 5000.0);
            _autoNotchEnabled = settings.AutoNotchEnabled;
            _autoNotchLevel = Math.Clamp(settings.AutoNotchLevel, 0.0, 100.0);
            _spectralNrEnabled = settings.SpectralNrEnabled;
            _spectralNrMode = SpectralNoiseReductionPolicy.NormalizeMode(settings.SpectralNrMode);
            _spectralNrStrength = SpectralNoiseReductionPolicy.NormalizeStrength(settings.SpectralNrStrength);
            SpectralNrSwitch.IsChecked = _spectralNrEnabled;
            SpectralNrModeCombo.SelectedIndex = _spectralNrMode == SpectralNoiseReductionMode.SpectralSubtraction ? 1 : 0;
            SpectralNrSlider.Value = _spectralNrStrength;
            _adaptiveFilterEnabled = settings.AdaptiveFilterEnabled;
            _adaptiveFilterMode = AdaptiveFilterPolicy.NormalizeMode(settings.AdaptiveFilterMode);
            _adaptiveFilterStrength = AdaptiveFilterPolicy.NormalizeStrength(settings.AdaptiveFilterStrength);
            AdaptiveFilterSwitch.IsChecked = _adaptiveFilterEnabled;
            AdaptiveFilterModeCombo.SelectedIndex = _adaptiveFilterMode == AdaptiveFilterMode.Rls ? 1 : 0;
            AdaptiveFilterSlider.Value = _adaptiveFilterStrength;
            _equalizerEnabled = settings.EqualizerEnabled;
            _equalizerGains = AudioEqualizerPolicy.ParseGains(settings.EqualizerGains);
            EqualizerSwitch.IsChecked = _equalizerEnabled;
            SetEqualizerSliders();
            UpdateEqualizerUi();
            NbSwitch.IsChecked = _nbEnabled;
            NbSlider.Value = _nbLevel;
            AnlSwitch.IsChecked = _anlEnabled;
            AnlSlider.Value = _anlLevel;
            NotchSwitch.IsChecked = _notchEnabled;
            NotchSlider.Value = _notchFrequencyHz;
            AutoNotchSwitch.IsChecked = _autoNotchEnabled;
            AutoNotchSlider.Value = _autoNotchLevel;
            UpdateNoiseReductionLabels();

            _offsetTuningEnabled = settings.OffsetTuningEnabled;
            _offsetTuningHz = Math.Clamp(settings.OffsetTuningHz, 50_000.0, 1_000_000.0);
            OffsetTuningSwitch.IsChecked = _offsetTuningEnabled;
            OffsetTuningSlider.Value = _offsetTuningHz / 1000.0;
            UpdateOffsetTuningLabel();
            UpconverterSwitch.IsChecked = _upconverterEnabled;
            UpconverterLoBox.Text = UpconverterPolicy.FormatLoMhz(_upconverterLoHz);
            UpconverterModeCombo.SelectedIndex = _upconverterMode == UpconverterMode.Difference ? 1 : 0;
            UpdateUpconverterUi();

            _dcOffsetMode = settings.DcOffsetMode;
            _dcOffsetManualI = DcOffsetPolicy.NormalizeManualOffset(settings.DcOffsetManualI);
            _dcOffsetManualQ = DcOffsetPolicy.NormalizeManualOffset(settings.DcOffsetManualQ);
            _dcOffsetAppliedI = 0.0;
            _dcOffsetAppliedQ = 0.0;
            DcOffsetModeCombo.SelectedIndex = _dcOffsetMode switch
            {
                DcOffsetMode.Auto => 1,
                DcOffsetMode.Manual => 2,
                _ => 0,
            };
            DcOffsetISlider.Value = _dcOffsetManualI;
            DcOffsetQSlider.Value = _dcOffsetManualQ;
            UpdateDcOffsetUi();

            _iqImbalanceEnabled = settings.IqImbalanceEnabled;
            _iqImbalanceAmplitudeDb = IqImbalancePolicy.NormalizeAmplitudeDb(settings.IqImbalanceAmplitudeDb);
            _iqImbalancePhaseDeg = IqImbalancePolicy.NormalizePhaseDeg(settings.IqImbalancePhaseDeg);
            IqImbalanceSwitch.IsChecked = _iqImbalanceEnabled;
            IqImbalanceAmplitudeSlider.Value = _iqImbalanceAmplitudeDb;
            IqImbalancePhaseSlider.Value = _iqImbalancePhaseDeg;
            UpdateIqImbalanceUi();
            UpdateGpioUi();

            _deviceOpenRetries = DeviceOpenPolicy.NormalizeRetries(settings.DeviceOpenRetries);
            _deviceOpenTimeoutMs = DeviceOpenPolicy.NormalizeTimeoutMs(settings.DeviceOpenTimeoutMs);
            OpenRetriesSlider.Value = _deviceOpenRetries;
            OpenTimeoutSlider.Value = _deviceOpenTimeoutMs / 1000.0;
            UpdateDeviceOpenUi();
            _usbBufferCount = RtlUsbBufferPolicy.NormalizeBufferCount(settings.RtlUsbBufferCount);
            _usbBufferSizeKb = RtlUsbBufferPolicy.NormalizeBufferSizeKb(settings.RtlUsbBufferSizeKb);
            UsbBufferCountSlider.Value = _usbBufferCount;
            UsbBufferSizeSlider.Value = _usbBufferSizeKb;
            UpdateUsbBufferUi();
            _soapyStreamArgs = SoapyStreamArgsStore.Parse(settings.SoapyStreamArgs);
            SoapyStreamArgsBox.Text = SoapyStreamArgsPolicy.Format(_soapyStreamArgs);
            UpdateSoapyStreamArgsUi();
            _soapyModuleSearchPaths = SoapyModuleSearchPathStore.Parse(settings.SoapyModuleSearchPaths);
            SoapyModulePathsBox.Text = SoapyModuleSearchPathPolicy.Format(_soapyModuleSearchPaths);
            ApplySoapyModuleSearchPathsToEnvironment();
            UpdateSoapyModulePathsUi();
            _tunerFilterBandwidth = TunerFilterBandwidthPolicy.Normalize(settings.TunerFilterBandwidth);
            TunerFilterBandwidthCombo.SelectedIndex = _tunerFilterBandwidth switch
            {
                TunerFilterBandwidthMode.Narrow => 1,
                TunerFilterBandwidthMode.Medium => 2,
                TunerFilterBandwidthMode.Wide => 3,
                _ => 0,
            };
            UpdateTunerFilterBandwidthUi();

            _clockSource = string.IsNullOrWhiteSpace(settings.ClockSource) ? "Internal" : settings.ClockSource;
            _timeSource = string.IsNullOrWhiteSpace(settings.TimeSource) ? "Internal" : settings.TimeSource;
            _antenna = (settings.Antenna ?? string.Empty).Trim();

            _customSampleRateHz = SampleRatePolicy.IsValidCustomRate(settings.CustomSampleRateHz)
                ? settings.CustomSampleRateHz
                : 2_000_000;
            var requestedRate = settings.SelectedSampleRate;
            if (SampleRatePolicy.Presets.Contains(requestedRate))
            {
                _selectedSampleRate = requestedRate;
                SelectSampleRatePreset(requestedRate);
                CustomSampleRatePanel.Visibility = Visibility.Collapsed;
            }
            else if (SampleRatePolicy.IsValidCustomRate(requestedRate))
            {
                _selectedSampleRate = requestedRate;
                _customSampleRateHz = requestedRate;
                SampleRateCombo.SelectedIndex = 5;
                CustomSampleRateBox.Text = FormatMsps(_customSampleRateHz);
                CustomSampleRatePanel.Visibility = Visibility.Visible;
            }
            else
            {
                _selectedSampleRate = 2_048_000;
                SelectSampleRatePreset(_selectedSampleRate);
                CustomSampleRatePanel.Visibility = Visibility.Collapsed;
            }

            SpectrumHueSlider.Value = Math.Clamp(settings.SpectrumHue, 0.0, 360.0);
            SpectrumContrastSlider.Value = Math.Clamp(settings.SpectrumContrast, 0.5, 2.0);
            SpectrumBrightnessSlider.Value = Math.Clamp(settings.SpectrumBrightness, -100.0, 100.0);
            SpectrumSensitivitySlider.Value = Math.Clamp(settings.SpectrumSensitivity, -100.0, -10.0);
            WaterfallHueSlider.Value = Math.Clamp(settings.WaterfallHue, 0.0, 360.0);
            WaterfallContrastSlider.Value = Math.Clamp(settings.WaterfallContrast, 0.5, 2.0);
            WaterfallBrightnessSlider.Value = Math.Clamp(settings.WaterfallBrightness, -100.0, 100.0);
            WaterfallSensitivitySlider.Value = Math.Clamp(settings.WaterfallSensitivity, -100.0, -10.0);
            _waterfallCustomMap = WaterfallColorMap.IsValid(settings.WaterfallCustomMap)
                ? WaterfallColorMap.Serialize(WaterfallColorMap.Parse(settings.WaterfallCustomMap))
                : string.Empty;
            WaterfallPaletteCombo.SelectedIndex = _waterfallCustomMap.Length > 0
                ? 8
                : PaletteIndex(SpectrumDisplayPolicy.NormalizePalette(settings.WaterfallPalette));
            WaterfallGammaSlider.Value = SpectrumDisplayPolicy.NormalizeGamma(settings.WaterfallGamma);
            WaterfallSpeedSlider.Value = SpectrumDisplayPolicy.NormalizeRowsPerSecond(settings.WaterfallRowsPerSecond);
            WaterfallHistorySlider.Value = SpectrumDisplayPolicy.NormalizeHistoryRows(settings.WaterfallHistoryRows);
            _waterfallTimeAxisEnabled = settings.WaterfallTimeAxis;
            WaterfallTimeAxisSwitch.IsChecked = _waterfallTimeAxisEnabled;
            WaterfallTimeAxisValue.Text = _waterfallTimeAxisEnabled ? "On" : "Off";
            _bandwidthMarkersEnabled = settings.BandwidthMarkersEnabled;
            BandwidthMarkersSwitch.IsChecked = _bandwidthMarkersEnabled;
            BandwidthMarkersValue.Text = _bandwidthMarkersEnabled ? "On" : "Off";
            Display.SetMarkers(
                settings.MarkerAFrequencyHz > 0 ? settings.MarkerAFrequencyHz : null,
                settings.MarkerBFrequencyHz > 0 ? settings.MarkerBFrequencyHz : null);
            Display.SetBandwidthMarkersEnabled(_bandwidthMarkersEnabled);
            UpdateMarkerSummary();
            _toastDurationMs = ToastDurationPolicy.Normalize(settings.ToastDurationMs);
            _toastTimer.Interval = TimeSpan.FromMilliseconds(_toastDurationMs);
            ToastDurationSlider.Value = _toastDurationMs;
            ToastDurationValue.Text = ToastDurationPolicy.FormatSummary(_toastDurationMs);
            TraceModeCombo.SelectedIndex = TraceModeIndex(SpectrumDisplayPolicy.NormalizeTraceMode(settings.TraceMode));
            PeakDecaySlider.Value = SpectrumDisplayPolicy.NormalizePeakDecay(settings.PeakHoldDecayDbPerSecond);
            SpectrumSmoothingSlider.Value = SpectrumDisplayPolicy.NormalizeSmoothing(settings.SpectrumSmoothing);
            GridDensityCombo.SelectedIndex = GridDensityIndex(SpectrumDisplayPolicy.NormalizeGridDensity(settings.GridDensity));
            FrequencyUnitCombo.SelectedIndex = FrequencyUnitIndex(SpectrumDisplayPolicy.NormalizeFrequencyUnit(settings.FrequencyAxisUnits));
            LabelFormatCombo.SelectedIndex = LabelFormatIndex(SpectrumDisplayPolicy.NormalizeLabelFormat(settings.FrequencyLabelFormat));
            TraceThicknessSlider.Value = SpectrumDisplayPolicy.NormalizeTraceThickness(settings.SpectrumTraceThickness);
            _noiseFloorLineEnabled = settings.NoiseFloorLineEnabled;
            NoiseFloorLineSwitch.IsChecked = _noiseFloorLineEnabled;
            _zoomPresets = PanadapterZoomPresetStore.Parse(settings.PanadapterZoomPresets);
            RefreshZoomPresetCombo();
            _autoNoiseFloorEnabled = settings.AutoNoiseFloorEnabled;
            AutoNoiseFloorSwitch.IsChecked = _autoNoiseFloorEnabled;
            _noiseFloorTracker.Reset();
            UpdateAutoNoiseFloorUi();
            _fftSize = FftPolicy.NormalizeSize(settings.FftSize);
            _fftWindow = FftPolicy.NormalizeWindow(settings.FftWindow);
            _fftAveraging = FftPolicy.NormalizeAveraging(settings.FftAveraging);
            _fftOverlapPercent = FftPolicy.NormalizeOverlapPercent(settings.FftOverlapPercent);
            _displayFftSize = _fftSize;
            _fftSettingsHintText = string.Empty;
            FftWindowCombo.SelectedIndex = _fftWindow switch
            {
                FftWindow.BlackmanHarris => 1,
                FftWindow.FlatTop => 2,
                FftWindow.Hamming => 3,
                FftWindow.Rectangular => 4,
                _ => 0,
            };
            FftSizeCombo.SelectedIndex = _fftSize switch
            {
                1024 => 0,
                2048 => 1,
                8192 => 3,
                16384 => 4,
                _ => 2,
            };
            FftAveragingCombo.SelectedIndex = _fftAveraging switch
            {
                1 => 0,
                2 => 1,
                8 => 3,
                16 => 4,
                _ => 2,
            };
            FftOverlapCombo.SelectedIndex = _fftOverlapPercent switch
            {
                0 => 0,
                25 => 1,
                75 => 3,
                _ => 2,
            };
            _engine.SetFftSettings(_fftSize, _fftWindow, _fftAveraging, _fftOverlapPercent);
            UpdateFftUi();
            ApplyDisplayAppearance();
            _scheduledActions = ScheduledActionPolicy.Parse(settings.ScheduledActions);
            _scheduledActionFired.Clear();
            if (!hotApply)
            {
                _controlApiEnabled = settings.ControlApiEnabled;
                _tciEnabled = settings.TciEnabled;
                _catEnabled = settings.CatEnabled;
                _controlApiPort = settings.ControlApiPort is >= 1 and <= 65535 ? settings.ControlApiPort : 7356;
                _tciPort = settings.TciPort is >= 1 and <= 65535 ? settings.TciPort : 50001;
                _catPort = settings.CatPort is >= 1 and <= 65535 ? settings.CatPort : 4532;
                _controlToken = (settings.ControlToken ?? string.Empty).Trim();
                if (_controlToken.Length > 128) _controlToken = _controlToken[..128];
                _controlInterfaceError = string.Empty;
                UpdateControlInterfaceUi();
            }

            if (!hotApply)
            {
                var workArea = SystemParameters.WorkArea;
                _normalMinWidth = Math.Min(1200.0, Math.Max(320.0, workArea.Width));
                _normalMinHeight = Math.Min(760.0, Math.Max(200.0, workArea.Height));
                MinWidth = _normalMinWidth;
                MinHeight = _normalMinHeight;
                if (!TryRestoreMonitorLayout(out _))
                {
                    Width = Math.Clamp(settings.WindowWidth, _normalMinWidth, Math.Max(_normalMinWidth, workArea.Width));
                    Height = Math.Clamp(settings.WindowHeight, _normalMinHeight, Math.Max(_normalMinHeight, workArea.Height));
                    if (settings.WindowMaximized) WindowState = WindowState.Maximized;
                    UpdateLayout();
                    CaptureCurrentLayoutCandidate();
                }

                Topmost = settings.AlwaysOnTop;
            }

            UpdateSsbPassbandUi();
            UpdateCwUi();
            UpdateFmStereoUi();
            UpdateAmDetectorUi();
            UpdateAgcSettingsUi();
            _rdsState = RdsState.Empty;
            UpdateRdsUi();
            UpdateFrequencyReadouts(_currentCenter, _currentVfo);
            UpdateSpectrumInfo();
            UpdateSignalDisplay(_lastSignalDbfs);
            UpdateRepeaterUi();
            UpdateMarkerSummary();
            UpdateUiState();
            ApplyPanelVisibility();
            ApplyStatusVisibility();
            UpdateWheelHint();
            UpdateViewMenuState();
            UpdateTrayMenuState();
            if (!hotApply && settings.MiniMode) SetMiniMode(true, showToast: false);
        }
        finally
        {
            _initializing = false;
        }

        if (!hotApply) RestoreDetachedPanels();
    }

    private AppSettings CaptureSettings()
    {
        UpdatePanelWidthsFromColumns();
        foreach (var id in _detachedWindows.Keys.ToArray())
        {
            CaptureDetachedWindowLayout(id);
        }

        if (!_miniMode && !_fullScreen)
        {
            CaptureCurrentLayoutCandidate();
        }

        SaveTrackedLayout();
        var bandIndex = 0;
        for (var i = 0; i < _bandPresets.Count; i++)
        {
            if (ReferenceEquals(_bandPresets[i], _currentBand))
            {
                bandIndex = i;
                break;
            }
        }

        var maximized = WindowState == WindowState.Maximized;
        var width = maximized && !RestoreBounds.IsEmpty ? RestoreBounds.Width : Width;
        var height = maximized && !RestoreBounds.IsEmpty ? RestoreBounds.Height : Height;
        if (_miniMode)
        {
            maximized = _normalWindowMaximized;
            width = _normalWindowWidth;
            height = _normalWindowHeight;
        }
        else if (_fullScreen)
        {
            maximized = _preFullScreenWindowState == WindowState.Maximized;
            width = _preFullScreenBounds.Width;
            height = _preFullScreenBounds.Height;
        }

        StoreActiveSwapIqProfile();
        StoreActiveBiasTeeProfile();
        var settings = new AppSettings
        {
                Theme = _theme,
                AccentColor = _accent,
                LogLevel = _logLevel,
                LogRotationSizeMb = _logRotationSizeMb,
                LogMaxFiles = _logMaxFiles,
                WheelMode = _wheelMode,
                DpiAwareness = _dpiAwareness,
                FontScalePercent = _fontScalePercent,
                ShowFrequencyPanel = _panelVisible["Frequency"],
                ShowDemodulationPanel = _panelVisible["Demodulation"],
                ShowNoiseReductionPanel = _panelVisible["Noise reduction"],
                ShowCompressorPanel = _panelVisible["Compressor"],
                ShowAudioPanel = _panelVisible["Audio"],
                ShowHardwarePanel = _panelVisible["Hardware"],
                ShowBandPresetsPanel = _panelVisible["Band presets"],
                ShowBandScannerPanel = _panelVisible["Band scanner"],
                ShowDisplayControlsPanel = _panelVisible["Display controls"],
                ShowStatusReceiver = _statusVisible["Receiver status"],
                ShowStatusSampleRate = _statusVisible["Sample rate"],
                ShowStatusTuner = _statusVisible["Tuner"],
                ShowStatusFft = _statusVisible["FFT size"],
                ShowStatusHint = _statusVisible["Hint"],
                ShowStatusAudio = _statusVisible["Audio output"],
                ShowStatusBuffer = _statusVisible["Buffer status"],
                SelectedDeviceIndex = _selectedDeviceIndex,
                PinnedDeviceSerial = _pinnedDeviceSerial,
                SelectedAudioDeviceId = _selectedAudioDeviceId,
                SelectedSampleRate = _selectedSampleRate,
                CustomSampleRateHz = _customSampleRateHz,
                VfoFrequencyHz = _currentVfo,
                BandwidthHz = _currentBandwidth,
                Mode = _currentMode,
                SquelchDb = _squelch,
                SquelchMode = _squelchMode,
                CtcssToneHz = _ctcssToneHz,
                DcsCode = _dcsCode,
                DcsPolarity = _dcsPolarity,
                RepeaterShift = _repeaterShift,
                RepeaterOffsetHz = _repeaterOffsetHz,
                Volume = _volume,
                Muted = _muted,
                AudioExclusiveMode = _audioExclusiveMode,
                AudioLatencyMs = _audioLatencyMs,
                AudioJitterBufferMs = _audioJitterBufferMs,
                AudioOutputSampleRate = _audioOutputSampleRate,
                AudioChannelMode = _audioChannelMode,
                AudioChannelMapping = _audioChannelMapping,
                RecordFormat = _recordFormat,
                RecordScheduleEnabled = _recordScheduleEnabled,
                RecordScheduleStart = RecordSchedulePolicy.FormatTime(_recordScheduleStartMinutes),
                RecordScheduleStop = RecordSchedulePolicy.FormatTime(_recordScheduleStopMinutes),
                RecordSplitMode = _recordSplitMode,
                RecordSplitDurationSeconds = _recordSplitDurationSeconds,
                RecordSplitSizeMb = _recordSplitSizeMb,
                Ppm = _ppm,
                PpmHfOffset = _ppmHfOffset,
                PpmVhfOffset = _ppmVhfOffset,
                PpmUhfOffset = _ppmUhfOffset,
                FrequencyCalibrationTable = FrequencyCalibrationStore.Serialize(_frequencyCalibration),
                GpuRenderingEnabled = _gpuRenderingEnabled,
                DspThreadPriority = _dspThreadPriority,
                DspThreadAffinityCore = _dspThreadAffinityCore,
                WatchdogEnabled = _watchdogEnabled,
                WatchdogStallSeconds = _watchdogStallSeconds,
                GainAuto = _gainAuto,
                GainTenthDb = _gainTenthDb,
                GainStageTable = GainStageStore.Serialize(_gainStageTenthDb),
                RtlGainDistribution = R82xxGainPolicy.FormatDistribution(_r82xxGainDistribution),
                RtlGainTable = RtlGainTableStore.Serialize(_rtlGainTable),
                RtlAgc = _rtlAgc,
                RtlAgcThreshold = _rtlAgcThreshold,
                RtlAgcAttack = _rtlAgcAttack,
                RtlAgcDecay = _rtlAgcDecay,
                RtlUsbBufferCount = _usbBufferCount,
                RtlUsbBufferSizeKb = _usbBufferSizeKb,
                SoapyStreamArgs = SoapyStreamArgsStore.Serialize(_soapyStreamArgs),
                SoapyModuleSearchPaths = SoapyModuleSearchPathStore.Serialize(_soapyModuleSearchPaths),
                TunerFilterBandwidth = _tunerFilterBandwidth,
                DirectSampling = _directSamplingMode,
                DeviceOpenRetries = _deviceOpenRetries,
                DeviceOpenTimeoutMs = _deviceOpenTimeoutMs,
                ClockSource = _clockSource,
                TimeSource = _timeSource,
                Antenna = _antenna,
                AmDetector = _amDetector,
                ToastDurationMs = _toastDurationMs,
                WaterfallTimeAxis = _waterfallTimeAxisEnabled,
                OffsetTuningEnabled = _offsetTuningEnabled,
                OffsetTuningHz = _offsetTuningHz,
                UpconverterEnabled = _upconverterEnabled,
                UpconverterLoHz = _upconverterLoHz,
                UpconverterMode = _upconverterMode,
                GpioBandSwitchingEnabled = _gpioBandSwitchingEnabled,
                GpioBandTable = GpioBandStore.Serialize(_gpioBandMappings),
                GpioDirectionTable = GpioDirectionStore.Serialize(_gpioDirections),
                DcOffsetMode = _dcOffsetMode,
                DcOffsetManualI = _dcOffsetManualI,
                DcOffsetManualQ = _dcOffsetManualQ,
                IqImbalanceEnabled = _iqImbalanceEnabled,
                IqImbalanceAmplitudeDb = _iqImbalanceAmplitudeDb,
                IqImbalancePhaseDeg = _iqImbalancePhaseDeg,
                BiasTee = _biasTee,
                SelectedManufacturer = _selectedManufacturer,
                SelectedModelId = _selectedModelId,
                SwapIq = _swapIq,
                SwapIqProfiles = SwapIqProfileStore.Serialize(_swapIqProfiles),
                BiasTeeProfiles = BiasTeeProfileStore.Serialize(_biasTeeProfiles),
                FmStereoEnabled = _fmStereoEnabled,
                FmDeEmphasis = _fmDeEmphasis,
                FmPilotLockThresholdPercent = _fmPilotLockThresholdPercent,
                FmStereoBlendPercent = _fmStereoBlendPercent,
                SsbOffsetHz = _ssbOffsetHz,
                SsbLowCutHz = _ssbLowCutHz,
                SsbHighCutHz = _ssbHighCutHz,
                FmNoiseReductionPercent = _fmNoiseReductionPercent,
                CwPitchHz = _cwPitchHz,
                CwBandwidthHz = _cwBandwidthHz,
                CwDecoderEnabled = _cwDecoderEnabled,
                CwDecoderWpm = _cwWpm,
                CwDecoderThresholdPercent = _cwThresholdPercent,
                AutoModeEnabled = _autoModeEnabled,
                AgcMode = _agcMode,
                AgcTargetLevelPercent = _agcTargetLevelPercent,
                AgcAttackMs = _agcAttackMs,
                AgcReleaseMs = _agcReleaseMs,
                AgcDecayMs = _agcDecayMs,
                CompressorEnabled = _compressorEnabled,
                CompressorThresholdDb = _compressorThresholdDb,
                CompressorRatio = _compressorRatio,
                CompressorAttackMs = _compressorAttackMs,
                CompressorReleaseMs = _compressorReleaseMs,
                SignalScaleSPoints = _signalScaleSPoints,
                SignalScaleDbm = _signalScaleDbm,
                SignalDbmOffsetDb = _signalDbmOffsetDb,
                AntennaOffsetDb = _antennaOffsetDb,
                SignalMeterOffsetDb = _signalMeterOffsetDb,
                GainCalibrationTable = GainCalibrationStore.Serialize(_gainCalibration),
                S9ReceiverOffsets = S9CalibrationStore.Serialize(_s9ReceiverOffsets),
                S9BandOffsets = S9CalibrationStore.Serialize(_s9BandOffsets),
                NbEnabled = _nbEnabled,
                NbLevel = _nbLevel,
                AnlEnabled = _anlEnabled,
                AnlLevel = _anlLevel,
                NotchEnabled = _notchEnabled,
                NotchFrequencyHz = _notchFrequencyHz,
                AutoNotchEnabled = _autoNotchEnabled,
                AutoNotchLevel = _autoNotchLevel,
                SpectralNrEnabled = _spectralNrEnabled,
                SpectralNrMode = _spectralNrMode,
                SpectralNrStrength = _spectralNrStrength,
                AdaptiveFilterEnabled = _adaptiveFilterEnabled,
                AdaptiveFilterMode = _adaptiveFilterMode,
                AdaptiveFilterStrength = _adaptiveFilterStrength,
                EqualizerEnabled = _equalizerEnabled,
                EqualizerGains = AudioEqualizerPolicy.FormatGains(_equalizerGains),
                BandIndex = bandIndex,
                StepHz = GetSelectedStepHz(),
                BandPlan = BandPlanStore.Serialize(_bandPresets),
                ScanDwellMs = _scanDwellMs,
                ScanResumeDelayMs = _scanResumeDelayMs,
                ScanSkipList = ScanSkipListStore.Serialize(_scanSkipRanges),
                ScanMode = _scanMode,
                ScanAutoThreshold = _scanAutoThreshold,
                ScanSource = _scanSourceKey,
                ScanRanges = ScanRangeStore.Serialize(_scanRanges),
                MemoryBanks = MemoryBankStore.Serialize(_memoryBanks),
                PriorityEnabled = _priorityEnabled,
                PriorityFrequencyHz = _priorityFrequencyHz,
                PriorityIntervalMs = _priorityIntervalMs,
                ScanToneFilterEnabled = _scanToneFilterEnabled,
                ToneScanDurationSeconds = _toneScanDurationSeconds,
                ScanHistoryLogEnabled = _scanHistoryLogEnabled,
                ScheduledActions = ScheduledActionPolicy.Serialize(_scheduledActions),
                StartupProfile = _startupProfile,
                ProfileAutoSelectByBand = _profileAutoSelectByBand,
                ProfileAutoSelectBySerial = _profileAutoSelectBySerial,
                SpectrumHue = SpectrumHueSlider.Value,
                SpectrumContrast = SpectrumContrastSlider.Value,
                SpectrumBrightness = SpectrumBrightnessSlider.Value,
                SpectrumSensitivity = SpectrumSensitivitySlider.Value,
                WaterfallHue = WaterfallHueSlider.Value,
                WaterfallContrast = WaterfallContrastSlider.Value,
                WaterfallBrightness = WaterfallBrightnessSlider.Value,
                WaterfallSensitivity = WaterfallSensitivitySlider.Value,
                WaterfallPalette = GetSelectedWaterfallPalette(),
                WaterfallCustomMap = _waterfallCustomMap,
                BandwidthMarkersEnabled = _bandwidthMarkersEnabled,
                MarkerAFrequencyHz = Display.MarkerAFrequency ?? 0.0,
                MarkerBFrequencyHz = Display.MarkerBFrequency ?? 0.0,
                WaterfallGamma = WaterfallGammaSlider.Value,
                WaterfallRowsPerSecond = WaterfallSpeedSlider.Value,
                WaterfallHistoryRows = (int)Math.Round(WaterfallHistorySlider.Value),
                TraceMode = GetSelectedTraceMode(),
                PeakHoldDecayDbPerSecond = PeakDecaySlider.Value,
                SpectrumSmoothing = SpectrumSmoothingSlider.Value,
                GridDensity = GetSelectedGridDensity(),
                FrequencyAxisUnits = GetSelectedFrequencyUnit(),
                FrequencyLabelFormat = GetSelectedLabelFormat(),
                SpectrumTraceThickness = TraceThicknessSlider.Value,
                NoiseFloorLineEnabled = _noiseFloorLineEnabled,
                PanadapterZoomPresets = PanadapterZoomPresetStore.Serialize(_zoomPresets),
                AutoNoiseFloorEnabled = _autoNoiseFloorEnabled,
                FftSize = _fftSize,
                FftWindow = _fftWindow,
                FftAveraging = _fftAveraging,
                FftOverlapPercent = _fftOverlapPercent,
                WindowWidth = width,
                WindowHeight = height,
                WindowMaximized = maximized,
                LastMonitorId = _lastMonitorId,
                MonitorLayouts = MonitorLayoutStore.Serialize(_monitorLayouts),
                DetachedPanels = SerializeDetachedPanels(),
                DetachedPanelLayouts = DetachedPanelLayoutStore.Serialize(_detachedPanelLayouts),
                LeftPanelWidth = _leftPanelWidth,
                RightPanelWidth = _rightPanelWidth,
                PanelLayoutPresets = PanelLayoutPresetStore.Serialize(_panelLayoutPresets),
                AlwaysOnTop = Topmost,
                MiniMode = _miniMode,
                ControlApiEnabled = _controlApiEnabled,
                ControlApiPort = _controlApiPort,
                TciEnabled = _tciEnabled,
                TciPort = _tciPort,
                CatEnabled = _catEnabled,
                CatPort = _catPort,
                ControlToken = _controlToken,
            };
        KeyboardShortcuts.Write(settings, _shortcuts);
        return settings;
    }

    private void SaveSettings()
    {
        try
        {
            var settings = CaptureSettings();
            var profilePath = CommandLineRuntime.Options.ProfilePath;
            if (!string.IsNullOrEmpty(profilePath))
            {
                ProfileStore.Save(settings, profilePath);
                AppLog.Debug($"Settings saved to profile: {profilePath}");
                return;
            }

            SettingsStore.Save(settings);
            var config = ConfigFile.FindExisting();
            if (config != null) ConfigFile.Save(settings, config);
            else ConfigFile.Save(settings, ConfigFile.DefaultPath);
            AppLog.Debug("Settings saved");
            WriteRecoveryCheckpoint();
        }
        catch (Exception ex)
        {
            AppLog.Warning("Settings save failed", ex);
        }
    }

    private void RefreshAudioDevices()
    {
        var previousId = _selectedAudioDeviceId;
        _audioDevices = SdrEngine.GetAudioOutputDevices();
        _initializing = true;
        AudioDeviceCombo.DisplayMemberPath = "Name";
        AudioDeviceCombo.ItemsSource = _audioDevices;
        var selectedIndex = 0;
        if (previousId != null)
        {
            for (var i = 0; i < _audioDevices.Count; i++)
            {
                if (_audioDevices[i].DeviceId == previousId)
                {
                    selectedIndex = i;
                    break;
                }
            }
        }

        AudioDeviceCombo.SelectedIndex = selectedIndex;
        _selectedAudioDeviceId = _audioDevices[selectedIndex].DeviceId;
        _initializing = false;
    }

    private void RefreshDevices(bool showToast)
    {
        var model = SdrReceiverCatalog.Get(_selectedModelId);
        _lastDeviceRefreshError = null;
        try
        {
            _devices = SdrReceiverFactory.GetDevices(model);
            var pinned = _pinnedDeviceSerial.Length > 0;
            var resolved = DeviceSerialPinPolicy.ResolveIndex(_devices, _selectedDeviceIndex, _pinnedDeviceSerial, out var pinMissing);
            _initializing = true;
            DeviceCombo.DisplayMemberPath = "DisplayName";
            DeviceCombo.ItemsSource = _devices;
            if (_devices.Count > 0 && resolved >= 0)
            {
                _selectedDeviceIndex = resolved;
                DeviceCombo.SelectedIndex = resolved;
                DevicePillText.Text = _devices[resolved].DisplayName;
            }
            else if (pinMissing)
            {
                _selectedDeviceIndex = -1;
                DeviceCombo.SelectedIndex = -1;
                DevicePillText.Text = $"Pinned serial {_pinnedDeviceSerial} not found";
            }
            else
            {
                DeviceCombo.SelectedIndex = -1;
                DevicePillText.Text = "No device detected";
            }

            _initializing = false;
            UpdateDeviceSerialPinUi();
            if (showToast)
            {
                if (pinMissing)
                {
                    ShowToast($"Pinned device serial {_pinnedDeviceSerial} not found", error: true);
                }
                else if (_devices.Count > 0)
                {
                    var found = $"Found {_devices.Count} {model.Model} device{(_devices.Count == 1 ? string.Empty : "s")}";
                    ShowToast(pinned ? $"{found} · pinned to serial {_pinnedDeviceSerial}" : found);
                }
                else
                {
                    ShowToast($"No {model.Model} device found", error: true);
                }
            }
        }
        catch (Exception ex)
        {
            _initializing = false;
            _lastDeviceRefreshError = ex.Message;
            _devices = Array.Empty<SdrDeviceInfo>();
            DeviceCombo.ItemsSource = null;
            DevicePillText.Text = $"{model.Model} unavailable";
            UpdateDeviceSerialPinUi();
            ShowToast(ex.Message, error: true);
        }

        UpdateSoapyModulePathsUi();
    }

    private void StartReceiver()
    {
        if (_devices.Count == 0)
        {
            RefreshDevices(showToast: true);
            if (_devices.Count == 0)
            {
                UpdateUiState();
                return;
            }
        }

        var pinnedIndex = DeviceSerialPinPolicy.ResolveIndex(_devices, _selectedDeviceIndex, _pinnedDeviceSerial, out var pinMissing);
        if (_pinnedDeviceSerial.Length > 0 && (pinMissing || pinnedIndex < 0))
        {
            _selectedDeviceIndex = -1;
            _initializing = true;
            DeviceCombo.SelectedIndex = -1;
            _initializing = false;
            DevicePillText.Text = $"Pinned serial {_pinnedDeviceSerial} not found";
            UpdateDeviceSerialPinUi();
            ShowToast($"Pinned device serial {_pinnedDeviceSerial} is not connected.", error: true);
            UpdateUiState();
            return;
        }

        if (pinnedIndex >= 0 && pinnedIndex != _selectedDeviceIndex)
        {
            _selectedDeviceIndex = pinnedIndex;
            _initializing = true;
            DeviceCombo.SelectedIndex = pinnedIndex;
            _initializing = false;
            DevicePillText.Text = _devices[pinnedIndex].DisplayName;
        }

        StopScan(found: false);
        _iqPlaybackActive = false;
        _iqPlaybackPath = null;
        _iqRecording = false;
        var device = _devices.FirstOrDefault(d => d.Index == _selectedDeviceIndex) ?? _devices[0];
        _selectedDeviceIndex = device.Index;

        var options = new SdrStartOptions
        {
            DeviceIndex = device.Index,
            DeviceName = device.DisplayName,
            ReceiverModelId = _selectedModelId,
            SampleRate = GetRequestedSampleRate(),
            CenterFrequency = (uint)Math.Round(CalibratedToHardwareFrequency(Math.Clamp(_currentVfo, MinFrequency, MaxFrequency))),
            Ppm = GetEffectivePpm(),
            DspThreadPriority = _dspThreadPriority,
            DspThreadAffinityCore = _dspThreadAffinityCore,
            GainAuto = _gainAuto,
            GainTenthDb = _gainTenthDb,
            GainStages = new Dictionary<string, int>(_gainStageTenthDb, StringComparer.OrdinalIgnoreCase),
            CustomGainTableTenthDb = _rtlGainTable.Count > 0 ? _rtlGainTable.ToArray() : null,
            R82xxGainDistribution = _r82xxGainDistribution,
            RtlAgc = _rtlAgc,
            RtlAgcThreshold = _rtlAgcThreshold,
            RtlAgcAttack = _rtlAgcAttack,
            RtlAgcDecay = _rtlAgcDecay,
            UsbBufferCount = _usbBufferCount,
            UsbBufferSizeKb = _usbBufferSizeKb,
            TunerFilterBandwidth = _tunerFilterBandwidth,
            BiasTee = _biasTee,
            DirectSampling = _directSamplingMode,
            DeviceOpenRetries = _deviceOpenRetries,
            DeviceOpenTimeoutMs = _deviceOpenTimeoutMs,
            ClockSource = _clockSource,
            TimeSource = _timeSource,
            Antenna = _antenna,
            AmDetector = _amDetector,
            CompressorEnabled = _compressorEnabled,
            CompressorThresholdDb = _compressorThresholdDb,
            CompressorRatio = _compressorRatio,
            CompressorAttackMs = _compressorAttackMs,
            CompressorReleaseMs = _compressorReleaseMs,
            OffsetTuningEnabled = _offsetTuningEnabled,
            OffsetTuningHz = _offsetTuningHz,
            UpconverterEnabled = _upconverterEnabled,
            UpconverterLoHz = _upconverterLoHz,
            UpconverterMode = _upconverterMode,
            StreamArgs = new Dictionary<string, string>(_soapyStreamArgs, StringComparer.OrdinalIgnoreCase),
            SwapIq = _swapIq,
            DcOffsetMode = _dcOffsetMode,
            DcOffsetManualI = _dcOffsetManualI,
            DcOffsetManualQ = _dcOffsetManualQ,
            IqImbalanceEnabled = _iqImbalanceEnabled,
            IqImbalanceAmplitudeDb = _iqImbalanceAmplitudeDb,
            IqImbalancePhaseDeg = _iqImbalancePhaseDeg,
            FmStereoEnabled = _fmStereoEnabled,
            FmDeEmphasis = _fmDeEmphasis,
            FmPilotLockThresholdPercent = _fmPilotLockThresholdPercent,
            FmStereoBlendPercent = _fmStereoBlendPercent,
            SsbOffsetHz = _ssbOffsetHz,
            SsbLowCutHz = _ssbLowCutHz,
            SsbHighCutHz = _ssbHighCutHz,
            FmNoiseReductionPercent = _fmNoiseReductionPercent,
            CwPitchHz = _cwPitchHz,
            CwDecoderEnabled = _cwDecoderEnabled,
            CwDecoderWpm = _cwWpm,
            CwDecoderThresholdPercent = _cwThresholdPercent,
            AutoModeEnabled = _autoModeEnabled,
            AgcMode = _agcMode,
            AgcTargetLevelPercent = _agcTargetLevelPercent,
            AgcAttackMs = _agcAttackMs,
            AgcReleaseMs = _agcReleaseMs,
            AgcDecayMs = _agcDecayMs,
            NbEnabled = _nbEnabled,
            NbLevel = _nbLevel,
            AnlEnabled = _anlEnabled,
            AnlLevel = _anlLevel,
            NotchEnabled = _notchEnabled,
            NotchFrequencyHz = _notchFrequencyHz,
            AutoNotchEnabled = _autoNotchEnabled,
            AutoNotchLevel = _autoNotchLevel,
            SpectralNrEnabled = _spectralNrEnabled,
            SpectralNrMode = _spectralNrMode,
            SpectralNrStrength = _spectralNrStrength,
            AdaptiveFilterEnabled = _adaptiveFilterEnabled,
            AdaptiveFilterMode = _adaptiveFilterMode,
            AdaptiveFilterStrength = _adaptiveFilterStrength,
            EqualizerEnabled = _equalizerEnabled,
            EqualizerGains = AudioEqualizerPolicy.FormatGains(_equalizerGains),
            Mode = _currentMode,
            BandwidthHz = _currentBandwidth,
            SquelchDb = _squelch,
            SquelchMode = _squelchMode,
            CtcssToneHz = _ctcssToneHz,
            DcsCode = _dcsCode,
            DcsPolarity = _dcsPolarity,
            Volume = _volume,
            Muted = _muted,
            AudioDeviceId = _selectedAudioDeviceId,
        };

        AppLog.Info(string.Create(CultureInfo.InvariantCulture,
            $"Starting receiver: device={device.DisplayName}, model={_selectedModelId}, center={_currentVfo / 1e6:F6} MHz, mode={_currentMode}, rate={GetRequestedSampleRate()} Hz"));
        try
        {
            _engine.Start(options);
        }
        catch (Exception ex)
        {
            AppLog.Error("Receiver start failed", ex);
            _running = false;
            UpdateUiState();
            ShowToast(ex.Message, error: true);
            return;
        }

        _running = true;
        _audioErrorShown = false;
        _lastSpectrumVersion = -1;
        if (_scanHistoryLogEnabled && _scanHistoryWriter == null)
        {
            try
            {
                StartScanHistoryLog();
            }
            catch (Exception ex)
            {
                AppLog.Warning("Scan history log could not start", ex);
                ScanHistoryStatusText.Text = $"Scan history log unavailable: {ex.Message}";
            }
        }
        _lastCenterFrequency = -1;

        var status = _engine.GetStatus();
        AppLog.Info(string.Create(CultureInfo.InvariantCulture,
            $"Receiver started: actualRate={status.ActualSampleRate} Hz, tuner={status.TunerName}, audioAvailable={status.AudioAvailable}"));
        _actualSampleRate = status.ActualSampleRate;
        _lastTunerShort = ShortTunerName(status.TunerName);
        _lastAudioAvailable = status.AudioAvailable;
        _lastDroppedBytes = status.DroppedBytes;
        Display.SampleRate = _actualSampleRate;
        _currentCenter = HardwareToCalibratedFrequency(status.CenterFrequency);
        _currentVfo = HardwareToCalibratedFrequency(status.VfoFrequency);
        _tunerGains = status.TunerGainsTenthDb;
        _builtInTunerGains = status.BuiltInTunerGainsTenthDb;
        _gainAuto = status.GainAuto;
        _gainTenthDb = status.GainTenthDb;
        _gainStagesSupported = status.GainStagesSupported;
        _gainStages = status.GainStages;
        _r82xxGainStagesSupported = status.R82xxGainStagesSupported;
        _r82xxLnaIndex = status.R82xxLnaIndex;
        _r82xxMixerIndex = status.R82xxMixerIndex;
        _r82xxVgaIndex = status.R82xxVgaIndex;
        _biasTee = status.BiasTeeOn;
        StoreActiveBiasTeeProfile();
        _usbTransferSupported = status.UsbTransferSupported;
        _activeUsbBufferCount = status.UsbBufferCount;
        _activeUsbBufferSizeKb = status.UsbBufferSizeKb;
        _activeSoapyStreamArgs = status.StreamArgs;
        _lastAppliedPpm = status.Ppm;
        _tunerFilterBandwidthSupported = status.TunerFilterBandwidthSupported;
        _tunerFilterBandwidth = TunerFilterBandwidthPolicy.Normalize(status.TunerFilterBandwidth);
        _swapIq = status.SwapIq;
        _iqImbalanceEnabled = status.IqImbalanceEnabled;
        _iqImbalanceAmplitudeDb = IqImbalancePolicy.NormalizeAmplitudeDb(status.IqImbalanceAmplitudeDb);
        _iqImbalancePhaseDeg = IqImbalancePolicy.NormalizePhaseDeg(status.IqImbalancePhaseDeg);
        _fmStereoEnabled = status.FmStereoEnabled;
        _fmDeEmphasis = status.FmDeEmphasis;
        _fmPilotLockThresholdPercent = status.FmPilotLockThresholdPercent;
        _fmStereoBlendPercent = status.FmStereoBlendPercent;
        _ssbOffsetHz = status.SsbOffsetHz;
        _ssbLowCutHz = status.SsbLowCutHz;
        _ssbHighCutHz = status.SsbHighCutHz;
        _fmNoiseReductionPercent = status.FmNoiseReductionPercent;
        _cwPitchHz = status.CwPitchHz;
        _cwDecoderEnabled = status.CwDecoderEnabled;
        _cwWpm = status.CwDecoderWpm;
        _cwThresholdPercent = status.CwDecoderThresholdPercent;
        _autoModeEnabled = status.AutoModeEnabled;
        _rtlAgcSupported = status.RtlAgcSupported;
        _rtlAgc = status.RtlAgc;
        _rtlAgcTuningSupported = status.RtlAgcTuningSupported;
        _rtlAgcThreshold = RtlAgcTuningPolicy.NormalizeThreshold(status.RtlAgcThreshold);
        _rtlAgcAttack = RtlAgcTuningPolicy.NormalizeAttack(status.RtlAgcAttack);
        _rtlAgcDecay = RtlAgcTuningPolicy.NormalizeDecay(status.RtlAgcDecay);
        _directSamplingMode = status.DirectSampling;
        _clockSourceSupported = status.ClockSourceSupported;
        _clockSources = status.ClockSources;
        _clockSource = string.IsNullOrWhiteSpace(status.ClockSource) ? "Internal" : status.ClockSource;
        _timeSourceSupported = status.TimeSourceSupported;
        _timeSources = status.TimeSources;
        _timeSource = string.IsNullOrWhiteSpace(status.TimeSource) ? "Internal" : status.TimeSource;
        _antennaSupported = status.AntennaSupported;
        _antennas = status.Antennas;
        if (_antennaSupported && !string.IsNullOrWhiteSpace(status.Antenna))
        {
            _antenna = status.Antenna;
        }
        _agcMode = status.AgcMode;
        _agcTargetLevelPercent = status.AgcTargetLevelPercent;
        _agcAttackMs = status.AgcAttackMs;
        _agcReleaseMs = status.AgcReleaseMs;
        _agcDecayMs = status.AgcDecayMs;
        _rdsState = status.RdsState;
        _compressorEnabled = status.CompressorEnabled;
        _compressorThresholdDb = status.CompressorThresholdDb;
        _compressorRatio = status.CompressorRatio;
        _compressorAttackMs = status.CompressorAttackMs;
        _compressorReleaseMs = status.CompressorReleaseMs;
        _equalizerEnabled = status.EqualizerEnabled;
        _equalizerGains = AudioEqualizerPolicy.NormalizeGains(status.EqualizerGains);
        _offsetTuningEnabled = status.OffsetTuningEnabled;
        _offsetTuningHz = status.OffsetTuningHz;
        _upconverterSupported = status.UpconverterSupported;
        _upconverterEnabled = status.UpconverterEnabled;
        _upconverterLoHz = UpconverterPolicy.NormalizeLoHz(status.UpconverterLoHz);
        _upconverterMode = UpconverterPolicy.NormalizeModeForLo(_upconverterLoHz, status.UpconverterMode);
        _hardwareCenterFrequency = status.HardwareCenterFrequency;
        _sensorsSupported = status.SensorsSupported;
        _sensors = status.Sensors;
        _gpioSupported = status.GpioSupported;
        _gpioBanks = status.GpioBanks;
        _gpioLastAppliedSignature = string.Empty;
        _gpioAutoErrorShown = false;
        Display.MinFrequencyHz = MinFrequency;

        _initializing = true;
        AutoGainSwitch.IsChecked = _gainAuto;
        ConfigureGainSlider(_tunerGains, _gainTenthDb);
        BiasTeeSwitch.IsEnabled = status.BiasTeeSupported;
        BiasTeeSwitch.IsChecked = status.BiasTeeOn;
        RtlAgcSwitch.IsEnabled = _rtlAgcSupported;
        RtlAgcSwitch.IsChecked = _rtlAgc;
        RtlAgcThresholdSlider.Value = Math.Clamp(_rtlAgcThreshold, RtlAgcThresholdSlider.Minimum, RtlAgcThresholdSlider.Maximum);
        RtlAgcAttackSlider.Value = Math.Clamp(_rtlAgcAttack, RtlAgcAttackSlider.Minimum, RtlAgcAttackSlider.Maximum);
        RtlAgcDecaySlider.Value = Math.Clamp(_rtlAgcDecay, RtlAgcDecaySlider.Minimum, RtlAgcDecaySlider.Maximum);
        DirectSamplingCombo.IsEnabled = status.DirectSamplingSupported && !_upconverterEnabled;
        DirectSamplingCombo.SelectedIndex = _directSamplingMode switch
        {
            DirectSamplingMode.I => 1,
            DirectSamplingMode.Q => 2,
            DirectSamplingMode.Auto => 3,
            _ => 0,
        };
        TunerFilterBandwidthCombo.SelectedIndex = _tunerFilterBandwidth switch
        {
            TunerFilterBandwidthMode.Narrow => 1,
            TunerFilterBandwidthMode.Medium => 2,
            TunerFilterBandwidthMode.Wide => 3,
            _ => 0,
        };
        if (status.SampleRateFallback)
        {
            var fallbackPreset = SampleRatePolicy.NearestPreset(status.RequestedSampleRate);
            _selectedSampleRate = fallbackPreset;
            _customSampleRateHz = status.ActualSampleRate;
            SelectSampleRatePreset(fallbackPreset);
            CustomSampleRatePanel.Visibility = Visibility.Collapsed;
        }

        PopulateClockSourceCombo(_clockSources, _clockSource, _clockSourceSupported);
        PopulateTimeSourceCombo(_timeSources, _timeSource, _timeSourceSupported);
        PopulateAntennaCombo(_antennas, _antenna, _antennaSupported);
        AgcCombo.SelectedIndex = _agcMode switch
        {
            AgcMode.Off => 0,
            AgcMode.Fast => 1,
            AgcMode.Slow => 3,
            _ => 2,
        };
        CompressorSwitch.IsChecked = _compressorEnabled;
        CompressorThresholdSlider.Value = Math.Clamp(_compressorThresholdDb, CompressorThresholdSlider.Minimum, CompressorThresholdSlider.Maximum);
        CompressorRatioSlider.Value = Math.Clamp(_compressorRatio, CompressorRatioSlider.Minimum, CompressorRatioSlider.Maximum);
        CompressorAttackSlider.Value = Math.Clamp(_compressorAttackMs, CompressorAttackSlider.Minimum, CompressorAttackSlider.Maximum);
        CompressorReleaseSlider.Value = Math.Clamp(_compressorReleaseMs, CompressorReleaseSlider.Minimum, CompressorReleaseSlider.Maximum);
        UpdateCompressorUi();
        EqualizerSwitch.IsChecked = _equalizerEnabled;
        SetEqualizerSliders();
        UpdateEqualizerUi();
        OffsetTuningSwitch.IsChecked = _offsetTuningEnabled;
        OffsetTuningSlider.Value = Math.Clamp(_offsetTuningHz / 1000.0, OffsetTuningSlider.Minimum, OffsetTuningSlider.Maximum);
        SwapIqSwitch.IsChecked = _swapIq;
        IqImbalanceSwitch.IsChecked = _iqImbalanceEnabled;
        IqImbalanceAmplitudeSlider.Value = _iqImbalanceAmplitudeDb;
        IqImbalancePhaseSlider.Value = _iqImbalancePhaseDeg;
        _updatingSsbPassband = true;
        SsbLowCutSlider.Value = _ssbLowCutHz;
        SsbHighCutSlider.Value = _ssbHighCutHz;
        _updatingSsbPassband = false;
        UpdateSsbPassbandLabels();
        _updatingFmNr = true;
        FmNrSlider.Value = Math.Clamp(_fmNoiseReductionPercent, FmNrSlider.Minimum, FmNrSlider.Maximum);
        _updatingFmNr = false;
        UpdateFmNrLabel();
        _updatingCw = true;
        CwPitchSlider.Value = _cwPitchHz;
        _updatingCw = false;
        UpdateCwPitchLabel();
        FmStereoSwitch.IsChecked = _fmStereoEnabled;
        DeEmphasisCombo.SelectedIndex = _fmDeEmphasis switch
        {
            FmDeEmphasisMode.Us75 => 1,
            FmDeEmphasisMode.Off => 2,
            _ => 0,
        };
        AutoModeSwitch.IsChecked = _autoModeEnabled;
        BiasTeeSwitch.ToolTip = status.BiasTeeSupported
            ? "Supply 5 V on the antenna port for an external LNA"
            : "Not supported by this receiver";
        RtlAgcSwitch.ToolTip = _rtlAgcSupported
            ? "Enable the RTL2832U digital AGC"
            : "RTL AGC is only available on RTL-SDR receivers";
        DirectSamplingCombo.ToolTip = _upconverterEnabled
            ? "Direct sampling is bypassed while the virtual upconverter is enabled"
            : status.DirectSamplingSupported
                ? "RTL-SDR direct sampling: Off, I, Q, or Auto (Q branch below 24 MHz)"
                : "Direct sampling is not supported by this receiver or librtlsdr build";
        _initializing = false;
        UpdateRtlAgcTuningUi();
        UpdateUsbBufferUi();
        UpdateSoapyStreamArgsUi();
        UpdateGainTableUi();
        UpdateTunerFilterBandwidthUi();
        UpdateUpconverterUi();
        UpdateIqImbalanceUi();
        UpdateSensorsUi();
        UpdateGpioUi();
        ApplyBandGpio(force: true);
        UpdateOffsetTuningLabel();
        _dcOffsetAppliedI = status.DcOffsetI;
        _dcOffsetAppliedQ = status.DcOffsetQ;
        UpdateDcOffsetUi();

        DevicePillText.Text = device.DisplayName;
        TunerBadgeText.Text = ShortTunerName(status.TunerName);
        var gainStepText = _rtlGainTable.Count > 0
            ? $"{status.TunerGainsTenthDb.Length} custom gain steps"
            : $"{status.TunerGainsTenthDb.Length} gain steps";
        TunerInfoText.Text = $"Tuner: {status.TunerName} · {gainStepText}";
        UpdateGainUi();
        UpdateGainStageUi();
        UpdateGainTableUi();
        UpdateSsbPassbandUi();
        UpdateCwUi();
        UpdateFmStereoUi();
        UpdateAgcSettingsUi();
        UpdateRdsUi();
        UpdateFrequencyReadouts(_currentCenter, _currentVfo);
        UpdateSpectrumInfo();
        ClearSpectrumHistory();
        UpdateUiState();

        if (!status.AudioAvailable)
        {
            _audioErrorShown = true;
            ShowToast($"Audio output unavailable: {status.AudioError}", error: true);
        }
        else if (_audioExclusiveMode && status.AudioExclusiveFallback)
        {
            ShowToast("WASAPI exclusive mode unavailable · using shared output", error: true);
        }
        else if (status.SampleRateFallback)
        {
            ShowToast($"{status.RequestedSampleRate / 1e6:F3} MS/s not supported · using {status.ActualSampleRate / 1e6:F3} MS/s");
        }
        else
        {
            ShowToast($"Receiver live · {_currentVfo / 1e6:F3} MHz {_currentMode}");
        }
    }

    private void StopReceiver(bool showToast = false)
    {
        if (_running) AppLog.Info("Stopping receiver");
        var wasPlayback = _iqPlaybackActive;
        StopScan(found: false);

        string? savedPath = null;
        if (_recording)
        {
            savedPath = _engine.StopRecording();
            _recording = false;
        }

        string? savedIqPath = null;
        if (_iqRecording)
        {
            savedIqPath = _engine.StopIqRecording();
            _iqRecording = false;
            if (savedIqPath != null) _lastIqRecordPath = savedIqPath;
        }

        _scheduledRecordingActive = false;
        StopScanHistoryLog(showToast: false, updateSwitch: false);
        _engine.Stop();
        _running = false;
        _iqPlaybackActive = false;
        _iqPlaybackPath = null;
        _gpioSupported = false;
        _gpioBanks = Array.Empty<SdrGpioBank>();
        _gpioLastAppliedSignature = string.Empty;
        _gpioAutoErrorShown = false;
        _activeSoapyStreamArgs = Array.Empty<string>();
        _rdsState = RdsState.Empty;
        UpdateRdsUi();
        _cwDecoderWindow?.ClearDecodedText();
        _cwDecoderWindow?.UpdateDecoded(string.Empty, false, false, 0, _cwDecoderEnabled);
        UpdateDtmfDisplay(string.Empty);

        _initializing = true;
        RecordToggle.IsChecked = false;
        _initializing = false;
        RecordLabel.Text = "Record";
        System.Windows.Automation.AutomationProperties.SetName(RecordToggle, RecordLabel.Text);
        RecordDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "RedBrush");
        RecordStatusText.Text = savedPath != null ? $"Saved {Path.GetFileName(savedPath)}" : "Ready to record";
        UpdateIqUi();
        if (savedIqPath != null)
        {
            IqStatusText.Text = $"Saved {Path.GetFileName(savedIqPath)}";
        }
        else if (!wasPlayback)
        {
            IqStatusText.Text = _lastIqRecordPath != null ? $"Saved {Path.GetFileName(_lastIqRecordPath)}" : "Ready to record IQ";
        }

        UpdateUiState();

        if (savedPath != null)
        {
            ShowToast($"Saved {Path.GetFileName(savedPath)}");
        }
        else if (savedIqPath != null)
        {
            ShowToast($"Saved IQ {Path.GetFileName(savedIqPath)}");
        }
        else if (wasPlayback)
        {
            ShowToast("IQ playback stopped");
        }
        else if (showToast)
        {
            ShowToast("Receiver stopped");
        }
    }

    private void RestartReceiver()
    {
        if (!_running) return;
        StopReceiver(showToast: false);
        StartReceiver();
    }

    private void UpdateUiState()
    {
        var green = (Brush)FindResource("GreenBrush");
        var muted = (Brush)FindResource("MutedBrush");
        var text = (Brush)FindResource("TextBrush");
        var bg = (Brush)FindResource("BgBrush");

        LiveStatusText.Text = _iqPlaybackActive ? "IQ PLAYBACK" : (_running ? "LIVE" : "STOPPED");
        LiveStatusText.Foreground = _running ? green : muted;
        StatusDot.Fill = _running ? green : muted;
        StartStopLabel.Text = _iqPlaybackActive ? "Stop Playback" : (_running ? "Stop Receiver" : "Start Receiver");
        System.Windows.Automation.AutomationProperties.SetName(StartStopButton, StartStopLabel.Text);
        StartStopButton.Style = (Style)FindResource(_running ? "DangerButton" : "PrimaryButton");
        StartStopIcon.Data = Geometry.Parse(_running ? "M 0,0 L 10,0 L 10,10 L 0,10 Z" : "M 0,0 L 9,5.5 L 0,11 Z");
        StartStopIcon.Fill = _running ? text : bg;
        Display.IsLive = _running;
        ScanToggle.IsEnabled = _running && !_iqPlaybackActive;
        RecordToggle.IsEnabled = _running;
        SignalHistorySwitch.IsEnabled = _running;
        if (!_running && (_signalHistoryWriter != null || SignalHistorySwitch.IsChecked == true)) StopSignalHistoryLog();
        AutoTuneButton.IsEnabled = _running;
        UpdateAutoModeUi();
        UpdateSensorsUi();
        UpdateGpioUi();
        UpdateSoapyStreamArgsUi();
        UpdateGainTableUi();
        UpdateIqUi();
        UpdateAudioOutputUi();

        if (!_running)
        {
            _stereoIndicatorVisible = false;
            _stereoLostSince = DateTime.MinValue;
            StereoPill.Visibility = Visibility.Hidden;
            UpdateStatusTexts();
        }

        UpdateMiniView();
    }

    private void UpdateStereoIndicator(bool locked)
    {
        var now = DateTime.UtcNow;
        if (locked)
        {
            _stereoLostSince = DateTime.MinValue;
            if (!_stereoIndicatorVisible)
            {
                _stereoIndicatorVisible = true;
                StereoPill.Visibility = Visibility.Visible;
            }

            return;
        }

        if (!_stereoIndicatorVisible) return;
        if (_stereoLostSince == DateTime.MinValue)
        {
            _stereoLostSince = now;
            return;
        }

        if ((now - _stereoLostSince).TotalMilliseconds < 600) return;
        _stereoIndicatorVisible = false;
        _stereoLostSince = DateTime.MinValue;
        StereoPill.Visibility = Visibility.Hidden;
    }

    private void UpdateFrequencyReadouts(double center, double vfo)
    {
        FrequencyReadout.Text = FormatFrequencySpaced(vfo);
        CenterReadout.Text = $"CENTER {FormatFrequencySpaced(center)} MHz";
        Display.CenterFrequency = center;
        Display.VfoFrequency = vfo;
        UpdatePpmLabel();
        UpdateFrequencyCalibrationSummary();
        UpdateSpectrumInfo();
        UpdateMiniView();
    }

    private void UpdateSpectrumInfo()
    {
        var span = Display.ViewSpanHz;
        var spanText = span >= 1_000_000
            ? $"{span / 1e6:F3} MHz"
            : span >= 1000
                ? $"{span / 1000:0.#} kHz"
                : $"{span:0} Hz";
        var zoom = Display.ZoomFactor;
        var centerLabel = zoom > 1.001
            ? $"VIEW {Display.ViewCenterFrequency / 1e6:F3} MHz"
            : $"CENTER {_currentCenter / 1e6:F3} MHz";
        SpectrumInfoText.Text = $"{centerLabel}  ·  SPAN {spanText}";
        ZoomLevelText.Text = zoom <= 1.001 ? "1×" : $"{zoom:0.#}×";
        ZoomInButton.IsEnabled = zoom < SdrDisplay.MaxZoom - 0.001;
        ZoomOutButton.IsEnabled = zoom > 1.001;
        ZoomResetButton.IsEnabled = zoom > 1.001;
    }

    private void ZoomInButton_Click(object sender, RoutedEventArgs e)
    {
        Display.ZoomIn();
    }

    private void ZoomOutButton_Click(object sender, RoutedEventArgs e)
    {
        Display.ZoomOut();
    }

    private void ZoomResetButton_Click(object sender, RoutedEventArgs e)
    {
        Display.ResetZoom();
    }

    private void RefreshZoomPresetCombo(int selectIndex = -1)
    {
        _updatingZoomPresets = true;
        ZoomPresetCombo.Items.Clear();
        foreach (var preset in _zoomPresets)
        {
            ZoomPresetCombo.Items.Add(preset.Name);
        }

        ZoomPresetCombo.SelectedIndex = selectIndex >= 0 && selectIndex < _zoomPresets.Count ? selectIndex : -1;
        _updatingZoomPresets = false;
    }

    private void ZoomPresetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingZoomPresets) return;
        var index = ZoomPresetCombo.SelectedIndex;
        if (index < 0 || index >= _zoomPresets.Count) return;
        var preset = _zoomPresets[index];
        Display.SetViewPreset(preset.CenterFrequencyHz, preset.SpanHz);
        UpdateSpectrumInfo();
        ShowToast($"Recalled {preset.DetailText}");
    }

    private void SaveZoomPresetButton_Click(object sender, RoutedEventArgs e)
    {
        if (_zoomPresets.Count >= PanadapterZoomPresetStore.MaxPresets)
        {
            ShowToast($"Zoom preset limit reached ({PanadapterZoomPresetStore.MaxPresets})", error: true);
            return;
        }

        var preset = new PanadapterZoomPreset(
            PanadapterZoomPresetStore.NextName(_zoomPresets),
            Display.ViewCenterFrequency,
            Display.ViewSpanHz,
            Display.ZoomFactor);
        _zoomPresets.Add(preset);
        RefreshZoomPresetCombo(_zoomPresets.Count - 1);
        ShowToast($"Saved {preset.DetailText}");
    }

    private void DeleteZoomPresetButton_Click(object sender, RoutedEventArgs e)
    {
        var index = ZoomPresetCombo.SelectedIndex;
        if (index < 0 || index >= _zoomPresets.Count)
        {
            ShowToast("Select a zoom preset to delete", error: true);
            return;
        }

        var removed = _zoomPresets[index];
        _zoomPresets.RemoveAt(index);
        RefreshZoomPresetCombo();
        ShowToast($"Deleted {removed.Name}");
    }

    private void ExportImageButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "AetherSDR",
                SpectrumExportPolicy.FolderName);
            Directory.CreateDirectory(folder);
            var path = SpectrumExportPolicy.EnsureUniquePath(folder, DateTime.Now);
            var width = Math.Max(1, (int)Math.Round(Display.ActualWidth));
            var height = Math.Max(1, (int)Math.Round(Display.ActualHeight));
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(Display);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(path))
            {
                encoder.Save(stream);
            }

            ShowToast($"Saved {Path.GetFileName(path)}");
        }
        catch (Exception ex)
        {
            ShowToast($"Image export failed: {ex.Message}", error: true);
        }
    }

    private void ClearSpectrumHistory()
    {
        Array.Fill(_displaySpectrum, -110f);
        _lastSpectrumVersion = -1;
        _lastCenterFrequency = _currentCenter;
        _displayFftSize = _fftSize;
        Display.ClearWaterfall();
        Display.ClearTraces();
        Display.UpdateFrame(_displaySpectrum, _fftSize);
    }

    private void UiTimer_Tick(object? sender, EventArgs e)
    {
        UpdateRecordSchedule(DateTime.Now);
        UpdateScheduledActions(DateTime.Now);
        if (!_running)
        {
            return;
        }

        var status = _engine.GetStatus();
        if (!status.IsRunning)
        {
            var error = status.LastError;
            var wasIqPlayback = _iqPlaybackActive;
            var playbackFinished = status.IqPlaybackFinished;
            var playbackPath = status.IqPlaybackPath;
            _engine.Stop();
            _running = false;
            _recording = false;
            _iqRecording = false;
            _iqPlaybackActive = false;
            _iqPlaybackPath = null;
            _scheduledRecordingActive = false;
            StopScanHistoryLog(showToast: false, updateSwitch: false);
            _initializing = true;
            RecordToggle.IsChecked = false;
            _initializing = false;
            RecordLabel.Text = "Record";
            System.Windows.Automation.AutomationProperties.SetName(RecordToggle, RecordLabel.Text);
            RecordDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "RedBrush");
            RecordStatusText.Text = "Ready to record";
            UpdateUiState();
            if (wasIqPlayback && playbackFinished)
            {
                IqStatusText.Text = $"Finished {Path.GetFileName(playbackPath ?? "IQ file")}";
            }
            else if (wasIqPlayback)
            {
                IqStatusText.Text = "Ready to record IQ";
            }

            if (!string.IsNullOrEmpty(error))
            {
                ShowToast(error, error: true);
            }
            else if (wasIqPlayback && playbackFinished)
            {
                ShowToast($"IQ playback finished · {Path.GetFileName(playbackPath ?? "IQ file")}");
            }

            return;
        }

        _actualSampleRate = status.ActualSampleRate;
        if (_dcOffsetMode == DcOffsetMode.Auto &&
            (Math.Abs(status.DcOffsetI - _dcOffsetAppliedI) > 0.05 || Math.Abs(status.DcOffsetQ - _dcOffsetAppliedQ) > 0.05))
        {
            _dcOffsetAppliedI = status.DcOffsetI;
            _dcOffsetAppliedQ = status.DcOffsetQ;
            UpdateDcOffsetUi();
        }

        _lastTunerShort = ShortTunerName(status.TunerName);
        _lastAudioAvailable = status.AudioAvailable;
        _lastDroppedBytes = status.DroppedBytes;
        UpdateAudioOutputUi(status);
        Display.SampleRate = _actualSampleRate;

        var hardwareCenterChanged = Math.Abs(status.HardwareCenterFrequency - _hardwareCenterFrequency) > 1.0;
        if (hardwareCenterChanged)
        {
            _hardwareCenterFrequency = status.HardwareCenterFrequency;
            UpdateUpconverterUi();
        }

        if (status.SensorsSupported != _sensorsSupported || !SensorsEqual(_sensors, status.Sensors))
        {
            _sensorsSupported = status.SensorsSupported;
            _sensors = status.Sensors;
            UpdateSensorsUi();
        }

        if (status.GpioSupported != _gpioSupported || !GpioBanksEqual(_gpioBanks, status.GpioBanks))
        {
            _gpioSupported = status.GpioSupported;
            _gpioBanks = status.GpioBanks;
            UpdateGpioUi();
        }

        if (!SoapyStreamArgsPolicy.AreEqual(_activeSoapyStreamArgs, status.StreamArgs))
        {
            _activeSoapyStreamArgs = status.StreamArgs;
            UpdateSoapyStreamArgsUi();
        }

        var statusCenter = _iqPlaybackActive ? status.CenterFrequency : HardwareToCalibratedFrequency(status.CenterFrequency);
        var statusVfo = _iqPlaybackActive ? status.VfoFrequency : HardwareToCalibratedFrequency(status.VfoFrequency);
        var centerChanged = Math.Abs(statusCenter - _currentCenter) > 1.0;
        var vfoChanged = Math.Abs(statusVfo - _currentVfo) > 1.0;
        if (centerChanged) _currentCenter = statusCenter;
        if (vfoChanged) _currentVfo = statusVfo;
        if (centerChanged || vfoChanged)
        {
            UpdateFrequencyReadouts(_currentCenter, _currentVfo);
        }
        if (vfoChanged)
        {
            UpdateFmStereoUi();
            UpdateRepeaterUi();
            ApplyEffectivePpm();
            ApplyBandGpio();
            UpdateGpioSummary();
        }

        if (status.AutoModeEnabled &&
            (status.Mode != _currentMode || Math.Abs(status.BandwidthHz - _currentBandwidth) > 1.0))
        {
            ApplyDetectedMode(status.Mode, status.BandwidthHz);
        }

        UpdateSignalDisplay(status.SignalDbfs);
        UpdateDtmfDisplay(status.DtmfDigits);
        UpdateToneSquelchStatus(status);
        UpdateToneScan(DateTime.UtcNow);
        UpdateStereoIndicator(status.StereoLocked);
        if (!ReferenceEquals(_rdsState, status.RdsState))
        {
            _rdsState = status.RdsState;
            UpdateRdsUi();
        }

        if (_cwDecoderWindow != null)
        {
            var cw = status.CwState;
            _cwDecoderWindow.UpdateDecoded(cw.Text, cw.Keyed, cw.SignalPresent, cw.CharactersDecoded, status.CwDecoderEnabled);
        }

        if (!status.AudioAvailable && !_audioErrorShown)
        {
            _audioErrorShown = true;
            ShowToast($"Audio output unavailable: {status.AudioError}", error: true);
        }

        if (_recording && !status.Recording)
        {
            _recording = false;
            _scheduledRecordingActive = false;
            _initializing = true;
            RecordToggle.IsChecked = false;
            _initializing = false;
            RecordLabel.Text = "Record";
            System.Windows.Automation.AutomationProperties.SetName(RecordToggle, RecordLabel.Text);
            RecordDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "RedBrush");
            RecordStatusText.Text = "Ready to record";
            UpdateRecordScheduleUi(DateTime.Now);
        }
        else if (_recording)
        {
            var partText = status.RecordSegmentIndex > 1 ? $" · part {status.RecordSegmentIndex}" : string.Empty;
            RecordStatusText.Text = $"Recording {FormatTime(status.RecordSeconds)}{partText}";
        }

        if (_iqRecording && !status.IqRecording)
        {
            _iqRecording = false;
            UpdateIqUi();
            IqStatusText.Text = "Ready to record IQ";
        }
        else if (_iqRecording)
        {
            var iqName = status.IqRecordPath != null ? Path.GetFileName(status.IqRecordPath) : "IQ file";
            IqStatusText.Text = $"Recording IQ {IqRecordingPolicy.FormatDuration(status.IqRecordSeconds)} · {IqRecordingPolicy.FormatSampleRate((int)status.ActualSampleRate)} · {IqRecordingPolicy.FormatBytes(status.IqRecordBytes)} · {iqName}";
        }

        if (_iqPlaybackActive && status.IqPlaybackActive)
        {
            var iqName = status.IqPlaybackPath != null ? Path.GetFileName(status.IqPlaybackPath) : "IQ file";
            IqStatusText.Text = $"Playing {iqName} · {IqRecordingPolicy.FormatDuration(status.IqPlaybackSeconds)} / {IqRecordingPolicy.FormatDuration(status.IqPlaybackTotalSeconds)} · {IqRecordingPolicy.FormatSampleRate((int)status.ActualSampleRate)} · {IqRecordingPolicy.FormatFrequencyMHz(status.VfoFrequency)}";
        }

        var now = DateTime.UtcNow;
        if (now - _lastStatusUpdate >= TimeSpan.FromMilliseconds(120))
        {
            _lastStatusUpdate = now;
            UpdateStatusTexts();
        }

        if (_engine.TryGetSpectrum(_spectrumScratch, out var version, out var currentFftSize) && version != _lastSpectrumVersion)
        {
            _lastSpectrumVersion = version;
            if (currentFftSize != _displayFftSize)
            {
                _displayFftSize = currentFftSize;
                Array.Fill(_displaySpectrum, -110f);
                Display.ClearWaterfall();
                Display.ClearTraces();
            }

            if (_lastCenterFrequency < 0 || Math.Abs(_currentCenter - _lastCenterFrequency) > 1.0)
            {
                Array.Fill(_displaySpectrum, -110f);
                _lastCenterFrequency = _currentCenter;
                Display.ClearWaterfall();
                Display.ClearTraces();
            }

            for (var i = 0; i < currentFftSize; i++)
            {
                _displaySpectrum[i] = _spectrumScratch[i];
            }

            Display.UpdateFrame(_displaySpectrum, currentFftSize);
            if (_scanAutoThreshold) UpdateAutoThresholdEstimate();
            if (_autoNoiseFloorEnabled || _noiseFloorLineEnabled) UpdateAutoNoiseFloor();
        }

        if (_scanning)
        {
            var threshold = ResolveScanThreshold(status.SquelchDb);
            if (_priorityChecking)
            {
                if (now >= _priorityDwellUntil)
                {
                    var priorityFound = IsScanSignalQualified(status, threshold);
                    _priorityChecking = false;
                    _priorityNextCheckAt = now.AddMilliseconds(_priorityIntervalMs);
                    if (priorityFound)
                    {
                        RecordScanHit(_currentVfo, status.SignalDbfs, "priority", "Priority");
                        ShowToast($"Priority signal at {_currentVfo / 1e6:F3} MHz");
                        if (_scanMode == ScanMode.Stop)
                        {
                            StopScan(found: true);
                        }
                        else if (_scanMode == ScanMode.Pause)
                        {
                            _scanHoldingSignal = true;
                            _scanResumeAt = null;
                            ScanStatusText.Text = $"Priority found {_currentVfo / 1e6:F3} MHz";
                            ScanStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AmberBrush");
                        }
                        else
                        {
                            ApplyVfo(_scanNextFrequency);
                            _scanDwellUntil = now.AddMilliseconds(_scanDwellMs);
                            ScanStatusText.Text = "Scanning…";
                        }
                    }
                    else
                    {
                        ApplyVfo(_scanNextFrequency);
                        _scanDwellUntil = now.AddMilliseconds(_scanDwellMs);
                        ScanStatusText.Text = "Scanning…";
                    }
                }
            }
            else if (_priorityEnabled && _priorityFrequencyHz > 0 && !_scanHoldingSignal && now >= _priorityNextCheckAt)
            {
                _priorityChecking = true;
                _priorityDwellUntil = now.AddMilliseconds(_scanDwellMs);
                ApplyVfo(_priorityFrequencyHz);
                ScanStatusText.Text = $"Priority {_priorityFrequencyHz / 1e6:F3} MHz";
                ScanStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AmberBrush");
            }
            else if (_scanHoldingSignal)
            {
                if (IsScanSignalQualified(status, threshold))
                {
                    _scanResumeAt = null;
                    ScanStatusText.Text = $"Found {_currentVfo / 1e6:F3} MHz";
                    ScanStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AmberBrush");
                }
                else if (_scanResumeAt == null)
                {
                    _scanResumeAt = now.AddMilliseconds(_scanResumeDelayMs);
                    ScanStatusText.Text = "Signal dropped · resuming…";
                    ScanStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AmberBrush");
                }
                else if (now >= _scanResumeAt.Value)
                {
                    _scanHoldingSignal = false;
                    _scanResumeAt = null;
                    if (AdvanceScanChannel(now))
                    {
                        ScanStatusText.Text = "Scanning…";
                    }
                }
            }
            else if (now >= _scanDwellUntil)
            {
                if (IsScanSignalQualified(status, threshold) && _scanMode != ScanMode.Loop)
                {
                    if (_scanMode == ScanMode.Stop)
                    {
                        RecordScanHit(_currentVfo, status.SignalDbfs, _scanSourceKey, "Signal");
                        StopScan(found: true);
                        ShowToast($"Signal found at {_currentVfo / 1e6:F3} MHz");
                    }
                    else
                    {
                        _scanHoldingSignal = true;
                        _scanResumeAt = null;
                        ScanStatusText.Text = $"Found {_currentVfo / 1e6:F3} MHz";
                        ScanStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AmberBrush");
                        RecordScanHit(_currentVfo, status.SignalDbfs, _scanSourceKey, "Signal");
                        ShowToast($"Signal found at {_currentVfo / 1e6:F3} MHz");
                    }
                }
                else
                {
                    if (_scanMode == ScanMode.Loop && IsScanSignalQualified(status, threshold))
                    {
                        RecordScanHit(_currentVfo, status.SignalDbfs, _scanSourceKey, "Signal");
                    }

                    AdvanceScanChannel(now);
                }
            }
        }
    }

    private void Display_TuneRequested(double frequencyHz)
    {
        StopScan(found: false);
        ApplyVfo(frequencyHz);
    }

    private void Display_RecenterRequested(double frequencyHz)
    {
        StopScan(found: false);
        ApplyTuneTo(frequencyHz);
    }

    private void Display_StepRequested(int direction)
    {
        if (_wheelMode == WheelBehavior.Zoom)
        {
            StepFrequency(direction);
        }
        else
        {
            StepFrequency(direction, stepHz: GetMouseWheelStepHz());
        }
    }

    private void ApplyTuneTo(double frequencyHz)
    {
        var clamped = Math.Clamp(frequencyHz, MinFrequency, MaxFrequency);
        AppLog.Debug(string.Create(CultureInfo.InvariantCulture, $"Tune to {clamped / 1e6:F6} MHz"));
        _currentCenter = clamped;
        _currentVfo = clamped;
        _recoveryDirty = true;
        _engine.TuneTo(CalibratedToHardwareFrequency(clamped));
        ApplyEffectivePpm();
        ApplyBandGpio();
        UpdateGpioSummary();
        UpdateFrequencyReadouts(_currentCenter, _currentVfo);
        UpdateFmStereoUi();
        UpdateRepeaterUi();
        ClearSpectrumHistory();
        UpdateSignalDisplay(_lastSignalDbfs);
    }

    private void ApplyVfo(double frequencyHz)
    {
        var clamped = Math.Clamp(frequencyHz, MinFrequency, MaxFrequency);
        var rate = _actualSampleRate > 0 ? _actualSampleRate : GetRequestedSampleRate();
        var recenter = Math.Abs(clamped - _currentCenter) > 0.42 * rate;
        if (recenter)
        {
            _currentCenter = clamped;
            ClearSpectrumHistory();
        }

        _currentVfo = clamped;
        _recoveryDirty = true;
        _engine.SetVfoFrequency(CalibratedToHardwareFrequency(clamped));
        ApplyEffectivePpm();
        ApplyBandGpio();
        UpdateGpioSummary();
        UpdateFrequencyReadouts(_currentCenter, _currentVfo);
        UpdateFmStereoUi();
        UpdateRepeaterUi();
        UpdateSignalDisplay(_lastSignalDbfs);
    }

    private void StepFrequency(int direction, int multiplier = 1, double? stepHz = null)
    {
        StopScan(found: false);
        var step = stepHz ?? GetSelectedStepHz();
        ApplyVfo(_currentVfo + direction * step * multiplier);
    }

    private double GetSelectedStepHz()
    {
        if (StepCombo.SelectedItem is ComboBoxItem item &&
            item.Tag is string tag &&
            double.TryParse(tag, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }

        return 100_000;
    }

    private void SetStepCombo(double stepHz)
    {
        for (var i = 0; i < StepCombo.Items.Count; i++)
        {
            if (StepCombo.Items[i] is ComboBoxItem item &&
                item.Tag is string tag &&
                double.TryParse(tag, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
                Math.Abs(value - stepHz) < 0.5)
            {
                StepCombo.SelectedIndex = i;
                return;
            }
        }
    }

    private void StepDownButton_Click(object sender, RoutedEventArgs e) => StepFrequency(-1);

    private void StepUpButton_Click(object sender, RoutedEventArgs e) => StepFrequency(1);

    private void TuneButton_Click(object sender, RoutedEventArgs e) => ApplyFrequencyEntry(FrequencyEntry);

    private void FrequencyEntry_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyFrequencyEntry(FrequencyEntry);
            e.Handled = true;
        }
    }

    private void ApplyFrequencyEntry(TextBox entry)
    {
        var text = entry.Text;
        if (string.IsNullOrWhiteSpace(text)) return;
        if (!TryParseFrequency(text, out var frequencyHz))
        {
            ShowToast("Enter a frequency in MHz, e.g. 99.500 (or 100000 kHz / 100000000 Hz).", error: true);
            return;
        }

        if (frequencyHz < MinFrequency || frequencyHz > MaxFrequency)
        {
            var rangeText = _upconverterEnabled
                ? $"{UpconverterPolicy.FormatRangeMHz(_upconverterLoHz, _upconverterMode)} (upconverter {UpconverterPolicy.FormatMode(_upconverterMode)})"
                : _directSamplingMode == DirectSamplingMode.Off
                    ? "24 – 1766 MHz"
                    : "0.5 – 1766 MHz (direct sampling)";
            ShowToast($"Tuning range is {rangeText}; clamped to the nearest edge.", error: true);
        }

        entry.Text = string.Empty;
        StopScan(found: false);
        ApplyTuneTo(frequencyHz);
    }

    private static bool TryParseFrequency(string text, out double frequencyHz)
    {
        var value = text.Trim().ToLowerInvariant().Replace(" ", string.Empty).Replace(",", string.Empty).Replace("_", string.Empty);
        var multiplier = 1e6;
        if (value.EndsWith("mhz", StringComparison.Ordinal))
        {
            value = value[..^3];
            multiplier = 1e6;
        }
        else if (value.EndsWith("khz", StringComparison.Ordinal))
        {
            value = value[..^3];
            multiplier = 1e3;
        }
        else if (value.EndsWith("hz", StringComparison.Ordinal))
        {
            value = value[..^2];
            multiplier = 1.0;
        }
        else if (value.EndsWith("m", StringComparison.Ordinal))
        {
            value = value[..^1];
            multiplier = 1e6;
        }
        else if (value.EndsWith("k", StringComparison.Ordinal))
        {
            value = value[..^1];
            multiplier = 1e3;
        }
        else if (value.EndsWith("h", StringComparison.Ordinal))
        {
            value = value[..^1];
            multiplier = 1.0;
        }

        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
        {
            frequencyHz = 0;
            return false;
        }

        frequencyHz = parsed * multiplier;
        return true;
    }

    private void BandButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int index } && index >= 0 && index < _bandPresets.Count)
        {
            SelectBand(_bandPresets[index]);
        }
    }

    private void BandPlanButton_Click(object sender, RoutedEventArgs e)
    {
        var result = BandPlanDialog.Show(this, _bandPresets, _currentBand.Name);
        if (result == null) return;
        if (_scanning) StopScan(found: false);
        var oldName = _currentBand.Name;
        var oldIndex = _bandPresets.FindIndex(band => ReferenceEquals(band, _currentBand));
        if (oldIndex < 0) oldIndex = _bandPresets.FindIndex(band => string.Equals(band.Name, oldName, StringComparison.OrdinalIgnoreCase));
        var renamed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < Math.Min(_bandPresets.Count, result.Count); i++)
        {
            if (!string.Equals(_bandPresets[i].Name, result[i].Name, StringComparison.OrdinalIgnoreCase))
            {
                renamed[_bandPresets[i].Name] = result[i].Name;
            }
        }

        if (renamed.Count > 0 && _gainCalibration.Count > 0)
        {
            var updated = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in _gainCalibration)
            {
                var key = renamed.TryGetValue(pair.Key, out var newName) ? newName : pair.Key;
                if (!updated.ContainsKey(key)) updated[key] = pair.Value;
            }

            _gainCalibration = updated;
        }

        if (renamed.Count > 0 && _frequencyCalibration.Count > 0)
        {
            var updated = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in _frequencyCalibration)
            {
                var key = renamed.TryGetValue(pair.Key, out var newName) ? newName : pair.Key;
                if (!updated.ContainsKey(key)) updated[key] = pair.Value;
            }

            _frequencyCalibration = updated;
        }

        if (renamed.Count > 0 && _gpioBandMappings.Count > 0)
        {
            var updated = new Dictionary<string, GpioBandSetting>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in _gpioBandMappings)
            {
                var key = renamed.TryGetValue(pair.Key, out var newName) ? newName : pair.Key;
                if (!updated.ContainsKey(key)) updated[key] = pair.Value;
            }

            _gpioBandMappings = updated;
        }

        _bandPresets = result;
        var currentIndex = _bandPresets.FindIndex(band => string.Equals(band.Name, oldName, StringComparison.OrdinalIgnoreCase));
        if (currentIndex < 0) currentIndex = Math.Clamp(oldIndex, 0, _bandPresets.Count - 1);
        _currentBand = _bandPresets[currentIndex];
        BuildBandButtons();
        UpdateScanInfo();
        _gainCalibrationSummary = string.Empty;
        UpdateGainCalibrationSummary();
        _frequencyCalibrationSummary = string.Empty;
        UpdateFrequencyCalibrationSummary();
        _gpioLastAppliedSignature = string.Empty;
        if (_gpioBandSwitchingEnabled) ApplyBandGpio(force: true);
        UpdateGpioUi();
        SaveSettings();
        ShowToast("Band plan updated");
    }

    private void SelectBand(BandPreset preset)
    {
        StopScan(found: false);
        _currentBand = preset;
        _currentMode = preset.Mode;

        _initializing = true;
        SetModeRadio(preset.Mode);
        _initializing = false;

        ConfigureBandwidthForMode(preset.Mode, preset.BandwidthHz);
        SetStepCombo(preset.StepHz);
        UpdateScanInfo();
        ScanStatusText.Text = "Idle";
        ScanStatusText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        ApplyTuneTo(preset.DefaultHz);
    }

    private void UpdateAmDetectorUi()
    {
        if (AmDetectorPanel != null) AmDetectorPanel.Visibility = _currentMode == DemodMode.AM ? Visibility.Visible : Visibility.Collapsed;
        if (AmDetectorCombo != null)
        {
            var index = _amDetector switch
            {
                AmDetectorMode.SynchronousBoth => 1,
                AmDetectorMode.SynchronousUpper => 2,
                AmDetectorMode.SynchronousLower => 3,
                _ => 0,
            };
            if (AmDetectorCombo.SelectedIndex != index) AmDetectorCombo.SelectedIndex = index;
        }
        if (AmDetectorHint != null) AmDetectorHint.Text = AmDetectorPolicy.FormatSummary(_amDetector);
    }

    private void AmDetectorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (AmDetectorCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        if (!Enum.TryParse<AmDetectorMode>(tag, out var mode)) return;
        _amDetector = mode;
        _engine.SetAmDetector(mode);
        UpdateAmDetectorUi();
        ShowToast($"AM detector: {AmDetectorPolicy.Label(mode)}");
    }

    private void SetModeRadio(DemodMode mode)
    {
        switch (mode)
        {
            case DemodMode.WFM: ModeWfm.IsChecked = true; break;
            case DemodMode.NFM: ModeNfm.IsChecked = true; break;
            case DemodMode.AM: ModeAm.IsChecked = true; break;
            case DemodMode.USB: ModeUsb.IsChecked = true; break;
            case DemodMode.LSB: ModeLsb.IsChecked = true; break;
            case DemodMode.CW: ModeCw.IsChecked = true; break;
        }
    }

    private void ModeRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_initializing || _autoModeEnabled) return;
        if (sender is not RadioButton { Tag: string tag }) return;
        if (!Enum.TryParse<DemodMode>(tag, out var mode)) return;
        StopScan(found: false);
        _currentMode = mode;
        AppLog.Info($"Mode changed: {mode}");
        ConfigureBandwidthForMode(mode, null);
    }

    private void ConfigureBandwidthForMode(DemodMode mode, double? explicitBandwidthHz)
    {
        if (mode is DemodMode.USB or DemodMode.LSB)
        {
            var cuts = SsbPassbandPolicy.Normalize(_ssbLowCutHz, _ssbHighCutHz);
            _ssbLowCutHz = cuts.LowCutHz;
            _ssbHighCutHz = cuts.HighCutHz;
            _ssbOffsetHz = (_ssbLowCutHz + _ssbHighCutHz) * 0.5;
            _currentBandwidth = _ssbHighCutHz - _ssbLowCutHz;
            UpdateBandwidthLabel();
            Display.BandwidthHz = _currentBandwidth;
            _engine.SetSsbPassband(_ssbLowCutHz, _ssbHighCutHz);
            _engine.SetMode(mode, _currentBandwidth);
        }
        else
        {
            if (mode == DemodMode.CW && !explicitBandwidthHz.HasValue)
            {
                explicitBandwidthHz = _cwBandwidthHz;
            }

            var targetKHz = SetBandwidthUiForMode(mode, explicitBandwidthHz);
            _currentBandwidth = targetKHz * 1000.0;
            if (mode == DemodMode.CW) _cwBandwidthHz = _currentBandwidth;
            UpdateBandwidthLabel();
            Display.BandwidthHz = _currentBandwidth;
            _engine.SetMode(mode, _currentBandwidth);
        }

        UpdateSsbPassbandUi();
        UpdateCwUi();
        UpdateFmStereoUi();
        UpdateAmDetectorUi();
    }

    private double SetBandwidthUiForMode(DemodMode mode, double? explicitBandwidthHz)
    {
        var (minKHz, maxKHz, defaultKHz) = mode switch
        {
            DemodMode.WFM => (100.0, 250.0, 200.0),
            DemodMode.NFM => (5.0, 25.0, 12.5),
            DemodMode.AM => (4.0, 20.0, 10.0),
            DemodMode.CW => (CwPolicy.MinBandwidthHz / 1000.0, CwPolicy.MaxBandwidthHz / 1000.0, CwPolicy.DefaultBandwidthHz / 1000.0),
            _ => (1.0, 6.0, 2.4),
        };

        var targetKHz = explicitBandwidthHz.HasValue
            ? Math.Clamp(explicitBandwidthHz.Value / 1000.0, minKHz, maxKHz)
            : defaultKHz;

        _updatingBandwidthSlider = true;
        BandwidthSlider.Minimum = minKHz;
        BandwidthSlider.Maximum = maxKHz;
        BandwidthSlider.SmallChange = mode == DemodMode.CW ? 0.01 : 1.0;
        BandwidthSlider.LargeChange = mode == DemodMode.CW ? 0.1 : 10.0;
        BandwidthSlider.Value = targetKHz;
        _updatingBandwidthSlider = false;
        return targetKHz;
    }

    private void ApplyDetectedMode(DemodMode mode, double bandwidthHz)
    {
        _currentMode = mode;
        if (mode is DemodMode.USB or DemodMode.LSB)
        {
            var cuts = SsbPassbandPolicy.Normalize(_ssbLowCutHz, _ssbHighCutHz);
            _ssbLowCutHz = cuts.LowCutHz;
            _ssbHighCutHz = cuts.HighCutHz;
            _ssbOffsetHz = (_ssbLowCutHz + _ssbHighCutHz) * 0.5;
            _currentBandwidth = _ssbHighCutHz - _ssbLowCutHz;
            UpdateBandwidthLabel();
            Display.BandwidthHz = _currentBandwidth;
            _engine.SetSsbPassband(_ssbLowCutHz, _ssbHighCutHz);
            _engine.SetMode(mode, _currentBandwidth);
        }
        else
        {
            var targetKHz = SetBandwidthUiForMode(mode, bandwidthHz);
            _currentBandwidth = targetKHz * 1000.0;
            if (mode == DemodMode.CW) _cwBandwidthHz = _currentBandwidth;
            UpdateBandwidthLabel();
            Display.BandwidthHz = _currentBandwidth;
        }

        _initializing = true;
        SetModeRadio(mode);
        _initializing = false;

        UpdateSsbPassbandUi();
        UpdateCwUi();
        UpdateFmStereoUi();
        UpdateAmDetectorUi();
        ShowToast($"Auto mode: {mode} · {BandwidthValue.Text}");
    }

    private void BandwidthSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingBandwidthSlider || _autoModeEnabled) return;
        StopScan(found: false);
        _currentBandwidth = BandwidthSlider.Value * 1000.0;
        if (_currentMode == DemodMode.CW) _cwBandwidthHz = _currentBandwidth;
        UpdateBandwidthLabel();
        Display.BandwidthHz = _currentBandwidth;
        _engine.SetMode(_currentMode, _currentBandwidth);
        UpdateFmIfBandwidthUi();
        UpdateCwUi();
    }

    private void UpdateAutoModeUi()
    {
        _updatingAutoMode = true;
        AutoModeSwitch.IsChecked = _autoModeEnabled;
        AutoModeHint.Text = _autoModeEnabled ? "Detecting waveform automatically" : "Detect waveform automatically";
        var manual = !_autoModeEnabled;
        ModeWfm.IsEnabled = manual;
        ModeNfm.IsEnabled = manual;
        ModeAm.IsEnabled = manual;
        ModeUsb.IsEnabled = manual;
        ModeLsb.IsEnabled = manual;
        ModeCw.IsEnabled = manual;
        BandwidthSlider.IsEnabled = manual;
        FmIfBandwidthCombo.IsEnabled = manual;
        _updatingAutoMode = false;
    }

    private void AutoModeSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing || _updatingAutoMode) return;
        _autoModeEnabled = AutoModeSwitch.IsChecked == true;
        if (_running)
        {
            _engine.SetAutoMode(_autoModeEnabled);
        }

        UpdateAutoModeUi();
        ShowToast(_autoModeEnabled ? "Auto mode enabled — detecting waveform" : "Auto mode disabled — manual mode");
    }

    private void UpdateSsbPassbandUi()
    {
        var isSsb = _currentMode is DemodMode.USB or DemodMode.LSB;
        BandwidthPanel.Visibility = isSsb ? Visibility.Collapsed : Visibility.Visible;
        SsbPassbandPanel.Visibility = isSsb ? Visibility.Visible : Visibility.Collapsed;
        if (!isSsb) return;

        var normalized = SsbPassbandPolicy.Normalize(_ssbLowCutHz, _ssbHighCutHz);
        var changed = Math.Abs(normalized.LowCutHz - _ssbLowCutHz) > 0.01 ||
                      Math.Abs(normalized.HighCutHz - _ssbHighCutHz) > 0.01;
        _ssbLowCutHz = normalized.LowCutHz;
        _ssbHighCutHz = normalized.HighCutHz;
        _ssbOffsetHz = (_ssbLowCutHz + _ssbHighCutHz) * 0.5;

        _updatingSsbPassband = true;
        SsbLowCutSlider.Value = _ssbLowCutHz;
        SsbHighCutSlider.Value = _ssbHighCutHz;
        _updatingSsbPassband = false;
        UpdateSsbPassbandLabels();
        if (changed && _running)
        {
            _engine.SetSsbPassband(_ssbLowCutHz, _ssbHighCutHz);
        }
    }

    private void UpdateSsbPassbandLabels()
    {
        SsbLowCutValue.Text = FormatBandwidth(_ssbLowCutHz);
        SsbHighCutValue.Text = FormatBandwidth(_ssbHighCutHz);
        SsbPassbandValue.Text = $"{_ssbLowCutHz:0}-{_ssbHighCutHz:0} Hz";
    }

    private void ApplySsbPassband(double lowCutHz, double highCutHz)
    {
        var normalized = SsbPassbandPolicy.Normalize(lowCutHz, highCutHz);
        _ssbLowCutHz = normalized.LowCutHz;
        _ssbHighCutHz = normalized.HighCutHz;
        _ssbOffsetHz = (_ssbLowCutHz + _ssbHighCutHz) * 0.5;
        _currentBandwidth = _ssbHighCutHz - _ssbLowCutHz;

        _updatingSsbPassband = true;
        SsbLowCutSlider.Value = _ssbLowCutHz;
        SsbHighCutSlider.Value = _ssbHighCutHz;
        _updatingSsbPassband = false;
        UpdateSsbPassbandLabels();
        UpdateBandwidthLabel();
        Display.BandwidthHz = _currentBandwidth;
        if (_running)
        {
            _engine.SetSsbPassband(_ssbLowCutHz, _ssbHighCutHz);
        }
    }

    private void SsbLowCutSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingSsbPassband) return;
        var low = Math.Clamp(SsbLowCutSlider.Value, SsbPassbandPolicy.MinLowCutHz, SsbPassbandPolicy.MaxLowCutHz);
        var high = Math.Max(_ssbHighCutHz, low + SsbPassbandPolicy.MinWidthHz);
        ApplySsbPassband(low, high);
    }

    private void SsbHighCutSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingSsbPassband) return;
        var high = Math.Clamp(SsbHighCutSlider.Value, SsbPassbandPolicy.MinHighCutHz, SsbPassbandPolicy.MaxHighCutHz);
        var low = Math.Clamp(Math.Min(_ssbLowCutHz, high - SsbPassbandPolicy.MinWidthHz),
            SsbPassbandPolicy.MinLowCutHz, SsbPassbandPolicy.MaxLowCutHz);
        ApplySsbPassband(low, high);
    }

    private void AutoTuneButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMode is not (DemodMode.USB or DemodMode.LSB)) return;
        if (!_running)
        {
            ShowToast("Start the receiver before auto-tuning SSB.", error: true);
            return;
        }

        if (_engine.TryAutoTuneSsbPassband(out var lowCutHz, out var highCutHz))
        {
            ApplySsbPassband(lowCutHz, highCutHz);
            ShowToast($"SSB passband auto-tuned to {_ssbLowCutHz:0}-{_ssbHighCutHz:0} Hz");
        }
        else
        {
            ShowToast("No SSB signal found to auto-tune.", error: true);
        }
    }

    private void UpdateFmIfBandwidthUi()
    {
        var isFm = _currentMode is DemodMode.WFM or DemodMode.NFM;
        FmIfBandwidthPanel.Visibility = isFm ? Visibility.Visible : Visibility.Collapsed;
        if (!isFm)
        {
            _lastFmIfMode = _currentMode;
            return;
        }

        _updatingFmIfBandwidth = true;
        if (_lastFmIfMode != _currentMode || FmIfBandwidthCombo.Items.Count == 0)
        {
            _lastFmIfMode = _currentMode;
            FmIfBandwidthCombo.Items.Clear();
            foreach (var preset in FmIfBandwidthPolicy.PresetsFor(_currentMode))
            {
                FmIfBandwidthCombo.Items.Add(new ComboBoxItem
                {
                    Content = FmIfBandwidthPolicy.FormatPreset(preset),
                    Tag = preset.ToString("0.###", CultureInfo.InvariantCulture),
                });
            }

            FmIfBandwidthCombo.Items.Add(new ComboBoxItem { Content = "Custom", Tag = "custom" });
        }

        ComboBoxItem? selected = null;
        ComboBoxItem? custom = null;
        foreach (var entry in FmIfBandwidthCombo.Items)
        {
            if (entry is not ComboBoxItem item) continue;
            if (item.Tag is not string tag) continue;
            if (tag == "custom")
            {
                custom = item;
                continue;
            }

            if (double.TryParse(tag, NumberStyles.Float, CultureInfo.InvariantCulture, out var presetHz) &&
                Math.Abs(presetHz - _currentBandwidth) < 1.0)
            {
                selected = item;
            }
        }

        FmIfBandwidthCombo.SelectedItem = selected ?? custom;
        _updatingFmIfBandwidth = false;
    }

    private void FmIfBandwidthCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingFmIfBandwidth || _autoModeEnabled) return;
        if (_currentMode is not (DemodMode.WFM or DemodMode.NFM)) return;
        if (FmIfBandwidthCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        if (tag == "custom") return;
        if (!double.TryParse(tag, NumberStyles.Float, CultureInfo.InvariantCulture, out var bandwidthHz)) return;

        _currentBandwidth = bandwidthHz;
        _updatingBandwidthSlider = true;
        BandwidthSlider.Value = Math.Clamp(bandwidthHz / 1000.0, BandwidthSlider.Minimum, BandwidthSlider.Maximum);
        _updatingBandwidthSlider = false;
        UpdateBandwidthLabel();
        Display.BandwidthHz = _currentBandwidth;
        _engine.SetMode(_currentMode, _currentBandwidth);
        UpdateFmStereoUi();
        ShowToast($"{_currentMode} IF bandwidth: {FmIfBandwidthPolicy.FormatPreset(bandwidthHz)}");
    }

    private void UpdateFmNrUi()
    {
        var isFm = _currentMode is DemodMode.WFM or DemodMode.NFM;
        FmNrPanel.Visibility = isFm ? Visibility.Visible : Visibility.Collapsed;
        if (!isFm) return;

        _updatingFmNr = true;
        FmNrSlider.Value = Math.Clamp(_fmNoiseReductionPercent, FmNrSlider.Minimum, FmNrSlider.Maximum);
        _updatingFmNr = false;
        UpdateFmNrLabel();
    }

    private void UpdateFmNrLabel()
    {
        FmNrValue.Text = _fmNoiseReductionPercent <= 0.5
            ? "Off"
            : _fmNoiseReductionPercent.ToString("0", CultureInfo.InvariantCulture) + "%";
    }

    private void FmNrSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingFmNr) return;
        _fmNoiseReductionPercent = FmNoiseReductionPolicy.NormalizePercent(FmNrSlider.Value);
        UpdateFmNrLabel();
        if (_running)
        {
            _engine.SetFmNoiseReduction(_fmNoiseReductionPercent);
        }
    }

    private void CwPitchSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingCw) return;
        _cwPitchHz = CwPolicy.NormalizePitchHz(CwPitchSlider.Value);
        UpdateCwPitchLabel();
        ApplyCwSettings();
        UpdateCwDecoderWindowSettings();
    }

    private void UpdateCwPitchLabel()
    {
        CwPitchValue.Text = _cwPitchHz.ToString("0", CultureInfo.InvariantCulture) + " Hz";
    }

    private void CwDecoderButton_Click(object sender, RoutedEventArgs e)
    {
        _cwDecoderUserHidden = false;
        var window = EnsureCwDecoderWindow();
        UpdateCwDecoderWindowSettings();
        window.ShowWindow(activate: true);
    }

    private void ApplyCwSettings()
    {
        if (_running)
        {
            _engine.SetCwSettings(_cwPitchHz, _cwWpm, _cwThresholdPercent, _cwDecoderEnabled);
        }
    }

    private void UpdateCwUi()
    {
        var isCw = _currentMode == DemodMode.CW;
        var decoderAvailable = _currentMode is DemodMode.CW or DemodMode.NFM;
        CwPitchPanel.Visibility = isCw ? Visibility.Visible : Visibility.Collapsed;
        CwDecoderButton.Visibility = decoderAvailable ? Visibility.Visible : Visibility.Collapsed;
        _updatingCw = true;
        CwPitchSlider.Value = Math.Clamp(_cwPitchHz, CwPitchSlider.Minimum, CwPitchSlider.Maximum);
        _updatingCw = false;
        UpdateCwPitchLabel();
        UpdateCwDecoderWindowSettings();
        UpdateCwDecoderWindowVisibility();
    }

    private void UpdateCwDecoderWindowSettings()
    {
        if (_cwDecoderWindow == null) return;
        _cwDecoderWindow.UpdateSettings(
            _cwPitchHz,
            _cwBandwidthHz,
            _cwWpm,
            _cwThresholdPercent,
            _cwDecoderEnabled,
            _currentMode == DemodMode.CW);
    }

    private void UpdateCwDecoderWindowVisibility()
    {
        if (_shuttingDown) return;
        if (_currentMode != _lastCwAutoMode)
        {
            _lastCwAutoMode = _currentMode;
            _cwDecoderUserHidden = false;
        }

        var allowed = _currentMode is DemodMode.CW or DemodMode.NFM;
        var mainVisible = IsVisible && !_miniMode && !_fullScreen && WindowState != WindowState.Minimized;
        if (!allowed || !mainVisible || _cwDecoderUserHidden)
        {
            if (_cwDecoderWindow?.IsVisible == true)
            {
                _cwDecoderWindow.Hide();
            }

            return;
        }

        var window = EnsureCwDecoderWindow();
        window.Topmost = Topmost;
        UpdateCwDecoderWindowSettings();
        if (!window.IsVisible)
        {
            window.ShowWindow(activate: false);
        }
    }

    private CwDecoderWindow EnsureCwDecoderWindow()
    {
        if (_cwDecoderWindow != null) return _cwDecoderWindow;
        var window = new CwDecoderWindow(Icon)
        {
            Owner = this,
            Topmost = Topmost,
        };
        window.PitchChanged += (_, value) => CwPitchChangedFromWindow(value);
        window.BandwidthChanged += (_, value) => CwBandwidthChangedFromWindow(value);
        window.WpmChanged += (_, value) => CwWpmChangedFromWindow(value);
        window.ThresholdChanged += (_, value) => CwThresholdChangedFromWindow(value);
        window.DecoderEnabledChanged += (_, value) => CwDecoderEnabledChangedFromWindow(value);
        window.ClearRequested += (_, _) => CwClearRequestedFromWindow();
        window.HiddenByUser += (_, _) => _cwDecoderUserHidden = true;
        _cwDecoderWindow = window;
        UpdateCwDecoderWindowSettings();
        return window;
    }

    private void CwPitchChangedFromWindow(double pitchHz)
    {
        _cwPitchHz = CwPolicy.NormalizePitchHz(pitchHz);
        _updatingCw = true;
        CwPitchSlider.Value = Math.Clamp(_cwPitchHz, CwPitchSlider.Minimum, CwPitchSlider.Maximum);
        _updatingCw = false;
        UpdateCwPitchLabel();
        ApplyCwSettings();
        UpdateCwDecoderWindowSettings();
    }

    private void CwBandwidthChangedFromWindow(double bandwidthHz)
    {
        if (_currentMode != DemodMode.CW) return;
        var targetKHz = Math.Clamp(bandwidthHz / 1000.0, BandwidthSlider.Minimum, BandwidthSlider.Maximum);
        _currentBandwidth = targetKHz * 1000.0;
        _cwBandwidthHz = _currentBandwidth;
        _updatingBandwidthSlider = true;
        BandwidthSlider.Value = targetKHz;
        _updatingBandwidthSlider = false;
        UpdateBandwidthLabel();
        Display.BandwidthHz = _currentBandwidth;
        _engine.SetMode(_currentMode, _currentBandwidth);
        UpdateCwDecoderWindowSettings();
    }

    private void CwWpmChangedFromWindow(double wpm)
    {
        _cwWpm = CwPolicy.NormalizeWpm(wpm);
        ApplyCwSettings();
        UpdateCwDecoderWindowSettings();
    }

    private void CwThresholdChangedFromWindow(double thresholdPercent)
    {
        _cwThresholdPercent = CwPolicy.NormalizeThresholdPercent(thresholdPercent);
        ApplyCwSettings();
        UpdateCwDecoderWindowSettings();
    }

    private void CwDecoderEnabledChangedFromWindow(bool enabled)
    {
        _cwDecoderEnabled = enabled;
        ApplyCwSettings();
        UpdateCwDecoderWindowSettings();
    }

    private void CwClearRequestedFromWindow()
    {
        _engine.ClearCwDecodedText();
        _cwDecoderWindow?.ClearDecodedText();
        _cwDecoderWindow?.UpdateDecoded(string.Empty, false, false, 0, _cwDecoderEnabled);
    }

    private void CloseCwDecoderWindowForShutdown()
    {
        _cwDecoderWindow?.CloseForShutdown();
        _cwDecoderWindow = null;
    }

    private void UpdateFmStereoUi()
    {
        var applicable = _currentMode == DemodMode.WFM && SdrEngine.IsBroadcastBand(_currentVfo);
        _updatingFmStereo = true;
        FmStereoSwitch.IsEnabled = applicable;
        FmStereoSwitch.IsChecked = applicable ? _fmStereoEnabled : true;
        FmStereoLabel.Opacity = applicable ? 1.0 : 0.45;
        FmStereoHint.Opacity = applicable ? 1.0 : 0.45;
        FmStereoHint.Text = applicable
            ? (_fmStereoEnabled ? "Stereo decoding enabled" : "Mono decoding selected")
            : "WFM · 87.5–108 MHz only";
        FmStereoSwitch.ToolTip = applicable
            ? "Toggle stereo or mono decoding for the FM broadcast band"
            : "Available only for WFM in the 87.5–108 MHz broadcast band";
        FmStereoSettingsPanel.IsEnabled = applicable;
        FmStereoSettingsPanel.Opacity = applicable ? 1.0 : 0.45;
        FmPilotThresholdSlider.Value = Math.Clamp(_fmPilotLockThresholdPercent, FmPilotThresholdSlider.Minimum, FmPilotThresholdSlider.Maximum);
        FmStereoBlendSlider.Value = Math.Clamp(_fmStereoBlendPercent, FmStereoBlendSlider.Minimum, FmStereoBlendSlider.Maximum);
        FmPilotThresholdValue.Text = _fmPilotLockThresholdPercent.ToString("0.0#", CultureInfo.InvariantCulture) + "%";
        FmStereoBlendValue.Text = _fmStereoBlendPercent.ToString("0", CultureInfo.InvariantCulture) + "%";
        RdsPanel.Visibility = applicable ? Visibility.Visible : Visibility.Collapsed;
        var deEmphasisApplicable = _currentMode == DemodMode.WFM;
        DeEmphasisCombo.IsEnabled = deEmphasisApplicable;
        DeEmphasisLabel.Opacity = deEmphasisApplicable ? 1.0 : 0.45;
        DeEmphasisCombo.ToolTip = deEmphasisApplicable
            ? "FM de-emphasis: 50 us, 75 us, or Off"
            : "Available only for WFM";
        _updatingFmStereo = false;
        UpdateFmIfBandwidthUi();
        UpdateFmNrUi();
    }

    private void UpdateAgcSettingsLabels()
    {
        AgcTargetValue.Text = _agcTargetLevelPercent.ToString("0.#", CultureInfo.InvariantCulture) + "%";
        AgcAttackValue.Text = _agcAttackMs.ToString("0.#", CultureInfo.InvariantCulture) + " ms";
        AgcReleaseValue.Text = _agcReleaseMs.ToString("0.#", CultureInfo.InvariantCulture) + " ms";
        AgcDecayValue.Text = _agcDecayMs.ToString("0.#", CultureInfo.InvariantCulture) + " ms";
    }

    private void UpdateAgcSettingsUi()
    {
        _updatingAgcSettings = true;
        AgcTargetSlider.Value = Math.Clamp(_agcTargetLevelPercent, AgcTargetSlider.Minimum, AgcTargetSlider.Maximum);
        AgcAttackSlider.Value = Math.Clamp(_agcAttackMs, AgcAttackSlider.Minimum, AgcAttackSlider.Maximum);
        AgcReleaseSlider.Value = Math.Clamp(_agcReleaseMs, AgcReleaseSlider.Minimum, AgcReleaseSlider.Maximum);
        AgcDecaySlider.Value = Math.Clamp(_agcDecayMs, AgcDecaySlider.Minimum, AgcDecaySlider.Maximum);
        UpdateAgcSettingsLabels();
        _updatingAgcSettings = false;
    }

    private void UpdateRdsUi()
    {
        var state = _rdsState;
        RdsStatusText.Text = state.Synced ? "Synced" : "No RDS";
        RdsStationText.Text = state.Synced && state.ProgramService.Length > 0 ? state.ProgramService : "—";
        RdsStationText.ToolTip = state.Synced ? $"PI 0x{state.PiCode:X4}" : null;
        RdsPtyText.Text = state.Synced && state.ProgramTypeName.Length > 0 ? $"{state.ProgramTypeName} ({state.ProgramType})" : "—";
        RdsClockText.Text = state.Clock.HasValue ? state.Clock.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "—";
        RdsClockText.ToolTip = state.Clock.HasValue ? $"RDS local time (UTC{state.Clock.Value.ToString("zzz", CultureInfo.InvariantCulture)})" : null;
        RdsRadioTextText.Text = state.Synced && state.RadioText.Length > 0 ? state.RadioText : "—";
    }

    private void FmPilotThresholdSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingFmStereo) return;
        _fmPilotLockThresholdPercent = FmStereoPolicy.NormalizePilotLockThresholdPercent(FmPilotThresholdSlider.Value);
        FmPilotThresholdValue.Text = _fmPilotLockThresholdPercent.ToString("0.0#", CultureInfo.InvariantCulture) + "%";
        if (_running) _engine.SetFmStereoSettings(_fmPilotLockThresholdPercent, _fmStereoBlendPercent);
    }

    private void FmStereoBlendSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingFmStereo) return;
        _fmStereoBlendPercent = FmStereoPolicy.NormalizeStereoBlendPercent(FmStereoBlendSlider.Value);
        FmStereoBlendValue.Text = _fmStereoBlendPercent.ToString("0", CultureInfo.InvariantCulture) + "%";
        if (_running) _engine.SetFmStereoSettings(_fmPilotLockThresholdPercent, _fmStereoBlendPercent);
    }

    private void AgcSettingsSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingAgcSettings) return;
        _agcTargetLevelPercent = AgcPolicy.NormalizeTargetPercent(AgcTargetSlider.Value);
        _agcAttackMs = AgcPolicy.NormalizeAttackMs(AgcAttackSlider.Value);
        _agcReleaseMs = AgcPolicy.NormalizeReleaseMs(AgcReleaseSlider.Value);
        _agcDecayMs = AgcPolicy.NormalizeDecayMs(AgcDecaySlider.Value);
        UpdateAgcSettingsLabels();
        if (_running) _engine.SetAgcSettings(_agcTargetLevelPercent, _agcAttackMs, _agcReleaseMs, _agcDecayMs);
    }

    private void DeEmphasisCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (DeEmphasisCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        _fmDeEmphasis = tag switch
        {
            "75" => FmDeEmphasisMode.Us75,
            "off" => FmDeEmphasisMode.Off,
            _ => FmDeEmphasisMode.Us50,
        };
        if (_running) _engine.SetFmDeEmphasis(_fmDeEmphasis);
        ShowToast(_fmDeEmphasis switch
        {
            FmDeEmphasisMode.Us75 => "FM de-emphasis: 75 us",
            FmDeEmphasisMode.Off => "FM de-emphasis: Off",
            _ => "FM de-emphasis: 50 us",
        });
    }

    private void FmStereoSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing || _updatingFmStereo) return;
        if (_currentMode != DemodMode.WFM || !SdrEngine.IsBroadcastBand(_currentVfo))
        {
            UpdateFmStereoUi();
            return;
        }

        _fmStereoEnabled = FmStereoSwitch.IsChecked == true;
        if (_running)
        {
            _engine.SetFmStereo(_fmStereoEnabled);
        }

        UpdateFmStereoUi();
        ShowToast(_fmStereoEnabled ? "FM stereo decoding enabled" : "FM mono decoding selected");
    }

    private void UpdateBandwidthLabel()
    {
        BandwidthValue.Text = FormatBandwidth(_currentBandwidth);
        UpdateMiniView();
    }

    private void SquelchSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _squelch = SquelchSlider.Value;
        UpdateSquelchLabel();
        _engine.SetSquelch(_squelch);
    }

    private void UpdateSquelchLabel()
    {
        SquelchValue.Text = _squelchMode switch
        {
            SquelchMode.Off => "OFF",
            SquelchMode.Ctcss => $"CTCSS {ToneSquelchPolicy.FormatCtcss(_ctcssToneHz)}",
            SquelchMode.Dcs => $"DCS {ToneSquelchPolicy.FormatDcs(_dcsCode)}",
            _ => _squelch <= -99.5 ? "OFF" : $"{_squelch:0} dBFS",
        };
    }

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _volume = VolumeSlider.Value / 100.0;
        UpdateVolumeLabel();
        _engine.SetVolume(_volume);
    }

    private void UpdateVolumeLabel()
    {
        VolumeValue.Text = $"{(int)Math.Round(VolumeSlider.Value)}%";
    }

    private void SignalScaleCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (SignalScaleCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        _signalScaleDbm = string.Equals(tag, "dbm", StringComparison.OrdinalIgnoreCase);
        _signalScaleSPoints = !_signalScaleDbm && string.Equals(tag, "spoints", StringComparison.OrdinalIgnoreCase);
        UpdateSignalScaleUi();
        UpdateSignalDisplay(_lastSignalDbfs);
    }

    private string FormatSignalValue(double adjustedDbfs)
    {
        if (_signalScaleDbm) return SignalScale.FormatDbm(adjustedDbfs, _signalDbmOffsetDb);
        if (_signalScaleSPoints) return SignalScale.FormatSPoints(adjustedDbfs, GetEffectiveS9ReferenceDbfs());
        return SignalScale.FormatDbfs(adjustedDbfs);
    }

    private void UpdateSignalOffsetLabels()
    {
        if (SignalDbmOffsetValue != null) SignalDbmOffsetValue.Text = SignalScale.FormatSignedOffsetDb(_signalDbmOffsetDb);
        if (AntennaOffsetValue != null) AntennaOffsetValue.Text = SignalScale.FormatSignedOffsetDb(_antennaOffsetDb);
    }

    private void SignalDbmOffsetSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _signalDbmOffsetDb = SignalScale.NormalizeDbmOffset(SignalDbmOffsetSlider.Value);
        UpdateSignalOffsetLabels();
        UpdateSignalScaleHint();
        UpdateSignalDisplay(_lastSignalDbfs);
    }

    private void AntennaOffsetSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _antennaOffsetDb = SignalScale.NormalizeAntennaOffset(AntennaOffsetSlider.Value);
        UpdateSignalOffsetLabels();
        UpdateSignalDisplay(_lastSignalDbfs);
    }

    private void UpdateSignalScaleUi()
    {
        var s9 = GetEffectiveS9ReferenceDbfs();
        SignalMeter.SetScale(_signalScaleSPoints ? SignalMeterScale.SPoints : SignalMeterScale.Dbfs);
        SignalMeter.SetS9Reference(s9);
        Display.SetSignalScale(_signalScaleSPoints);
        UpdateSignalScaleHint();
        UpdateS9CalibrationSummary();
    }

    private void UpdateSignalScaleHint()
    {
        if (SignalScaleHint == null) return;
        var s9 = GetEffectiveS9ReferenceDbfs();
        var text = _signalScaleDbm
            ? string.Create(CultureInfo.InvariantCulture, $"dBm = dBFS {SignalScale.FormatSignedOffsetDb(_signalDbmOffsetDb)}")
            : _signalScaleSPoints
                ? string.Create(CultureInfo.InvariantCulture, $"S9 = {s9:0.0} dBFS · 3 dB per S-unit · up to S9+60")
                : "Meter: -100 to 0 dBFS";
        if (!string.Equals(SignalScaleHint.Text, text, StringComparison.Ordinal)) SignalScaleHint.Text = text;
    }

    private void SignalSensitivitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _signalMeterOffsetDb = Math.Round(SignalSensitivitySlider.Value);
        UpdateSignalSensitivityLabel();
        UpdateSignalDisplay(_lastSignalDbfs);
    }

    private void UpdateSignalSensitivityLabel()
    {
        SignalSensitivityValue.Text = FormatSignedDb(SignalSensitivitySlider.Value);
    }

    private void DtmfClearButton_Click(object sender, RoutedEventArgs e)
    {
        _engine.ClearDtmf();
        UpdateDtmfDisplay(string.Empty);
        ShowToast("DTMF digits cleared");
    }

    private void UpdateDtmfDisplay(string digits)
    {
        var normalized = digits ?? string.Empty;
        if (string.Equals(normalized, _lastDtmfDigits, StringComparison.Ordinal)) return;
        _lastDtmfDigits = normalized;
        if (DtmfDigitsText != null) DtmfDigitsText.Text = normalized.Length == 0 ? "—" : normalized;
    }

    private void UpdateSignalDisplay(double dbfs)
    {
        _lastSignalDbfs = dbfs;
        var adjusted = dbfs + GetEffectiveSignalOffsetDb();
        var s9 = GetEffectiveS9ReferenceDbfs();
        SignalMeter.SetS9Reference(s9);
        SignalMeter.SetDbfs(adjusted);
        SignalValue.Text = FormatSignalValue(adjusted);
        UpdateSignalScaleHint();
        UpdateGainCalibrationSummary();
        UpdateS9CalibrationSummary();
        UpdateMiniView();
        LogSignalHistoryIfDue(dbfs);
    }

    private BandPreset? GetActiveCalibrationBand() => FindBandPreset(_currentVfo);

    private BandPreset? FindBandPreset(double frequencyHz)
    {
        if (IsInBand(frequencyHz, _currentBand)) return _currentBand;
        foreach (var band in _bandPresets)
        {
            if (IsInBand(frequencyHz, band)) return band;
        }

        return null;
    }

    private static bool IsInBand(double frequencyHz, BandPreset band) =>
        frequencyHz >= band.StartHz && frequencyHz <= band.EndHz;

    private double GetFrequencyCalibrationOffset(double frequencyHz)
    {
        var band = FindBandPreset(frequencyHz);
        return band == null ? 0.0 : FrequencyCalibrationStore.GetOffset(_frequencyCalibration, band.Name);
    }

    private double HardwareToCalibratedFrequency(double hardwareHz)
    {
        if (_iqPlaybackActive) return hardwareHz;
        var calibrated = hardwareHz;
        for (var i = 0; i < 2; i++)
        {
            calibrated = hardwareHz + GetFrequencyCalibrationOffset(calibrated);
        }

        return calibrated;
    }

    private double CalibratedToHardwareFrequency(double calibratedHz)
    {
        if (_iqPlaybackActive) return calibratedHz;
        return calibratedHz - GetFrequencyCalibrationOffset(calibratedHz);
    }

    private void UpdateFrequencyCalibrationSummary()
    {
        if (FrequencyCalibrationSummary == null) return;
        var band = FindBandPreset(_currentVfo);
        var offset = band == null ? 0.0 : FrequencyCalibrationStore.GetOffset(_frequencyCalibration, band.Name);
        string text;
        if (band != null)
        {
            text = $"Frequency calibration: {FrequencyCalibrationStore.FormatOffsetHz(offset)} on {band.Name}";
        }
        else
        {
            text = _frequencyCalibration.Count == 0
                ? "Frequency calibration: flat (outside band presets)"
                : $"Frequency calibration: {_frequencyCalibration.Count} band(s) corrected (outside band presets)";
        }

        if (string.Equals(_frequencyCalibrationSummary, text, StringComparison.Ordinal)) return;
        _frequencyCalibrationSummary = text;
        FrequencyCalibrationSummary.Text = text;
    }

    private void GpuRenderingSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _gpuRenderingEnabled = GpuRenderingSwitch.IsChecked == true;
        ApplyGpuRendering(logChange: true);
        SaveSettings();
    }

    private void ApplyGpuRendering(bool logChange)
    {
        var activeGpu = App.AppliedGpuRenderingEnabled && (RenderCapability.Tier >> 16) > 0;
        Display.SetGpuRenderingEnabled(activeGpu);
        UpdateGpuRenderingUi();
        if (logChange)
        {
            var tier = RenderCapability.Tier >> 16;
            var pending = GpuRenderingPolicy.IsRestartRequired(_gpuRenderingEnabled, App.AppliedGpuRenderingEnabled);
            AppLog.Info($"GPU rendering configured {(_gpuRenderingEnabled ? "on" : "off")}: processRenderMode={RenderOptions.ProcessRenderMode}, renderTier={tier}, restartRequired={pending}");
        }
    }

    private void UpdateGpuRenderingUi()
    {
        if (GpuRenderingSwitch == null || GpuRenderingHint == null) return;
        var tier = RenderCapability.Tier >> 16;
        var applied = App.AppliedGpuRenderingEnabled;
        var pending = GpuRenderingPolicy.IsRestartRequired(_gpuRenderingEnabled, applied);
        if (GpuRenderingValue != null) GpuRenderingValue.Text = _gpuRenderingEnabled ? "On" : "Off";
        GpuRenderingHint.Text = pending
            ? GpuRenderingPolicy.FormatPendingHint(_gpuRenderingEnabled, applied)
            : GpuRenderingPolicy.FormatHint(_gpuRenderingEnabled, tier);
        GpuRenderingSwitch.ToolTip = GpuRenderingPolicy.FormatSummary(_gpuRenderingEnabled, tier);
        if (GpuRenderingRestartButton != null)
        {
            GpuRenderingRestartButton.Visibility = pending ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void RestartForGpuButton_Click(object sender, RoutedEventArgs e)
    {
        if (!GpuRenderingPolicy.IsRestartRequired(_gpuRenderingEnabled, App.AppliedGpuRenderingEnabled)) return;
        SaveSettings();
        if (Application.Current is App app) app.RestartRequested = true;
        SuppressExitConfirmation = true;
        Close();
    }

    private static int PriorityToIndex(DspThreadPriority priority) =>
        ThreadTuningPolicy.NormalizePriority(priority) switch
        {
            DspThreadPriority.Lowest => 0,
            DspThreadPriority.BelowNormal => 1,
            DspThreadPriority.AboveNormal => 3,
            DspThreadPriority.Highest => 4,
            _ => 2,
        };

    private void PopulateDspThreadCoreCombo()
    {
        if (DspThreadCoreCombo == null) return;
        var count = Math.Clamp(Environment.ProcessorCount, 1, ThreadTuningPolicy.MaxSupportedCores);
        DspThreadCoreCombo.Items.Clear();
        DspThreadCoreCombo.Items.Add("Auto (any core)");
        for (var i = 0; i < count; i++) DspThreadCoreCombo.Items.Add($"Core {i}");
        DspThreadCoreCombo.SelectedIndex = _dspThreadAffinityCore >= 0 && _dspThreadAffinityCore < count ? _dspThreadAffinityCore + 1 : 0;
    }

    private void UpdateDspThreadUi()
    {
        if (DspThreadSummary == null || DspThreadHint == null) return;
        var summary = ThreadTuningPolicy.FormatSummary(_dspThreadPriority, _dspThreadAffinityCore);
        DspThreadSummary.Text = summary;
        DspThreadHint.Text = $"DSP thread: {summary} · {Math.Clamp(Environment.ProcessorCount, 1, ThreadTuningPolicy.MaxSupportedCores)} logical cores · applies on next Start Receiver";
    }

    private void DspThreadPriorityCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (DspThreadPriorityCombo.SelectedItem is not ComboBoxItem { Tag: string tag } ||
            !Enum.TryParse<DspThreadPriority>(tag, true, out var priority)) return;
        _dspThreadPriority = ThreadTuningPolicy.NormalizePriority(priority);
        UpdateDspThreadUi();
        SaveSettings();
    }

    private void DspThreadCoreCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var index = DspThreadCoreCombo.SelectedIndex;
        _dspThreadAffinityCore = index <= 0 ? ThreadTuningPolicy.DefaultAffinityCore : ThreadTuningPolicy.NormalizeAffinityCore(index - 1);
        UpdateDspThreadUi();
        SaveSettings();
    }

    private void WatchdogSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _watchdogEnabled = WatchdogSwitch.IsChecked == true;
        UpdateWatchdogUi();
        SaveSettings();
    }

    private void WatchdogTimeoutSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _watchdogStallSeconds = StreamWatchdogPolicy.NormalizeStallSeconds((int)Math.Round(WatchdogTimeoutSlider.Value));
        UpdateWatchdogUi();
        SaveSettings();
    }

    private void UpdateWatchdogUi()
    {
        if (WatchdogSummary == null) return;
        WatchdogTimeoutSlider.IsEnabled = _watchdogEnabled;
        if (WatchdogTimeoutValue != null) WatchdogTimeoutValue.Text = $"{_watchdogStallSeconds} s";
        WatchdogSummary.Text = StreamWatchdogPolicy.FormatSummary(_watchdogEnabled, _watchdogStallSeconds, _watchdogRestartCount);
    }

    private void WatchdogTimer_Tick(object? sender, EventArgs e)
    {
        if (_shuttingDown || !_watchdogEnabled || !_running || _iqPlaybackActive || _watchdogRestartInProgress) return;
        var now = Environment.TickCount64;
        if (StreamWatchdogPolicy.IsRestartCooldownActive(_lastWatchdogRestartTickMs, now, _watchdogStallSeconds)) return;
        if (!_engine.IsStreamStalled(_watchdogStallSeconds)) return;
        _engine.GetStreamHealth(out var dataAgeSeconds, out var dspAgeSeconds);
        _watchdogRestartInProgress = true;
        _watchdogRestartCount++;
        UpdateWatchdogUi();
        try
        {
            AppLog.Warning(string.Create(CultureInfo.InvariantCulture,
                $"Watchdog: stream stalled (data age {dataAgeSeconds:0.0} s, DSP age {dspAgeSeconds:0.0} s); restarting receiver (restart #{_watchdogRestartCount})"));
            RestartReceiver();
            UpdateWatchdogUi();
            ShowToast("Receiver restarted by watchdog");
            AppLog.Info($"Watchdog: receiver restart #{_watchdogRestartCount} completed");
        }
        catch (Exception ex)
        {
            AppLog.Error("Watchdog: receiver restart failed", ex);
            ShowToast("Watchdog restart failed", error: true);
        }
        finally
        {
            _lastWatchdogRestartTickMs = Environment.TickCount64;
            _watchdogRestartInProgress = false;
        }
    }

    private void RecoveryTimer_Tick(object? sender, EventArgs e)
    {
        if (!_recoveryDirty) return;
        _recoveryDirty = false;
        WriteRecoveryCheckpoint();
    }

    private void WriteRecoveryCheckpoint()
    {
        if (_shuttingDown || _initializing) return;
        if (!string.IsNullOrEmpty(CommandLineRuntime.Options.ProfilePath)) return;
        try
        {
            CrashRecoveryStore.Save(CaptureSettings());
            AppLog.Debug("Crash recovery checkpoint saved");
        }
        catch (Exception ex)
        {
            AppLog.Warning("Crash recovery checkpoint failed", ex);
        }
    }

    private void FrequencyCalibrationButton_Click(object sender, RoutedEventArgs e)
    {
        var band = FindBandPreset(_currentVfo);
        var result = FrequencyCalibrationDialog.Show(this, _bandPresets, _frequencyCalibration, band?.Name);
        if (result == null) return;
        _frequencyCalibration = result;
        _frequencyCalibrationSummary = string.Empty;
        if (_running && !_iqPlaybackActive)
        {
            _engine.TuneTo(CalibratedToHardwareFrequency(_currentVfo));
            _currentCenter = _currentVfo;
            ClearSpectrumHistory();
            ApplyEffectivePpm();
        }

        UpdateFrequencyReadouts(_currentCenter, _currentVfo);
        UpdateSignalDisplay(_lastSignalDbfs);
        SaveSettings();
        ShowToast("Frequency calibration updated");
    }

    private double GetEffectiveSignalOffsetDb() =>
        _signalMeterOffsetDb + GetBandGainCorrectionDb() + _antennaOffsetDb;

    private double GetBandGainCorrectionDb()
    {
        var band = GetActiveCalibrationBand();
        return band == null ? 0.0 : GainCalibrationStore.GetCorrection(_gainCalibration, band.Name);
    }

    private double GetReceiverS9OffsetDb() =>
        S9CalibrationStore.GetOffset(_s9ReceiverOffsets, _activeReceiverProfileKey);

    private double GetBandS9OffsetDb()
    {
        var band = GetActiveCalibrationBand();
        return band == null ? 0.0 : S9CalibrationStore.GetOffset(_s9BandOffsets, band.Name);
    }

    private double GetEffectiveS9ReferenceDbfs()
    {
        var s9 = SignalScale.S9Dbfs + GetReceiverS9OffsetDb() + GetBandS9OffsetDb();
        return Math.Clamp(s9, -140.0, -10.0);
    }

    private void UpdateS9CalibrationSummary()
    {
        if (S9CalibrationSummary == null) return;
        var band = GetActiveCalibrationBand();
        var receiverOffset = GetReceiverS9OffsetDb();
        var bandOffset = band == null ? 0.0 : S9CalibrationStore.GetOffset(_s9BandOffsets, band.Name);
        var s9 = GetEffectiveS9ReferenceDbfs();
        var bandName = band?.Name ?? "outside band presets";
        var text = string.Create(CultureInfo.InvariantCulture,
            $"S9 ref: {s9:0.0} dBFS · receiver {FormatSignedDb(receiverOffset)} · {bandName} {FormatSignedDb(bandOffset)}");
        if (string.Equals(_s9CalibrationSummary, text, StringComparison.Ordinal)) return;
        _s9CalibrationSummary = text;
        S9CalibrationSummary.Text = text;
    }

    private void UpdateGainCalibrationSummary()
    {
        var band = GetActiveCalibrationBand();
        string text;
        if (band != null)
        {
            var correction = GainCalibrationStore.GetCorrection(_gainCalibration, band.Name);
            text = $"Calibration: {FormatSignedDb(correction)} on {band.Name}";
        }
        else
        {
            text = _gainCalibration.Count == 0
                ? "Calibration: flat (outside band presets)"
                : $"Calibration: {_gainCalibration.Count} band(s) corrected (outside band presets)";
        }

        if (string.Equals(_gainCalibrationSummary, text, StringComparison.Ordinal)) return;
        _gainCalibrationSummary = text;
        GainCalibrationSummary.Text = text;
    }

    private void GainCalibrationButton_Click(object sender, RoutedEventArgs e)
    {
        var band = GetActiveCalibrationBand();
        var result = GainCalibrationDialog.Show(this, _bandPresets, _gainCalibration, band?.Name);
        if (result == null) return;
        _gainCalibration = result;
        _gainCalibrationSummary = string.Empty;
        UpdateSignalDisplay(_lastSignalDbfs);
        SaveSettings();
        ShowToast("Gain calibration updated");
    }

    private void S9CalibrationButton_Click(object sender, RoutedEventArgs e)
    {
        var band = GetActiveCalibrationBand();
        var result = S9CalibrationDialog.Show(
            this,
            _activeReceiverProfileKey,
            _bandPresets,
            _s9ReceiverOffsets,
            _s9BandOffsets,
            band?.Name);
        if (result == null) return;
        _s9ReceiverOffsets = result.ReceiverOffsets;
        _s9BandOffsets = result.BandOffsets;
        _s9CalibrationSummary = string.Empty;
        UpdateSignalScaleUi();
        UpdateSignalDisplay(_lastSignalDbfs);
        SaveSettings();
        ShowToast("S-meter calibration updated");
    }

    private static string FormatSignedDb(double value)
    {
        if (Math.Abs(value) < 0.05) return "+0 dB";
        return value > 0 ? $"+{value:0.#} dB" : $"{value:0.#} dB";
    }

    private void DisplayAppearanceSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingAutoNoiseFloor) return;
        ApplyDisplayAppearance();
    }

    private void DisplayTraceSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingAutoNoiseFloor) return;
        ApplyDisplayAppearance();
    }

    private void WaterfallPaletteCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingWaterfallPalette) return;
        var tag = (WaterfallPaletteCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (string.Equals(tag, "Custom", StringComparison.OrdinalIgnoreCase))
        {
            EditWaterfallColorMap();
            return;
        }

        _waterfallCustomMap = string.Empty;
        ApplyDisplayAppearance();
    }

    private void TraceModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        ApplyDisplayAppearance();
    }

    private void GridStyleCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        ApplyDisplayAppearance();
    }

    private void ClearTracesButton_Click(object sender, RoutedEventArgs e)
    {
        Display.ClearTraces();
        ShowToast("Spectrum traces cleared");
    }

    private WaterfallPalettePreset GetSelectedWaterfallPalette()
    {
        var tag = (WaterfallPaletteCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        return tag switch
        {
            "Inferno" => WaterfallPalettePreset.Inferno,
            "Plasma" => WaterfallPalettePreset.Plasma,
            "Viridis" => WaterfallPalettePreset.Viridis,
            "Ocean" => WaterfallPalettePreset.Ocean,
            "Fire" => WaterfallPalettePreset.Fire,
            "Grayscale" => WaterfallPalettePreset.Grayscale,
            "Classic" => WaterfallPalettePreset.Classic,
            _ => WaterfallPalettePreset.Magma,
        };
    }

    private static int PaletteIndex(WaterfallPalettePreset preset) => preset switch
    {
        WaterfallPalettePreset.Inferno => 1,
        WaterfallPalettePreset.Plasma => 2,
        WaterfallPalettePreset.Viridis => 3,
        WaterfallPalettePreset.Ocean => 4,
        WaterfallPalettePreset.Fire => 5,
        WaterfallPalettePreset.Grayscale => 6,
        WaterfallPalettePreset.Classic => 7,
        _ => 0,
    };

    private SpectrumTraceMode GetSelectedTraceMode()
    {
        var tag = (TraceModeCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        return tag switch
        {
            "MaxHold" => SpectrumTraceMode.MaxHold,
            "Average" => SpectrumTraceMode.Average,
            "MinMaxHold" => SpectrumTraceMode.MinMaxHold,
            _ => SpectrumTraceMode.Live,
        };
    }

    private static int TraceModeIndex(SpectrumTraceMode mode) => mode switch
    {
        SpectrumTraceMode.MaxHold => 1,
        SpectrumTraceMode.Average => 2,
        SpectrumTraceMode.MinMaxHold => 3,
        _ => 0,
    };

    private SpectrumGridDensity GetSelectedGridDensity()
    {
        var tag = (GridDensityCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        return tag switch
        {
            "Sparse" => SpectrumGridDensity.Sparse,
            "Dense" => SpectrumGridDensity.Dense,
            _ => SpectrumGridDensity.Standard,
        };
    }

    private static int GridDensityIndex(SpectrumGridDensity density) => density switch
    {
        SpectrumGridDensity.Sparse => 0,
        SpectrumGridDensity.Dense => 2,
        _ => 1,
    };

    private SpectrumFrequencyUnit GetSelectedFrequencyUnit()
    {
        var tag = (FrequencyUnitCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        return tag switch
        {
            "MHz" => SpectrumFrequencyUnit.MHz,
            "kHz" => SpectrumFrequencyUnit.kHz,
            "Hz" => SpectrumFrequencyUnit.Hz,
            _ => SpectrumFrequencyUnit.Auto,
        };
    }

    private static int FrequencyUnitIndex(SpectrumFrequencyUnit unit) => unit switch
    {
        SpectrumFrequencyUnit.MHz => 1,
        SpectrumFrequencyUnit.kHz => 2,
        SpectrumFrequencyUnit.Hz => 3,
        _ => 0,
    };

    private SpectrumLabelFormat GetSelectedLabelFormat()
    {
        var tag = (LabelFormatCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        return tag switch
        {
            "Compact" => SpectrumLabelFormat.Compact,
            "Detailed" => SpectrumLabelFormat.Detailed,
            _ => SpectrumLabelFormat.Standard,
        };
    }

    private static int LabelFormatIndex(SpectrumLabelFormat format) => format switch
    {
        SpectrumLabelFormat.Compact => 1,
        SpectrumLabelFormat.Detailed => 2,
        _ => 0,
    };

    private void ApplyDisplayAppearance()
    {
        SpectrumHueValue.Text = $"{SpectrumHueSlider.Value:0}°";
        SpectrumContrastValue.Text = $"{SpectrumContrastSlider.Value:0.00}×";
        SpectrumBrightnessValue.Text = FormatSignedPercent(SpectrumBrightnessSlider.Value);
        SpectrumSensitivityValue.Text = $"{SpectrumSensitivitySlider.Value:0} dB";
        WaterfallHueValue.Text = $"{WaterfallHueSlider.Value:0}°";
        WaterfallContrastValue.Text = $"{WaterfallContrastSlider.Value:0.00}×";
        WaterfallBrightnessValue.Text = FormatSignedPercent(WaterfallBrightnessSlider.Value);
        WaterfallSensitivityValue.Text = $"{WaterfallSensitivitySlider.Value:0} dB";
        WaterfallGammaValue.Text = SpectrumDisplayPolicy.FormatGamma(WaterfallGammaSlider.Value);
        WaterfallSpeedValue.Text = SpectrumDisplayPolicy.FormatRowsPerSecond(WaterfallSpeedSlider.Value);
        WaterfallHistoryValue.Text = SpectrumDisplayPolicy.FormatHistoryRows((int)Math.Round(WaterfallHistorySlider.Value));
        PeakDecayValue.Text = SpectrumDisplayPolicy.FormatPeakDecay(PeakDecaySlider.Value);
        SpectrumSmoothingValue.Text = SpectrumDisplayPolicy.FormatSmoothing(SpectrumSmoothingSlider.Value);
        TraceThicknessValue.Text = SpectrumDisplayPolicy.FormatTraceThickness(TraceThicknessSlider.Value);

        Display.SetSpectrumAppearance(SpectrumHueSlider.Value, SpectrumContrastSlider.Value, SpectrumBrightnessSlider.Value);
        Display.SetSpectrumSensitivity(SpectrumSensitivitySlider.Value);
        Display.SetSpectrumSmoothing(SpectrumSmoothingSlider.Value);
        Display.SetTraceThickness(TraceThicknessSlider.Value);
        Display.SetGridStyle(GetSelectedGridDensity(), GetSelectedFrequencyUnit(), GetSelectedLabelFormat());
        Display.SetNoiseFloorLine(_noiseFloorLineEnabled && _noiseFloorTracker.HasEstimate, _noiseFloorTracker.NoiseFloorDb);
        Display.SetWaterfallAppearance(
            WaterfallHueSlider.Value,
            WaterfallContrastSlider.Value,
            WaterfallBrightnessSlider.Value,
            GetSelectedWaterfallPalette(),
            WaterfallGammaSlider.Value,
            _waterfallCustomMap);
        Display.SetWaterfallSensitivity(WaterfallSensitivitySlider.Value);
        Display.SetWaterfallSpeed(
            WaterfallSpeedSlider.Value,
            (int)Math.Round(WaterfallHistorySlider.Value));
        Display.SetWaterfallTimeAxis(_waterfallTimeAxisEnabled);
        Display.SetTraceSettings(GetSelectedTraceMode(), PeakDecaySlider.Value);
    }

    private void FftWindowCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var tag = (FftWindowCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        _fftWindow = tag switch
        {
            "BlackmanHarris" => FftWindow.BlackmanHarris,
            "FlatTop" => FftWindow.FlatTop,
            "Hamming" => FftWindow.Hamming,
            "Rectangular" => FftWindow.Rectangular,
            _ => FftWindow.Hann,
        };
        ApplyFftSettings(showToast: true);
    }

    private void FftSizeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var tag = (FftSizeCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (!int.TryParse(tag, NumberStyles.Integer, CultureInfo.InvariantCulture, out var size)) return;
        _fftSize = FftPolicy.NormalizeSize(size);
        ApplyFftSettings(showToast: true);
    }

    private void FftAveragingCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var tag = (FftAveragingCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (!int.TryParse(tag, NumberStyles.Integer, CultureInfo.InvariantCulture, out var averaging)) return;
        _fftAveraging = FftPolicy.NormalizeAveraging(averaging);
        ApplyFftSettings(showToast: true);
    }

    private void FftOverlapCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var tag = (FftOverlapCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (!int.TryParse(tag, NumberStyles.Integer, CultureInfo.InvariantCulture, out var overlap)) return;
        _fftOverlapPercent = FftPolicy.NormalizeOverlapPercent(overlap);
        ApplyFftSettings(showToast: true);
    }

    private void ApplyFftSettings(bool showToast)
    {
        _engine.SetFftSettings(_fftSize, _fftWindow, _fftAveraging, _fftOverlapPercent);
        if (_fftSize != _displayFftSize)
        {
            _displayFftSize = _fftSize;
            ClearSpectrumHistory();
        }

        UpdateFftUi();
        UpdateStatusTexts();
        AppLog.Info($"FFT settings: {FftPolicy.FormatSummary(_fftSize, _fftWindow, _fftAveraging, _fftOverlapPercent)}");
        SaveSettings();
        if (showToast)
        {
            ShowToast(FftPolicy.FormatSummary(_fftSize, _fftWindow, _fftAveraging, _fftOverlapPercent));
        }
    }

    private void UpdateFftUi()
    {
        if (FftSettingsHint == null) return;
        var text = FftPolicy.FormatSummary(_fftSize, _fftWindow, _fftAveraging, _fftOverlapPercent);
        if (_fftSettingsHintText == text) return;
        _fftSettingsHintText = text;
        FftSettingsHint.Text = text;
    }

    private void ToastDurationSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _toastDurationMs = ToastDurationPolicy.Normalize((int)Math.Round(ToastDurationSlider.Value));
        ToastDurationValue.Text = ToastDurationPolicy.FormatSummary(_toastDurationMs);
        _toastTimer.Interval = TimeSpan.FromMilliseconds(_toastDurationMs);
    }

    private void WaterfallTimeAxisSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _waterfallTimeAxisEnabled = WaterfallTimeAxisSwitch.IsChecked == true;
        WaterfallTimeAxisValue.Text = _waterfallTimeAxisEnabled ? "On" : "Off";
        Display.SetWaterfallTimeAxis(_waterfallTimeAxisEnabled);
        ShowToast(_waterfallTimeAxisEnabled ? "Waterfall time axis enabled" : "Waterfall time axis disabled");
    }

    private void ResetDisplayButton_Click(object sender, RoutedEventArgs e)
    {
        _initializing = true;
        SpectrumHueSlider.Value = 188;
        SpectrumContrastSlider.Value = 1;
        SpectrumBrightnessSlider.Value = 0;
        SpectrumSensitivitySlider.Value = -100;
        WaterfallHueSlider.Value = 0;
        WaterfallContrastSlider.Value = 1;
        WaterfallBrightnessSlider.Value = 0;
        WaterfallSensitivitySlider.Value = -100;
        WaterfallPaletteCombo.SelectedIndex = 0;
        WaterfallGammaSlider.Value = SpectrumDisplayPolicy.DefaultGamma;
        WaterfallSpeedSlider.Value = SpectrumDisplayPolicy.DefaultRowsPerSecond;
        WaterfallHistorySlider.Value = SpectrumDisplayPolicy.DefaultHistoryRows;
        TraceModeCombo.SelectedIndex = 0;
        PeakDecaySlider.Value = SpectrumDisplayPolicy.DefaultPeakDecayDbPerSecond;
        SpectrumSmoothingSlider.Value = SpectrumDisplayPolicy.DefaultSmoothing;
        GridDensityCombo.SelectedIndex = 1;
        FrequencyUnitCombo.SelectedIndex = 0;
        LabelFormatCombo.SelectedIndex = 0;
        TraceThicknessSlider.Value = SpectrumDisplayPolicy.DefaultTraceThickness;
        _noiseFloorLineEnabled = true;
        NoiseFloorLineSwitch.IsChecked = true;
        _autoNoiseFloorEnabled = false;
        AutoNoiseFloorSwitch.IsChecked = false;
        _noiseFloorTracker.Reset();
        _initializing = false;
        UpdateAutoNoiseFloorUi();
        ApplyDisplayAppearance();
        Display.ClearTraces();
        ShowToast("Display appearance reset");
    }

    private void AutoNoiseFloorSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _autoNoiseFloorEnabled = AutoNoiseFloorSwitch.IsChecked == true;
        if (_autoNoiseFloorEnabled)
        {
            _noiseFloorTracker.Reset();
            if (_lastSpectrumVersion >= 0) UpdateAutoNoiseFloor();
            else UpdateAutoNoiseFloorUi();
        }
        else
        {
            if (_lastSpectrumVersion >= 0) UpdateAutoNoiseFloor();
            else UpdateAutoNoiseFloorUi();
        }

        ShowToast(_autoNoiseFloorEnabled ? "Auto noise floor enabled" : "Auto noise floor disabled");
    }

    private void NoiseFloorLineSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _noiseFloorLineEnabled = NoiseFloorLineSwitch.IsChecked == true;
        if (_noiseFloorLineEnabled)
        {
            _noiseFloorTracker.Reset();
            if (_lastSpectrumVersion >= 0) UpdateAutoNoiseFloor();
            else
            {
                Display.SetNoiseFloorLine(false, 0);
                UpdateAutoNoiseFloorUi();
            }
        }
        else
        {
            Display.SetNoiseFloorLine(false, 0);
            UpdateAutoNoiseFloorUi();
        }

        ShowToast(_noiseFloorLineEnabled ? "Noise floor line enabled" : "Noise floor line disabled");
    }

    private void UpdateAutoNoiseFloor()
    {
        if (_lastSpectrumVersion < 0) return;
        if (!_autoNoiseFloorEnabled && !_noiseFloorLineEnabled)
        {
            Display.SetNoiseFloorLine(false, 0);
            UpdateAutoNoiseFloorUi();
            return;
        }

        var changed = _noiseFloorTracker.Update(_displaySpectrum.AsSpan(0, Math.Min(_displayFftSize, _displaySpectrum.Length)));
        Display.SetNoiseFloorLine(
            _noiseFloorLineEnabled && _noiseFloorTracker.HasEstimate,
            _noiseFloorTracker.HasEstimate ? _noiseFloorTracker.NoiseFloorDb : 0);
        if (changed && _autoNoiseFloorEnabled && _noiseFloorTracker.HasEstimate)
        {
            var reference = _noiseFloorTracker.ReferenceFloorDb;
            _updatingAutoNoiseFloor = true;
            SpectrumSensitivitySlider.Value = Math.Clamp(reference, SpectrumSensitivitySlider.Minimum, SpectrumSensitivitySlider.Maximum);
            WaterfallSensitivitySlider.Value = Math.Clamp(reference, WaterfallSensitivitySlider.Minimum, WaterfallSensitivitySlider.Maximum);
            _updatingAutoNoiseFloor = false;
            ApplyDisplayAppearance();
        }

        UpdateAutoNoiseFloorUi();
    }

    private void UpdateAutoNoiseFloorUi()
    {
        if (AutoNoiseFloorValue == null) return;
        AutoNoiseFloorValue.Text = !_autoNoiseFloorEnabled
            ? "Off"
            : _noiseFloorTracker.HasEstimate
                ? $"{_noiseFloorTracker.NoiseFloorDb:0.0} dBFS"
                : "Tracking…";
        AutoNoiseFloorHint.Text = _autoNoiseFloorEnabled
            ? _noiseFloorTracker.HasEstimate
                ? $"Noise floor {_noiseFloorTracker.NoiseFloorDb:0.0} dBFS · reference {_noiseFloorTracker.ReferenceFloorDb:0} dB"
                : "Waiting for spectrum…"
            : _noiseFloorLineEnabled
                ? _noiseFloorTracker.HasEstimate
                    ? $"Noise floor line {_noiseFloorTracker.NoiseFloorDb:0.0} dBFS"
                    : "Noise floor line waiting for spectrum…"
                : "Tracks noise floor and adjusts display reference";
        SpectrumSensitivitySlider.IsEnabled = !_autoNoiseFloorEnabled;
        WaterfallSensitivitySlider.IsEnabled = !_autoNoiseFloorEnabled;
    }

    private void CompressorSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _compressorEnabled = CompressorSwitch.IsChecked == true;
        UpdateCompressorUi();
        ApplyCompressor();
    }

    private void CompressorSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _compressorThresholdDb = CompressorThresholdSlider.Value;
        _compressorRatio = CompressorRatioSlider.Value;
        _compressorAttackMs = CompressorAttackSlider.Value;
        _compressorReleaseMs = CompressorReleaseSlider.Value;
        UpdateCompressorUi();
        ApplyCompressor();
    }

    private void UpdateCompressorUi()
    {
        CompressorThresholdValue.Text = $"{CompressorThresholdSlider.Value:0} dB";
        CompressorRatioValue.Text = $"{CompressorRatioSlider.Value:0.0}:1";
        CompressorAttackValue.Text = $"{CompressorAttackSlider.Value:0.0} ms";
        CompressorReleaseValue.Text = $"{CompressorReleaseSlider.Value:0} ms";
    }

    private void ApplyCompressor()
    {
        if (_running)
        {
            _engine.SetCompressor(_compressorEnabled, _compressorThresholdDb, _compressorRatio, _compressorAttackMs, _compressorReleaseMs);
        }
    }

    private Slider[] GetEqualizerSliders() => new[]
    {
        EqualizerSlider31, EqualizerSlider62, EqualizerSlider125, EqualizerSlider250, EqualizerSlider500,
        EqualizerSlider1000, EqualizerSlider2000, EqualizerSlider4000, EqualizerSlider8000, EqualizerSlider16000,
    };

    private TextBlock[] GetEqualizerGainLabels() => new[]
    {
        EqualizerGain31, EqualizerGain62, EqualizerGain125, EqualizerGain250, EqualizerGain500,
        EqualizerGain1000, EqualizerGain2000, EqualizerGain4000, EqualizerGain8000, EqualizerGain16000,
    };

    private void SetEqualizerSliders()
    {
        var sliders = GetEqualizerSliders();
        for (var i = 0; i < sliders.Length; i++)
        {
            var gain = i < _equalizerGains.Length ? _equalizerGains[i] : 0.0;
            sliders[i].Value = Math.Clamp(gain, sliders[i].Minimum, sliders[i].Maximum);
        }
    }

    private void ReadEqualizerSliders()
    {
        var sliders = GetEqualizerSliders();
        for (var i = 0; i < sliders.Length; i++)
        {
            _equalizerGains[i] = AudioEqualizerPolicy.NormalizeGain(sliders[i].Value);
        }
    }

    private void EqualizerSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _equalizerEnabled = EqualizerSwitch.IsChecked == true;
        UpdateEqualizerUi();
        ApplyEqualizer();
    }

    private void EqualizerSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        ReadEqualizerSliders();
        UpdateEqualizerUi();
        ApplyEqualizer();
    }

    private void EqualizerFlatButton_Click(object sender, RoutedEventArgs e)
    {
        _initializing = true;
        _equalizerGains = AudioEqualizerPolicy.CreateFlatGains();
        SetEqualizerSliders();
        _initializing = false;
        UpdateEqualizerUi();
        ApplyEqualizer();
    }

    private void UpdateEqualizerUi()
    {
        var labels = GetEqualizerGainLabels();
        for (var i = 0; i < labels.Length; i++)
        {
            labels[i].Text = AudioEqualizerPolicy.FormatGainValue(i < _equalizerGains.Length ? _equalizerGains[i] : 0.0);
        }

        EqualizerValue.Text = AudioEqualizerPolicy.FormatSummary(_equalizerEnabled, _equalizerGains);
        EqualizerHint.Text = AudioEqualizerPolicy.FormatHint(_equalizerEnabled, _equalizerGains);
    }

    private void ApplyEqualizer()
    {
        if (_running)
        {
            _engine.SetEqualizer(_equalizerEnabled, _equalizerGains);
        }
    }

    private void NoiseReductionSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _nbEnabled = NbSwitch.IsChecked == true;
        _anlEnabled = AnlSwitch.IsChecked == true;
        _notchEnabled = NotchSwitch.IsChecked == true;
        _autoNotchEnabled = AutoNotchSwitch.IsChecked == true;
        _spectralNrEnabled = SpectralNrSwitch.IsChecked == true;
        _adaptiveFilterEnabled = AdaptiveFilterSwitch.IsChecked == true;
        UpdateNoiseReductionLabels();
        ApplyNoiseReduction();
    }

    private void NoiseReductionSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _nbLevel = NbSlider.Value;
        _anlLevel = AnlSlider.Value;
        _notchFrequencyHz = NotchSlider.Value;
        _autoNotchLevel = AutoNotchSlider.Value;
        _spectralNrStrength = SpectralNrSlider.Value;
        _adaptiveFilterStrength = AdaptiveFilterSlider.Value;
        UpdateNoiseReductionLabels();
        ApplyNoiseReduction();
    }

    private void AdaptiveFilterModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var tag = (AdaptiveFilterModeCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        _adaptiveFilterMode = tag == "Rls"
            ? AdaptiveFilterMode.Rls
            : AdaptiveFilterMode.Lms;
        UpdateNoiseReductionLabels();
        ApplyNoiseReduction();
    }

    private void SpectralNrModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var tag = (SpectralNrModeCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        _spectralNrMode = tag == "SpectralSubtraction"
            ? SpectralNoiseReductionMode.SpectralSubtraction
            : SpectralNoiseReductionMode.Wiener;
        UpdateNoiseReductionLabels();
        ApplyNoiseReduction();
    }

    private void UpdateNoiseReductionLabels()
    {
        NbValue.Text = $"{NbSlider.Value:0}%";
        AnlValue.Text = $"{AnlSlider.Value:0}%";
        NotchValue.Text = NotchSlider.Value >= 1000
            ? $"{NotchSlider.Value / 1000.0:0.00} kHz"
            : $"{NotchSlider.Value:0} Hz";
        AutoNotchValue.Text = $"{AutoNotchSlider.Value:0}%";
        SpectralNrStrengthValue.Text = $"{SpectralNrSlider.Value:0}%";
        SpectralNrValue.Text = _spectralNrEnabled
            ? $"{SpectralNoiseReductionPolicy.Label(_spectralNrMode)} {SpectralNrSlider.Value:0}%"
            : "Off";
        AdaptiveFilterStrengthValue.Text = $"{AdaptiveFilterSlider.Value:0}%";
        AdaptiveFilterValue.Text = _adaptiveFilterEnabled
            ? $"{AdaptiveFilterPolicy.Label(_adaptiveFilterMode)} {AdaptiveFilterSlider.Value:0}%"
            : "Off";
    }

    private void ApplyNoiseReduction()
    {
        _engine.SetNoiseBlanker(_nbEnabled, _nbLevel);
        _engine.SetAnl(_anlEnabled, _anlLevel);
        _engine.SetNotch(_notchEnabled, _notchFrequencyHz);
        _engine.SetAutoNotch(_autoNotchEnabled, _autoNotchLevel);
        _engine.SetSpectralNoiseReduction(_spectralNrEnabled, _spectralNrMode, _spectralNrStrength);
        _engine.SetAdaptiveNoiseFilter(_adaptiveFilterEnabled, _adaptiveFilterMode, _adaptiveFilterStrength);
    }

    private static string FormatSignedPercent(double value)
    {
        if (value > 0.5) return $"+{value:0}%";
        if (value < -0.5) return $"{value:0}%";
        return "0%";
    }

    private void MuteToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        if (_scanAudioMuted)
        {
            ApplyMuteState();
            return;
        }

        _muted = MuteToggle.IsChecked == true;
        _engine.SetMute(_muted);
    }

    private void ApplyMuteState()
    {
        var effectiveMuted = _muted || _scanAudioMuted;
        _engine.SetMute(effectiveMuted);
        _initializing = true;
        MuteToggle.IsChecked = effectiveMuted;
        _initializing = false;
    }

    private void RecordToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        var wantRecording = RecordToggle.IsChecked == true;
        if (wantRecording)
        {
            if (!_running)
            {
                _initializing = true;
                RecordToggle.IsChecked = false;
                _initializing = false;
                ShowToast("Start the receiver before recording.", error: true);
                return;
            }

            try
            {
                var path = BuildRecordingPath();
                if (File.Exists(path))
                {
                    var overwrite = ConfirmDialog.Show(
                        this,
                        "Overwrite recording?",
                        $"A recording named {Path.GetFileName(path)} already exists. Overwrite it?",
                        "Overwrite");
                    if (!overwrite)
                    {
                        _initializing = true;
                        RecordToggle.IsChecked = false;
                        _initializing = false;
                        return;
                    }
                }

                _engine.StartRecording(path);
                BeginRecordingUi(path, scheduled: false);
                ShowToast($"Recording to {Path.GetFileName(path)}");
            }
            catch (Exception ex)
            {
                _initializing = true;
                RecordToggle.IsChecked = false;
                _initializing = false;
                _recording = false;
                _scheduledRecordingActive = false;
                ShowToast($"Could not start recording: {ex.Message}", error: true);
            }
        }
        else if (_recording)
        {
            var path = StopRecordingInternal();
            if (path != null)
            {
                ShowToast($"Saved {Path.GetFileName(path)}");
            }
        }
    }

    private void BeginRecordingUi(string path, bool scheduled)
    {
        _recording = true;
        _scheduledRecordingActive = scheduled;
        _lastRecordPath = path;
        _initializing = true;
        RecordToggle.IsChecked = true;
        _initializing = false;
        RecordLabel.Text = "Stop Rec";
        System.Windows.Automation.AutomationProperties.SetName(RecordToggle, RecordLabel.Text);
        RecordDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "RecordDotBrush");
        RecordStatusText.Text = "Recording 00:00";
    }

    private string? StopRecordingInternal()
    {
        var path = _recording ? _engine.StopRecording() : null;
        _recording = false;
        _scheduledRecordingActive = false;
        if (path != null) _lastRecordPath = path;
        _initializing = true;
        RecordToggle.IsChecked = false;
        _initializing = false;
        RecordLabel.Text = "Record";
        System.Windows.Automation.AutomationProperties.SetName(RecordToggle, RecordLabel.Text);
        RecordDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "RedBrush");
        RecordStatusText.Text = path != null ? $"Saved {Path.GetFileName(path)}" : "Ready to record";
        return path;
    }

    private void StartScheduledRecording()
    {
        if (!_running)
        {
            StartReceiver();
            if (!_running)
            {
                ShowToast("Scheduled recording could not start: receiver is not running.", error: true);
                return;
            }
        }

        if (_recording) return;
        try
        {
            var path = BuildUniqueRecordingPath();
            _engine.StartRecording(path);
            BeginRecordingUi(path, scheduled: true);
            ShowToast($"Scheduled recording to {Path.GetFileName(path)}");
        }
        catch (Exception ex)
        {
            _scheduledRecordingActive = false;
            ShowToast($"Could not start scheduled recording: {ex.Message}", error: true);
        }
    }

    private void StopScheduledRecording()
    {
        if (!_recording || !_scheduledRecordingActive)
        {
            _scheduledRecordingActive = false;
            return;
        }

        var path = StopRecordingInternal();
        if (path != null)
        {
            ShowToast($"Scheduled recording saved {Path.GetFileName(path)}");
        }
    }

    private void UpdateRecordSchedule(DateTime now)
    {
        if (_initializing || _shuttingDown || !_startupComplete) return;
        var enabled = _recordScheduleEnabled;
        var inWindow = enabled && RecordSchedulePolicy.IsInWindow(_recordScheduleStartMinutes, _recordScheduleStopMinutes, now);
        var action = RecordSchedulePolicy.NextAction(
            enabled,
            _recordScheduleWasInWindow,
            _scheduledRecordingActive,
            _recording,
            _recordScheduleStartMinutes,
            _recordScheduleStopMinutes,
            now);
        _recordScheduleWasInWindow = inWindow;
        if (action == RecordScheduleAction.Start)
        {
            StartScheduledRecording();
        }
        else if (action == RecordScheduleAction.Stop)
        {
            StopScheduledRecording();
        }

        UpdateRecordScheduleUi(now);
    }

    private void UpdateRecordScheduleUi(DateTime now)
    {
        if (RecordScheduleHint == null) return;
        if (!string.IsNullOrEmpty(_recordScheduleError))
        {
            SetHintText(RecordScheduleHint, _recordScheduleError, true, ref _recordScheduleHintText, ref _recordScheduleHintIsError);
            return;
        }

        var inWindow = _recordScheduleEnabled && RecordSchedulePolicy.IsInWindow(_recordScheduleStartMinutes, _recordScheduleStopMinutes, now);
        var text = RecordSchedulePolicy.FormatHint(
            _recordScheduleEnabled,
            _recordScheduleStartMinutes,
            _recordScheduleStopMinutes,
            _scheduledRecordingActive,
            inWindow,
            _recording,
            now);
        SetHintText(RecordScheduleHint, text, false, ref _recordScheduleHintText, ref _recordScheduleHintIsError);
    }

    private void RecordScheduleSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        var wantEnabled = RecordScheduleSwitch.IsChecked == true;
        if (wantEnabled)
        {
            if (!RecordSchedulePolicy.TryValidateTimes(RecordScheduleStartBox.Text, RecordScheduleStopBox.Text, out var start, out var stop, out var error))
            {
                _recordScheduleError = error;
                _initializing = true;
                RecordScheduleSwitch.IsChecked = false;
                _initializing = false;
                UpdateRecordScheduleUi(DateTime.Now);
                ShowToast(error, error: true);
                return;
            }

            _recordScheduleError = string.Empty;
            _recordScheduleStartMinutes = start;
            _recordScheduleStopMinutes = stop;
            RecordScheduleStartBox.Text = RecordSchedulePolicy.FormatTime(start);
            RecordScheduleStopBox.Text = RecordSchedulePolicy.FormatTime(stop);
            _recordScheduleEnabled = true;
            SaveSettings();
            ShowToast($"Recording schedule enabled · {RecordSchedulePolicy.FormatTime(start)}-{RecordSchedulePolicy.FormatTime(stop)} daily");
            UpdateRecordSchedule(DateTime.Now);
        }
        else
        {
            _recordScheduleEnabled = false;
            _recordScheduleError = string.Empty;
            SaveSettings();
            ShowToast("Recording schedule disabled");
            UpdateRecordSchedule(DateTime.Now);
        }
    }

    private void RecordScheduleApplyButton_Click(object sender, RoutedEventArgs e) => ApplyRecordScheduleFromUi();

    private void RecordScheduleBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        ApplyRecordScheduleFromUi();
        e.Handled = true;
    }

    private void ApplyRecordScheduleFromUi()
    {
        if (!RecordSchedulePolicy.TryValidateTimes(RecordScheduleStartBox.Text, RecordScheduleStopBox.Text, out var start, out var stop, out var error))
        {
            _recordScheduleError = error;
            UpdateRecordScheduleUi(DateTime.Now);
            ShowToast(error, error: true);
            return;
        }

        _recordScheduleError = string.Empty;
        _recordScheduleStartMinutes = start;
        _recordScheduleStopMinutes = stop;
        RecordScheduleStartBox.Text = RecordSchedulePolicy.FormatTime(start);
        RecordScheduleStopBox.Text = RecordSchedulePolicy.FormatTime(stop);
        UpdateRecordSchedule(DateTime.Now);
        UpdateRecordScheduleUi(DateTime.Now);
        SaveSettings();
        ShowToast($"Recording schedule set · {RecordSchedulePolicy.FormatTime(start)}-{RecordSchedulePolicy.FormatTime(stop)} daily");
    }

    private void RecordFormatCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var tag = (RecordFormatCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        _recordFormat = tag switch
        {
            "Flac" => RecordingFormat.Flac,
            "Ogg" => RecordingFormat.Ogg,
            _ => RecordingFormat.Wav,
        };
        ApplyRecordFormatConfiguration(showToast: true);
    }

    private void ApplyRecordFormatConfiguration(bool showToast)
    {
        _engine.SetRecordingFormat(_recordFormat);
        UpdateRecordFormatUi();
        SaveSettings();
        if (showToast)
        {
            ShowToast($"Recording format: {RecordingFormatPolicy.Label(_recordFormat)}");
        }
    }

    private void UpdateRecordFormatUi()
    {
        if (RecordFormatHint != null)
        {
            SetHintText(RecordFormatHint, RecordingFormatPolicy.FormatSummary(_recordFormat), false, ref _recordFormatHintText, ref _recordFormatHintIsError);
        }

        if (RecordMetadataHint != null)
        {
            RecordMetadataHint.Text = RecordingFormatPolicy.SidecarSummary(_recordFormat);
        }

        UpdateRecordToggleHelp();
    }

    private void UpdateRecordToggleHelp()
    {
        if (RecordToggle == null) return;
        var formatLabel = RecordingFormatPolicy.Label(_recordFormat);
        var recordShortcut = ShortcutText(ShortcutAction.ToggleRecord);
        SetShortcutToolTip(RecordToggle, $"Record demodulated audio to {formatLabel}", ShortcutAction.ToggleRecord);
        System.Windows.Automation.AutomationProperties.SetHelpText(RecordToggle,
            string.IsNullOrEmpty(recordShortcut)
                ? $"Start or stop {formatLabel} recording of demodulated audio."
                : $"Start or stop {formatLabel} recording of demodulated audio. {recordShortcut}.");
    }

    private void RecordSplitModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var tag = (RecordSplitModeCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        _recordSplitMode = tag switch
        {
            "Duration" => RecordingSplitMode.Duration,
            "Size" => RecordingSplitMode.Size,
            _ => RecordingSplitMode.None,
        };
        _recordSplitError = string.Empty;
        UpdateRecordSplitValueBox();
        ApplyRecordSplitConfiguration(showToast: false);
    }

    private void RecordSplitApplyButton_Click(object sender, RoutedEventArgs e) => ApplyRecordSplitFromUi();

    private void RecordSplitValueBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        ApplyRecordSplitFromUi();
        e.Handled = true;
    }

    private void ApplyRecordSplitFromUi()
    {
        if (_recordSplitMode == RecordingSplitMode.None)
        {
            _recordSplitError = string.Empty;
            UpdateRecordSplitUi();
            return;
        }

        if (!RecordingSplitPolicy.TryParseLimit(RecordSplitValueBox.Text, _recordSplitMode, out var value, out var error))
        {
            _recordSplitError = error;
            UpdateRecordSplitUi();
            ShowToast(error, error: true);
            return;
        }

        _recordSplitError = string.Empty;
        if (_recordSplitMode == RecordingSplitMode.Duration)
        {
            _recordSplitDurationSeconds = RecordingSplitPolicy.NormalizeDurationSeconds(value);
        }
        else
        {
            _recordSplitSizeMb = RecordingSplitPolicy.NormalizeSizeMb(value);
        }

        UpdateRecordSplitValueBox();
        ApplyRecordSplitConfiguration(showToast: true);
    }

    private void ApplyRecordSplitConfiguration(bool showToast)
    {
        _engine.SetRecordingSplit(_recordSplitMode, _recordSplitDurationSeconds, _recordSplitSizeMb);
        UpdateRecordSplitUi();
        SaveSettings();
        if (showToast)
        {
            ShowToast($"Recording split: {RecordingSplitPolicy.FormatSummary(_recordSplitMode, _recordSplitDurationSeconds, _recordSplitSizeMb)}");
        }
    }

    private void UpdateRecordSplitValueBox()
    {
        var value = _recordSplitMode == RecordingSplitMode.Size ? _recordSplitSizeMb : _recordSplitDurationSeconds;
        RecordSplitValueBox.Text = value.ToString(CultureInfo.InvariantCulture);
    }

    private void UpdateRecordSplitUi()
    {
        if (RecordSplitHint == null) return;
        var active = _recordSplitMode != RecordingSplitMode.None;
        RecordSplitValueBox.IsEnabled = active;
        RecordSplitApplyButton.IsEnabled = active;
        RecordSplitUnitText.Text = RecordingSplitPolicy.UnitLabel(_recordSplitMode);
        if (!string.IsNullOrEmpty(_recordSplitError))
        {
            SetHintText(RecordSplitHint, _recordSplitError, true, ref _recordSplitHintText, ref _recordSplitHintIsError);
            return;
        }

        var text = RecordingSplitPolicy.FormatSummary(_recordSplitMode, _recordSplitDurationSeconds, _recordSplitSizeMb);
        SetHintText(RecordSplitHint, text, false, ref _recordSplitHintText, ref _recordSplitHintIsError);
    }

    private static void SetHintText(TextBlock hint, string text, bool error, ref string cachedText, ref bool cachedError)
    {
        if (cachedText == text && cachedError == error) return;
        cachedText = text;
        cachedError = error;
        hint.Text = text;
        hint.SetResourceReference(TextBlock.ForegroundProperty, error ? "RedBrush" : "MutedBrush");
    }

    private string BuildUniqueRecordingPath()
    {
        var path = BuildRecordingPath();
        if (!File.Exists(path)) return path;
        var directory = Path.GetDirectoryName(path) ?? string.Empty;
        var name = Path.GetFileNameWithoutExtension(path);
        var extension = RecordingFormatPolicy.Extension(_recordFormat);
        for (var i = 2; i < 1000; i++)
        {
            var candidate = Path.Combine(directory, $"{name}_{i}{extension}");
            if (!File.Exists(candidate)) return candidate;
        }

        return Path.Combine(directory, $"{name}_{DateTime.Now.Ticks}{extension}");
    }

    private string BuildRecordingPath()
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(documents))
        {
            documents = AppContext.BaseDirectory;
        }

        var folder = Path.Combine(documents, "AetherSDR", "Recordings");
        Directory.CreateDirectory(folder);
        var baseName = $"aether_{DateTime.Now:yyyyMMdd_HHmmss}";
        return Path.Combine(folder, baseName + RecordingFormatPolicy.Extension(_recordFormat));
    }

    private void IqRecordToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        var wantRecording = IqRecordToggle.IsChecked == true;
        if (wantRecording)
        {
            if (!_running || _iqPlaybackActive)
            {
                _initializing = true;
                IqRecordToggle.IsChecked = false;
                _initializing = false;
                ShowToast(_iqPlaybackActive ? "Stop IQ playback before recording IQ." : "Start the receiver before recording IQ.", error: true);
                UpdateIqUi();
                return;
            }

            try
            {
                var path = BuildIqRecordingPath();
                _engine.StartIqRecording(path);
                _iqRecording = true;
                _lastIqRecordPath = null;
                UpdateIqUi();
                IqStatusText.Text = $"Recording IQ 00:00 · {Path.GetFileName(path)}";
                ShowToast($"Recording IQ to {Path.GetFileName(path)}");
            }
            catch (Exception ex)
            {
                _iqRecording = false;
                UpdateIqUi();
                ShowToast($"Could not start IQ recording: {ex.Message}", error: true);
            }
        }
        else if (_iqRecording)
        {
            var path = StopIqRecordingInternal();
            if (path != null)
            {
                ShowToast($"Saved IQ {Path.GetFileName(path)}");
            }
        }
    }

    private string? StopIqRecordingInternal()
    {
        var path = _iqRecording ? _engine.StopIqRecording() : null;
        _iqRecording = false;
        if (path != null) _lastIqRecordPath = path;
        UpdateIqUi();
        IqStatusText.Text = path != null ? $"Saved {Path.GetFileName(path)}" : "Ready to record IQ";
        return path;
    }

    private void PlayIqButton_Click(object sender, RoutedEventArgs e)
    {
        if (_iqPlaybackActive)
        {
            StopReceiver(showToast: false);
            return;
        }

        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select IQ file to play",
            Filter = "Raw IQ files (*.iq;*.iq.json)|*.iq;*.iq.json|All files (*.*)|*.*",
            DefaultExt = ".iq",
            CheckFileExists = true,
            Multiselect = false,
        };
        try
        {
            if (dialog.ShowDialog(this) != true) return;
        }
        catch (Exception ex)
        {
            ShowToast($"Could not open IQ file picker: {ex.Message}", error: true);
            return;
        }

        StartIqPlayback(IqRecordingPolicy.NormalizePlaybackPath(dialog.FileName));
    }

    private void StartIqPlayback(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            ShowToast("IQ file not found.", error: true);
            return;
        }

        if (_recording)
        {
            var savedAudio = StopRecordingInternal();
            if (savedAudio != null) ShowToast($"Saved {Path.GetFileName(savedAudio)}");
        }

        if (_iqRecording)
        {
            StopIqRecordingInternal();
        }

        StopScan(found: false);
        var metadata = IqRecordingMetadataStore.Read(path);
        var fallbackRate = _actualSampleRate > 0 ? (int)_actualSampleRate : (int)GetRequestedSampleRate();
        var sampleRate = metadata != null && IqRecordingPolicy.IsValidSampleRate(metadata.SampleRateHz)
            ? metadata.SampleRateHz
            : IqRecordingPolicy.NormalizeSampleRate(fallbackRate);
        var centerHz = metadata != null && metadata.CenterFrequencyHz > 0 ? metadata.CenterFrequencyHz : _currentVfo;
        centerHz = Math.Clamp(centerHz, 0.0, MaxFrequency);
        var vfoHz = metadata != null && metadata.VfoFrequencyHz > 0 ? metadata.VfoFrequencyHz : centerHz;
        vfoHz = Math.Clamp(vfoHz, 0.0, MaxFrequency);
        var center = (uint)Math.Round(centerHz);
        var vfo = (uint)Math.Round(vfoHz);

        try
        {
            _engine.StartIqPlayback(path, sampleRate, center, vfo);
        }
        catch (Exception ex)
        {
            _running = false;
            _iqPlaybackActive = false;
            _iqPlaybackPath = null;
            UpdateUiState();
            ShowToast($"Could not play IQ file: {ex.Message}", error: true);
            return;
        }

        _running = true;
        _iqPlaybackActive = true;
        _iqPlaybackPath = path;
        _iqRecording = false;
        _audioErrorShown = false;
        _lastSpectrumVersion = -1;
        _lastCenterFrequency = -1;

        var status = _engine.GetStatus();
        _actualSampleRate = status.ActualSampleRate;
        _lastTunerShort = ShortTunerName(status.TunerName);
        _lastAudioAvailable = status.AudioAvailable;
        _lastDroppedBytes = status.DroppedBytes;
        Display.SampleRate = _actualSampleRate;
        _currentCenter = status.CenterFrequency;
        _currentVfo = status.VfoFrequency;
        if (metadata != null && !string.IsNullOrWhiteSpace(metadata.Mode) &&
            Enum.TryParse<DemodMode>(metadata.Mode, true, out var mode))
        {
            _currentMode = mode;
            _initializing = true;
            SetModeRadio(mode);
            _initializing = false;
            ConfigureBandwidthForMode(mode, metadata.BandwidthHz > 0 ? metadata.BandwidthHz : null);
        }

        UpdateFrequencyReadouts(_currentCenter, _currentVfo);
        UpdateUiState();
        var totalBytes = new FileInfo(path).Length & ~1L;
        var totalSeconds = IqRecordingPolicy.DurationSeconds(totalBytes, sampleRate);
        IqStatusText.Text = $"Playing {Path.GetFileName(path)} · 00:00 / {IqRecordingPolicy.FormatDuration(totalSeconds)} · {IqRecordingPolicy.FormatSampleRate(sampleRate)}";
        if (metadata == null)
        {
            ShowToast($"IQ playback · {Path.GetFileName(path)} · no sidecar; using {IqRecordingPolicy.FormatSampleRate(sampleRate)} centered {IqRecordingPolicy.FormatFrequencyMHz(center)}");
        }
        else
        {
            ShowToast($"IQ playback · {Path.GetFileName(path)} · {IqRecordingPolicy.FormatSampleRate(sampleRate)}");
        }
    }

    private void UpdateIqUi()
    {
        if (IqRecordToggle != null)
        {
            var wasInitializing = _initializing;
            _initializing = true;
            IqRecordToggle.IsChecked = _iqRecording;
            _initializing = wasInitializing;
            IqRecordToggle.Content = _iqRecording ? "Stop IQ" : "IQ Record";
            System.Windows.Automation.AutomationProperties.SetName(IqRecordToggle, _iqRecording ? "Stop IQ recording" : "IQ record");
            IqRecordToggle.IsEnabled = _running && !_iqPlaybackActive;
        }

        if (PlayIqButton != null)
        {
            PlayIqButton.Content = _iqPlaybackActive ? "Stop IQ" : "Play IQ...";
            System.Windows.Automation.AutomationProperties.SetName(PlayIqButton, _iqPlaybackActive ? "Stop IQ playback" : "Play IQ file");
        }

        if (IqStatusText != null && !_iqRecording && !_iqPlaybackActive)
        {
            IqStatusText.Text = _lastIqRecordPath != null ? $"Saved {Path.GetFileName(_lastIqRecordPath)}" : "Ready to record IQ";
        }
    }

    private string BuildIqRecordingPath()
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(documents))
        {
            documents = AppContext.BaseDirectory;
        }

        var folder = Path.Combine(documents, "AetherSDR", "Recordings");
        Directory.CreateDirectory(folder);
        return IqRecordingPolicy.BuildUniquePath(folder, DateTime.Now);
    }

    private void SignalHistorySwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        if (SignalHistorySwitch.IsChecked == true)
        {
            if (!_running)
            {
                SetSignalHistorySwitch(false);
                ShowToast("Start the receiver before logging signal history.", error: true);
                return;
            }

            try
            {
                StartSignalHistoryLog();
            }
            catch (Exception ex)
            {
                SetSignalHistorySwitch(false);
                AppLog.Warning("Signal history log could not start", ex);
                SignalHistoryStatusText.Text = "Not logging";
                ShowToast($"Could not start signal history log: {ex.Message}", error: true);
            }
        }
        else
        {
            StopSignalHistoryLog(showToast: true);
        }
    }

    private void SetSignalHistorySwitch(bool enabled)
    {
        var wasInitializing = _initializing;
        _initializing = true;
        SignalHistorySwitch.IsChecked = enabled;
        _initializing = wasInitializing;
    }

    private void StartSignalHistoryLog()
    {
        CloseSignalHistoryWriter();
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(documents)) documents = AppContext.BaseDirectory;
        var path = SignalHistoryLog.CreateDefaultPath(Path.Combine(documents, "AetherSDR"), DateTimeOffset.Now);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.WriteLine(SignalHistoryLog.Header);
        writer.Flush();
        _signalHistoryWriter = writer;
        _signalHistoryPath = path;
        _signalHistoryStartedAt = DateTimeOffset.Now;
        _nextSignalHistoryWrite = DateTimeOffset.MinValue;
        _signalHistoryRows = 0;
        SignalHistoryStatusText.Text = $"Logging 0 rows · {Path.GetFileName(path)}";
        ShowToast($"Signal history log: {Path.GetFileName(path)}");
    }

    private void CloseSignalHistoryWriter()
    {
        var writer = _signalHistoryWriter;
        _signalHistoryWriter = null;
        if (writer == null) return;
        try
        {
            writer.Flush();
            writer.Dispose();
        }
        catch (Exception ex)
        {
            AppLog.Warning("Signal history log close failed", ex);
        }
    }

    private void StopSignalHistoryLog(bool showToast = false)
    {
        var path = _signalHistoryPath;
        CloseSignalHistoryWriter();
        _signalHistoryPath = null;
        SetSignalHistorySwitch(false);
        if (SignalHistoryStatusText != null)
        {
            SignalHistoryStatusText.Text = path != null ? $"Saved {Path.GetFileName(path)} · {_signalHistoryRows} rows" : "Not logging";
        }
        if (showToast && path != null) ShowToast($"Signal history saved · {Path.GetFileName(path)}");
    }

    private void LogSignalHistoryIfDue(double dbfs)
    {
        var writer = _signalHistoryWriter;
        if (writer == null || !_running) return;
        var now = DateTimeOffset.Now;
        if (now < _nextSignalHistoryWrite) return;
        _nextSignalHistoryWrite = now.AddSeconds(1);
        try
        {
            var adjusted = dbfs + GetEffectiveSignalOffsetDb();
            var row = new SignalHistoryRow(
                now,
                Math.Max(0.0, (now - _signalHistoryStartedAt).TotalSeconds),
                _currentVfo,
                _currentMode.ToString(),
                _currentBandwidth,
                adjusted,
                SignalScale.FormatSPoints(adjusted, GetEffectiveS9ReferenceDbfs()),
                adjusted + _signalDbmOffsetDb);
            writer.WriteLine(SignalHistoryLog.FormatRow(row));
            writer.Flush();
            _signalHistoryRows++;
            if (SignalHistoryStatusText != null)
            {
                SignalHistoryStatusText.Text = $"Logging {_signalHistoryRows} rows · {Path.GetFileName(_signalHistoryPath ?? string.Empty)}";
            }
        }
        catch (Exception ex)
        {
            AppLog.Warning("Signal history logging failed", ex);
            StopSignalHistoryLog();
            ShowToast($"Signal history logging stopped: {ex.Message}", error: true);
        }
    }

    private void OpenSignalLogsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrWhiteSpace(documents)) documents = AppContext.BaseDirectory;
            var folder = Path.Combine(documents, "AetherSDR", "Logs");
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowToast($"Could not open logs folder: {ex.Message}", error: true);
        }
    }

    private void RecordingLibraryButton_Click(object sender, RoutedEventArgs e)
    {
        RecordingLibraryDialog.Show(this, RecordingLibrary.RecordingsDirectory, path => StartIqPlayback(path));
    }

    private void OpenRecordingsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrWhiteSpace(documents)) documents = AppContext.BaseDirectory;
            var folder = Path.Combine(documents, "AetherSDR", "Recordings");
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowToast($"Could not open recordings folder: {ex.Message}", error: true);
        }
    }

    private void AudioDeviceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (AudioDeviceCombo.SelectedItem is not AudioOutputDevice device) return;
        _selectedAudioDeviceId = device.DeviceId;
        if (_running)
        {
            _engine.SetAudioDevice(_selectedAudioDeviceId);
            ShowToast($"Audio output: {device.Name}");
        }
    }

    private void AudioSampleRateCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var tag = (AudioSampleRateCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (!int.TryParse(tag, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rate)) return;
        _audioOutputSampleRate = AudioOutputPolicy.NormalizeSampleRate(rate);
        ApplyAudioOutputConfiguration(showToast: true);
    }

    private void AudioExclusiveSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        var wantExclusive = AudioExclusiveSwitch.IsChecked == true;
        if (wantExclusive == _audioExclusiveMode) return;
        _audioExclusiveMode = wantExclusive;
        if (wantExclusive && _audioLatencyMs == AudioOutputPolicy.SharedLatencyMs && _audioJitterBufferMs == AudioOutputPolicy.SharedBufferMs)
        {
            _audioLatencyMs = AudioOutputPolicy.ExclusiveLatencyMs;
            _audioJitterBufferMs = AudioOutputPolicy.ExclusiveBufferMs;
        }
        else if (!wantExclusive && _audioLatencyMs == AudioOutputPolicy.ExclusiveLatencyMs && _audioJitterBufferMs == AudioOutputPolicy.ExclusiveBufferMs)
        {
            _audioLatencyMs = AudioOutputPolicy.SharedLatencyMs;
            _audioJitterBufferMs = AudioOutputPolicy.SharedBufferMs;
        }

        AudioLatencyBox.Text = _audioLatencyMs.ToString(CultureInfo.InvariantCulture);
        AudioJitterBufferBox.Text = _audioJitterBufferMs.ToString(CultureInfo.InvariantCulture);
        ApplyAudioOutputConfiguration(showToast: false);
        var status = _engine.GetStatus();
        if (!_running)
        {
            ShowToast(wantExclusive ? "WASAPI exclusive mode requested · start receiver to apply" : "WASAPI shared mode");
        }
        else if (!status.AudioAvailable)
        {
            ShowToast($"Audio output unavailable: {status.AudioError}", error: true);
        }
        else if (wantExclusive && status.AudioExclusiveActive)
        {
            ShowToast("WASAPI exclusive mode active");
        }
        else if (wantExclusive && status.AudioExclusiveFallback)
        {
            ShowToast("WASAPI exclusive mode unavailable · using shared output", error: true);
        }
        else
        {
            ShowToast("WASAPI shared mode");
        }
    }

    private void AudioChannelModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var tag = (AudioChannelModeCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        _audioChannelMode = tag switch
        {
            "Left" => AudioChannelMode.Left,
            "Right" => AudioChannelMode.Right,
            "MonoMix" => AudioChannelMode.MonoMix,
            _ => AudioChannelMode.Stereo,
        };
        ApplyAudioChannelRoutingConfiguration(showToast: true);
    }

    private void AudioChannelMappingCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var tag = (AudioChannelMappingCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        _audioChannelMapping = tag switch
        {
            "Swap" => AudioChannelMapping.Swap,
            "LeftOnly" => AudioChannelMapping.LeftOnly,
            "RightOnly" => AudioChannelMapping.RightOnly,
            _ => AudioChannelMapping.Stereo,
        };
        ApplyAudioChannelRoutingConfiguration(showToast: true);
    }

    private void ApplyAudioChannelRoutingConfiguration(bool showToast)
    {
        _engine.SetAudioChannelRouting(_audioChannelMode, _audioChannelMapping);
        UpdateAudioOutputUi();
        SaveSettings();
        if (showToast)
        {
            ShowToast(AudioChannelRoutingPolicy.FormatSummary(_audioChannelMode, _audioChannelMapping));
        }
    }

    private void AudioBufferBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        ApplyAudioBufferFromUi();
        e.Handled = true;
    }

    private void AudioBufferApplyButton_Click(object sender, RoutedEventArgs e) => ApplyAudioBufferFromUi();

    private void ApplyAudioBufferFromUi()
    {
        if (!AudioOutputPolicy.TryParseLatencyMs(AudioLatencyBox.Text, out var latencyMs, out var latencyError))
        {
            _audioBufferError = latencyError;
            UpdateAudioOutputUi();
            ShowToast(latencyError, error: true);
            return;
        }

        if (!AudioOutputPolicy.TryParseJitterBufferMs(AudioJitterBufferBox.Text, out var jitterMs, out var jitterError))
        {
            _audioBufferError = jitterError;
            UpdateAudioOutputUi();
            ShowToast(jitterError, error: true);
            return;
        }

        _audioBufferError = string.Empty;
        _audioLatencyMs = latencyMs;
        _audioJitterBufferMs = jitterMs;
        AudioLatencyBox.Text = _audioLatencyMs.ToString(CultureInfo.InvariantCulture);
        AudioJitterBufferBox.Text = _audioJitterBufferMs.ToString(CultureInfo.InvariantCulture);
        ApplyAudioOutputConfiguration(showToast: true);
    }

    private void ApplyAudioOutputConfiguration(bool showToast)
    {
        _audioBufferError = string.Empty;
        _engine.SetAudioOutputSettings(_audioExclusiveMode, _audioLatencyMs, _audioJitterBufferMs, _audioOutputSampleRate);
        UpdateAudioOutputUi();
        SaveSettings();
        if (showToast)
        {
            var status = _engine.GetStatus();
            var summary = AudioOutputPolicy.FormatSummary(_audioExclusiveMode, _audioLatencyMs, _audioJitterBufferMs, _audioOutputSampleRate);
            if (_running && !status.AudioAvailable)
            {
                ShowToast($"{summary} · audio output unavailable: {status.AudioError}", error: true);
            }
            else if (_running && _audioExclusiveMode && status.AudioExclusiveFallback)
            {
                ShowToast($"{summary} · exclusive unavailable, using shared output", error: true);
            }
            else
            {
                ShowToast(summary);
            }
        }
    }

    private void UpdateAudioOutputUi(EngineStatus? status = null)
    {
        if (AudioSampleRateHint != null)
        {
            AudioSampleRateHint.Text = AudioOutputPolicy.FormatSampleRateHint(_audioOutputSampleRate);
        }

        if (AudioChannelHint != null)
        {
            AudioChannelHint.Text = AudioChannelRoutingPolicy.FormatSummary(_audioChannelMode, _audioChannelMapping);
        }

        if (AudioBufferHint != null)
        {
            if (!string.IsNullOrEmpty(_audioBufferError))
            {
                SetHintText(AudioBufferHint, _audioBufferError, true, ref _audioBufferHintText, ref _audioBufferHintIsError);
            }
            else
            {
                var bufferText = string.Create(CultureInfo.InvariantCulture, $"WASAPI {_audioLatencyMs} ms latency · {_audioJitterBufferMs} ms jitter buffer");
                SetHintText(AudioBufferHint, bufferText, false, ref _audioBufferHintText, ref _audioBufferHintIsError);
            }
        }

        if (AudioExclusiveHint != null)
        {
            var current = status ?? _engine.GetStatus();
            var text = AudioOutputPolicy.FormatExclusiveStatus(
                _audioExclusiveMode,
                _running,
                current.AudioExclusiveActive,
                current.AudioExclusiveFallback,
                current.AudioAvailable,
                current.AudioError,
                current.AudioFallbackReason);
            var isError = AudioOutputPolicy.IsError(_audioExclusiveMode, _running, current.AudioExclusiveFallback, current.AudioAvailable);
            SetHintText(AudioExclusiveHint, text, isError, ref _audioExclusiveHintText, ref _audioExclusiveHintIsError);
        }
    }

    private void ManufacturerCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (ManufacturerCombo.SelectedItem is not string manufacturer) return;
        StoreActiveSwapIqProfile();
        StoreActiveBiasTeeProfile();
        _selectedManufacturer = manufacturer;
        _initializing = true;
        var models = SdrReceiverCatalog.ForManufacturer(manufacturer);
        ModelCombo.ItemsSource = models;
        ModelCombo.DisplayMemberPath = "Model";
        var current = models.FirstOrDefault(model => model.Id == _selectedModelId) ?? models[0];
        ModelCombo.SelectedItem = current;
        _selectedModelId = current.Id;
        _initializing = false;
        OnReceiverModelChanged();
    }

    private void ModelCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (ModelCombo.SelectedItem is not SdrReceiverModel model) return;
        StoreActiveSwapIqProfile();
        StoreActiveBiasTeeProfile();
        _selectedModelId = model.Id;
        OnReceiverModelChanged();
    }

    private void OnReceiverModelChanged()
    {
        var wasRunning = _running;
        if (wasRunning) StopReceiver(showToast: false);
        var model = SdrReceiverCatalog.Get(_selectedModelId);
        var modelSupportsRtl = model.Backend == SdrBackendKind.RtlSdr;
        _usbTransferSupported = modelSupportsRtl;
        _tunerFilterBandwidthSupported = modelSupportsRtl;
        _upconverterSupported = modelSupportsRtl;
        if (!modelSupportsRtl && _upconverterEnabled)
        {
            _engine.SetUpconverter(false, _upconverterLoHz, _upconverterMode);
            _upconverterEnabled = false;
            _initializing = true;
            UpconverterSwitch.IsChecked = false;
            _initializing = false;
        }
        TunerInfoText.Text = $"{model.Model} · {model.Notes}";
        DirectSamplingCombo.IsEnabled = modelSupportsRtl && !_upconverterEnabled;
        DirectSamplingCombo.ToolTip = _upconverterEnabled
            ? "Direct sampling is bypassed while the virtual upconverter is enabled"
            : modelSupportsRtl
                ? "RTL-SDR direct sampling: Off, I, Q, or Auto (Q branch below 24 MHz)"
                : "Direct sampling is only available on RTL-SDR receivers";
        RefreshDevices(showToast: true);
        SwitchReceiverProfileSwap();
        UpdateUsbBufferUi();
        UpdateSoapyStreamArgsUi();
        UpdateGainTableUi();
        UpdateTunerFilterBandwidthUi();
        UpdateUpconverterUi();
        UpdateSensorsUi();
        UpdateGpioUi();
        if (wasRunning && _devices.Count > 0 && _selectedDeviceIndex >= 0)
        {
            StartReceiver();
        }
        else
        {
            UpdateUiState();
        }
    }

    private void DirectSamplingCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (_upconverterEnabled)
        {
            _directSamplingMode = DirectSamplingMode.Off;
            _initializing = true;
            DirectSamplingCombo.SelectedIndex = 0;
            _initializing = false;
            ShowToast("Direct sampling is bypassed while the virtual upconverter is enabled.", error: true);
            return;
        }

        if (DirectSamplingCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        _directSamplingMode = tag switch
        {
            "i" => DirectSamplingMode.I,
            "q" => DirectSamplingMode.Q,
            "auto" => DirectSamplingMode.Auto,
            _ => DirectSamplingMode.Off,
        };
        var label = tag switch
        {
            "i" => "I",
            "q" => "Q",
            "auto" => "Auto",
            _ => "Off",
        };
        var applied = _engine.SetDirectSampling(_directSamplingMode);
        Display.MinFrequencyHz = MinFrequency;
        if (!applied)
        {
            ShowToast("Direct sampling is not supported by this receiver or librtlsdr build.", error: true);
        }
        else
        {
            ShowToast($"Direct sampling: {label}");
        }

        if (_currentVfo < MinFrequency)
        {
            ApplyTuneTo(MinFrequency);
        }
    }

    private void OffsetTuningSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _offsetTuningEnabled = OffsetTuningSwitch.IsChecked == true;
        _offsetTuningHz = OffsetTuningSlider.Value * 1000.0;
        UpdateOffsetTuningLabel();
        _engine.SetOffsetTuning(_offsetTuningEnabled, _offsetTuningHz);
        ShowToast(_offsetTuningEnabled
            ? $"Offset tuning: {OffsetTuningValue.Text}"
            : "Offset tuning off");
    }

    private void OffsetTuningSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _offsetTuningHz = OffsetTuningSlider.Value * 1000.0;
        UpdateOffsetTuningLabel();
        _engine.SetOffsetTuning(_offsetTuningEnabled, _offsetTuningHz);
    }

    private void UpdateOffsetTuningLabel()
    {
        OffsetTuningValue.Text = $"{OffsetTuningSlider.Value:0} kHz";
    }

    private void DcOffsetModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (DcOffsetModeCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        _dcOffsetMode = tag switch
        {
            "Auto" => DcOffsetMode.Auto,
            "Manual" => DcOffsetMode.Manual,
            _ => DcOffsetMode.Off,
        };
        _dcOffsetAppliedI = 0.0;
        _dcOffsetAppliedQ = 0.0;
        UpdateDcOffsetUi();
        _engine.SetDcOffset(_dcOffsetMode, _dcOffsetManualI, _dcOffsetManualQ);
        ShowToast(_dcOffsetMode switch
        {
            DcOffsetMode.Auto => "DC offset: automatic",
            DcOffsetMode.Manual => "DC offset: manual",
            _ => "DC offset: off",
        });
    }

    private void DcOffsetManualSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _dcOffsetManualI = DcOffsetPolicy.NormalizeManualOffset(DcOffsetISlider.Value);
        _dcOffsetManualQ = DcOffsetPolicy.NormalizeManualOffset(DcOffsetQSlider.Value);
        UpdateDcOffsetUi();
        _engine.SetDcOffset(_dcOffsetMode, _dcOffsetManualI, _dcOffsetManualQ);
    }

    private void UpdateDcOffsetUi()
    {
        if (DcOffsetModeCombo == null || DcOffsetManualPanel == null) return;
        DcOffsetManualPanel.Visibility = _dcOffsetMode == DcOffsetMode.Manual ? Visibility.Visible : Visibility.Collapsed;
        if (DcOffsetIValue != null) DcOffsetIValue.Text = FormatSignedDcOffset(_dcOffsetManualI);
        if (DcOffsetQValue != null) DcOffsetQValue.Text = FormatSignedDcOffset(_dcOffsetManualQ);
        if (DcOffsetSummaryText == null) return;
        var text = _dcOffsetMode switch
        {
            DcOffsetMode.Auto => _running
                ? $"DC offset: Auto · I {FormatSignedDcOffset(_dcOffsetAppliedI)} Q {FormatSignedDcOffset(_dcOffsetAppliedQ)} codes"
                : "DC offset: Auto (estimates I/Q bias)",
            DcOffsetMode.Manual => $"DC offset: Manual · I {FormatSignedDcOffset(_dcOffsetManualI)} Q {FormatSignedDcOffset(_dcOffsetManualQ)} codes",
            _ => "DC offset: Off",
        };
        if (!string.Equals(DcOffsetSummaryText.Text, text, StringComparison.Ordinal))
        {
            DcOffsetSummaryText.Text = text;
        }
    }

    private void IqImbalanceSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _iqImbalanceEnabled = IqImbalanceSwitch.IsChecked == true;
        UpdateIqImbalanceUi();
        if (_running)
        {
            _engine.SetIqImbalance(_iqImbalanceEnabled, _iqImbalanceAmplitudeDb, _iqImbalancePhaseDeg);
            ClearSpectrumHistory();
        }
        ShowToast(_iqImbalanceEnabled ? "I/Q imbalance correction on" : "I/Q imbalance correction off");
    }

    private void IqImbalanceSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _iqImbalanceAmplitudeDb = IqImbalancePolicy.NormalizeAmplitudeDb(IqImbalanceAmplitudeSlider.Value);
        _iqImbalancePhaseDeg = IqImbalancePolicy.NormalizePhaseDeg(IqImbalancePhaseSlider.Value);
        UpdateIqImbalanceUi();
        if (_running)
        {
            _engine.SetIqImbalance(_iqImbalanceEnabled, _iqImbalanceAmplitudeDb, _iqImbalancePhaseDeg);
        }
    }

    private void UpdateIqImbalanceUi()
    {
        if (IqImbalancePanel == null || IqImbalanceSwitch == null) return;
        IqImbalancePanel.IsEnabled = _iqImbalanceEnabled;
        if (IqImbalanceAmplitudeValue != null) IqImbalanceAmplitudeValue.Text = IqImbalancePolicy.FormatAmplitudeDb(_iqImbalanceAmplitudeDb);
        if (IqImbalancePhaseValue != null) IqImbalancePhaseValue.Text = IqImbalancePolicy.FormatPhaseDeg(_iqImbalancePhaseDeg);
        if (IqImbalanceHint == null) return;
        var text = _iqImbalanceEnabled
            ? $"I/Q imbalance: on · amplitude {IqImbalancePolicy.FormatAmplitudeDb(_iqImbalanceAmplitudeDb)}, phase {IqImbalancePolicy.FormatPhaseDeg(_iqImbalancePhaseDeg)} (Q corrected against I)"
            : "I/Q imbalance: off";
        if (!string.Equals(IqImbalanceHint.Text, text, StringComparison.Ordinal))
        {
            IqImbalanceHint.Text = text;
        }
    }

    private void UpdateGpioUi()
    {
        if (GpioInfoText == null || GpioPanel == null || GpioBandSwitch == null || GpioBandMapButton == null) return;
        var model = SdrReceiverCatalog.Get(_selectedModelId);
        var soapyModel = model.Backend == SdrBackendKind.SoapySdr;
        GpioBandSwitch.IsEnabled = soapyModel;
        GpioBandMapButton.IsEnabled = soapyModel;
        GpioPanel.IsEnabled = _running && _gpioSupported && _gpioBanks.Length > 0;

        if (!soapyModel)
        {
            SetGpioInfoText("GPIO: available on SoapySDR receivers with GPIO banks.");
        }
        else if (!_running)
        {
            SetGpioInfoText("GPIO: start receiver to read SoapySDR GPIO banks.");
        }
        else if (!_gpioSupported)
        {
            SetGpioInfoText("GPIO: this receiver reports no GPIO banks.");
        }
        else if (_gpioBanks.Length == 0)
        {
            SetGpioInfoText("GPIO: banks reported but no state is readable.");
        }
        else
        {
            SetGpioInfoText($"GPIO: {_gpioBanks.Length} bank{(_gpioBanks.Length == 1 ? string.Empty : "s")} available.");
        }

        if (_gpioBanks.Length > 0)
        {
            var names = _gpioBanks.Select(bank => bank.Name).ToArray();
            var currentNames = GpioBankCombo.ItemsSource as string[];
            if (currentNames == null || !currentNames.SequenceEqual(names, StringComparer.OrdinalIgnoreCase))
            {
                _updatingGpioInputs = true;
                GpioBankCombo.ItemsSource = names;
                _updatingGpioInputs = false;
            }

            if (string.IsNullOrWhiteSpace(_gpioSelectedBank) ||
                !names.Contains(_gpioSelectedBank, StringComparer.OrdinalIgnoreCase))
            {
                _gpioSelectedBank = names[0];
                _gpioInputsDirty = false;
            }
            else
            {
                _gpioSelectedBank = names.First(name => string.Equals(name, _gpioSelectedBank, StringComparison.OrdinalIgnoreCase));
            }

            _updatingGpioInputs = true;
            if (!string.Equals(GpioBankCombo.SelectedItem as string, _gpioSelectedBank, StringComparison.OrdinalIgnoreCase))
            {
                GpioBankCombo.SelectedItem = _gpioSelectedBank;
            }
            _updatingGpioInputs = false;

            if (!_gpioInputsDirty)
            {
                LoadSelectedGpioBankIntoBoxes(force: false);
            }
        }
        else
        {
            _updatingGpioInputs = true;
            GpioBankCombo.ItemsSource = null;
            GpioBankCombo.SelectedItem = null;
            _updatingGpioInputs = false;
            _gpioSelectedBank = string.Empty;
            if (!_gpioInputsDirty)
            {
                _updatingGpioInputs = true;
                GpioDirectionBox.Text = "0x0";
                GpioValueBox.Text = "0x0";
                _updatingGpioInputs = false;
            }
        }

        UpdateGpioSummary();
    }

    private void LoadSelectedGpioBankIntoBoxes(bool force)
    {
        var bank = GpioPolicy.FindBank(_gpioBanks, _gpioSelectedBank);
        if (bank == null) return;
        if (!force && (GpioDirectionBox.IsKeyboardFocusWithin || GpioValueBox.IsKeyboardFocusWithin)) return;
        if (!force && _gpioInputsDirty) return;

        var directionText = GpioPolicy.FormatMask(bank.DirectionMask);
        var valueText = GpioPolicy.FormatMask(bank.OutputMask);
        _updatingGpioInputs = true;
        if (force || !string.Equals(GpioDirectionBox.Text, directionText, StringComparison.OrdinalIgnoreCase))
        {
            GpioDirectionBox.Text = directionText;
        }

        if (force || !string.Equals(GpioValueBox.Text, valueText, StringComparison.OrdinalIgnoreCase))
        {
            GpioValueBox.Text = valueText;
        }

        _updatingGpioInputs = false;
        _gpioInputsDirty = false;
    }

    private void UpdateGpioSummary()
    {
        if (GpioSummaryText == null) return;
        var parts = new List<string>();
        var bank = GpioPolicy.FindBank(_gpioBanks, _gpioSelectedBank);
        if (bank != null)
        {
            parts.Add($"GPIO {bank.Name}: dir {GpioPolicy.FormatMask(bank.DirectionMask)}, out {GpioPolicy.FormatMask(bank.OutputMask)}");
        }

        if (!_gpioBandSwitchingEnabled)
        {
            parts.Add("Band switching: off");
        }
        else
        {
            var activeBand = GetActiveCalibrationBand();
            var mapping = activeBand == null ? null : GpioBandStore.GetMapping(_gpioBandMappings, activeBand.Name);
            if (_gpioBandMappings.Count == 0)
            {
                parts.Add("Band switching: on, no band mappings");
            }
            else if (activeBand == null)
            {
                parts.Add("Band switching: on, outside band presets (mapped banks = 0)");
            }
            else if (mapping == null)
            {
                parts.Add($"Band switching: on, {activeBand.Name} unmapped (mapped banks = 0)");
            }
            else
            {
                parts.Add($"Band switching: on, {activeBand.Name} -> {mapping.Bank} = {GpioPolicy.FormatMask(mapping.Value)}");
            }
        }

        var text = string.Join(Environment.NewLine, parts);
        if (!string.Equals(GpioSummaryText.Text, text, StringComparison.Ordinal))
        {
            GpioSummaryText.Text = text;
        }
    }

    private void SetGpioInfoText(string text)
    {
        if (!string.Equals(GpioInfoText.Text, text, StringComparison.Ordinal))
        {
            GpioInfoText.Text = text;
        }
    }

    private static bool GpioBanksEqual(SdrGpioBank[] left, SdrGpioBank[] right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left.Length != right.Length) return false;
        for (var i = 0; i < left.Length; i++)
        {
            if (!string.Equals(left[i].Name, right[i].Name, StringComparison.Ordinal) ||
                left[i].DirectionMask != right[i].DirectionMask ||
                left[i].OutputMask != right[i].OutputMask)
            {
                return false;
            }
        }

        return true;
    }

    private void GpioInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updatingGpioInputs) return;
        _gpioInputsDirty = true;
    }

    private void GpioBankCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingGpioInputs || _initializing) return;
        if (GpioBankCombo.SelectedItem is not string bankName || string.IsNullOrWhiteSpace(bankName)) return;
        _gpioSelectedBank = bankName;
        _gpioInputsDirty = false;
        LoadSelectedGpioBankIntoBoxes(force: true);
        UpdateGpioSummary();
    }

    private void GpioBandSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _gpioBandSwitchingEnabled = GpioBandSwitch.IsChecked == true;
        _gpioLastAppliedSignature = string.Empty;
        _gpioAutoErrorShown = false;
        if (_gpioBandSwitchingEnabled)
        {
            ApplyBandGpio(force: true);
        }

        UpdateGpioSummary();
        SaveSettings();
    }

    private void GpioApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_running || !_gpioSupported || string.IsNullOrWhiteSpace(_gpioSelectedBank))
        {
            ShowToast("Start a SoapySDR receiver with GPIO banks first.", error: true);
            return;
        }

        if (!GpioPolicy.TryParseMask(GpioDirectionBox.Text, out var directionMask))
        {
            ShowToast("Enter a valid direction mask (decimal, 0x hex, or 0b binary).", error: true);
            GpioDirectionBox.Focus();
            GpioDirectionBox.SelectAll();
            return;
        }

        if (!GpioPolicy.TryParseMask(GpioValueBox.Text, out var value))
        {
            ShowToast("Enter a valid output value (decimal, 0x hex, or 0b binary).", error: true);
            GpioValueBox.Focus();
            GpioValueBox.SelectAll();
            return;
        }

        var bankName = _gpioSelectedBank;
        if (!_engine.SetGpioDirection(bankName, directionMask))
        {
            ShowToast($"GPIO direction write failed for bank {bankName}.", error: true);
            return;
        }

        if (!_engine.WriteGpio(bankName, value))
        {
            ShowToast($"GPIO output write failed for bank {bankName}.", error: true);
            return;
        }

        _gpioDirections[bankName] = directionMask;
        _gpioLastAppliedSignature = string.Empty;
        _gpioAutoErrorShown = false;
        _gpioInputsDirty = false;
        SaveSettings();
        var status = _engine.GetStatus();
        _gpioSupported = status.GpioSupported;
        _gpioBanks = status.GpioBanks;
        UpdateGpioUi();
        ShowToast($"GPIO {bankName}: dir {GpioPolicy.FormatMask(directionMask)}, out {GpioPolicy.FormatMask(value)}");
    }

    private void GpioBandMapButton_Click(object sender, RoutedEventArgs e)
    {
        var band = GetActiveCalibrationBand();
        var result = GpioBandDialog.Show(
            this,
            _bandPresets,
            _gpioBandMappings,
            _gpioBanks.Select(bank => bank.Name).ToArray(),
            band?.Name);
        if (result == null) return;
        _gpioBandMappings = result;
        _gpioLastAppliedSignature = string.Empty;
        _gpioAutoErrorShown = false;
        if (_gpioBandSwitchingEnabled)
        {
            ApplyBandGpio(force: true);
        }

        UpdateGpioSummary();
        SaveSettings();
        ShowToast("Band GPIO mapping updated");
    }

    private void ApplyBandGpio(bool force = false)
    {
        if (!_running || !_gpioSupported || !_gpioBandSwitchingEnabled) return;
        if (_gpioBandMappings.Count == 0) return;

        var activeBand = GetActiveCalibrationBand();
        var mapping = activeBand == null ? null : GpioBandStore.GetMapping(_gpioBandMappings, activeBand.Name);
        var banks = _gpioBandMappings.Values
            .Select(item => GpioBandStore.NormalizeBankName(item.Bank))
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (banks.Length == 0) return;

        var targets = new List<(string Bank, uint Direction, uint Value)>(banks.Length);
        foreach (var bank in banks)
        {
            if (!GpioDirectionStore.TryGetDirection(_gpioDirections, bank, out var direction))
            {
                direction = GpioBandStore.InferDirectionMask(_gpioBandMappings, bank);
            }

            var value = mapping != null && string.Equals(bank, mapping.Bank, StringComparison.OrdinalIgnoreCase)
                ? mapping.Value
                : 0u;
            targets.Add((bank, direction, value));
        }

        var signature = "band|" + string.Join(";", targets.Select(target => $"{target.Bank.ToLowerInvariant()}:{target.Direction}:{target.Value}"));
        if (!force && string.Equals(signature, _gpioLastAppliedSignature, StringComparison.Ordinal)) return;
        _gpioLastAppliedSignature = signature;

        var orderedTargets = targets
            .OrderBy(target => mapping != null && string.Equals(target.Bank, mapping.Bank, StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .ThenBy(target => target.Bank, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var hadError = false;
        foreach (var target in orderedTargets)
        {
            if (!_engine.SetGpioDirection(target.Bank, target.Direction))
            {
                hadError = true;
                ShowGpioAutoError($"Band GPIO: could not set direction on {target.Bank}.");
                continue;
            }

            if (!_engine.WriteGpio(target.Bank, target.Value))
            {
                hadError = true;
                ShowGpioAutoError($"Band GPIO: could not write {target.Bank}.");
            }
        }

        if (!hadError) _gpioAutoErrorShown = false;
    }

    private void ShowGpioAutoError(string message)
    {
        if (_gpioAutoErrorShown) return;
        _gpioAutoErrorShown = true;
        ShowToast(message, error: true);
    }

    private void UpdateSensorsUi()
    {
        if (SensorInfoText == null) return;
        var model = SdrReceiverCatalog.Get(_selectedModelId);
        if (model.Backend != SdrBackendKind.SoapySdr)
        {
            SetSensorInfoText("Sensors: available on SoapySDR receivers.");
            return;
        }
        if (!_running)
        {
            SetSensorInfoText("Sensors: start receiver to read SoapySDR sensors.");
            return;
        }
        if (!_sensorsSupported)
        {
            SetSensorInfoText("Sensors: not supported by this receiver.");
            return;
        }
        if (_sensors.Length == 0)
        {
            SetSensorInfoText("Sensors: none reported by this receiver.");
            return;
        }
        SetSensorInfoText("Sensors:" + Environment.NewLine + string.Join(Environment.NewLine, _sensors.Select(SensorPolicy.FormatLine)));
    }

    private void SetSensorInfoText(string text)
    {
        if (!string.Equals(SensorInfoText.Text, text, StringComparison.Ordinal))
        {
            SensorInfoText.Text = text;
        }
    }

    private static bool SensorsEqual(SdrSensor[] left, SdrSensor[] right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left.Length != right.Length) return false;
        for (var i = 0; i < left.Length; i++)
        {
            if (!string.Equals(left[i].Name, right[i].Name, StringComparison.Ordinal) ||
                !string.Equals(left[i].Value, right[i].Value, StringComparison.Ordinal) ||
                left[i].Channel != right[i].Channel)
            {
                return false;
            }
        }
        return true;
    }

    private static string FormatSignedDcOffset(double value) =>
        Math.Abs(value) < 0.05 ? "0.0" : value.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture);

    private void AgcCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (AgcCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        _agcMode = tag switch
        {
            "off" => AgcMode.Off,
            "fast" => AgcMode.Fast,
            "slow" => AgcMode.Slow,
            _ => AgcMode.Medium,
        };
        if (_agcMode != AgcMode.Off)
        {
            var preset = AgcPolicy.Preset(_agcMode);
            _agcTargetLevelPercent = AgcPolicy.NormalizeTargetPercent(preset.TargetRms * 100.0);
            _agcAttackMs = preset.AttackMs;
            _agcReleaseMs = preset.ReleaseMs;
            _agcDecayMs = preset.DecayMs;
            UpdateAgcSettingsUi();
        }

        if (_running)
        {
            _engine.SetAgcMode(_agcMode);
            if (_agcMode != AgcMode.Off)
            {
                _engine.SetAgcSettings(_agcTargetLevelPercent, _agcAttackMs, _agcReleaseMs, _agcDecayMs);
            }
        }
    }

    private void PopulateClockSourceCombo(IReadOnlyList<string> sources, string current, bool supported)
    {
        ClockSourceCombo.Items.Clear();
        if (sources.Count == 0)
        {
            ClockSourceCombo.Items.Add(new ComboBoxItem { Content = "Internal", Tag = "Internal" });
            ClockSourceCombo.SelectedIndex = 0;
            ClockSourceCombo.IsEnabled = false;
            ClockSourceCombo.ToolTip = "Clock source selection is not available for this receiver";
            return;
        }

        var selectedIndex = 0;
        for (var i = 0; i < sources.Count; i++)
        {
            ClockSourceCombo.Items.Add(new ComboBoxItem { Content = sources[i], Tag = sources[i] });
            if (sources[i].Equals(current, StringComparison.OrdinalIgnoreCase))
            {
                selectedIndex = i;
            }
        }

        ClockSourceCombo.SelectedIndex = selectedIndex;
        ClockSourceCombo.IsEnabled = supported;
        ClockSourceCombo.ToolTip = "Reference clock source reported by the receiver";
    }

    private void ClockSourceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (ClockSourceCombo.SelectedItem is not ComboBoxItem { Tag: string source }) return;
        if (source.Equals(_clockSource, StringComparison.OrdinalIgnoreCase)) return;
        if (!_running)
        {
            _clockSource = source;
            return;
        }

        if (_engine.SetClockSource(source))
        {
            _clockSource = source;
            ShowToast($"Clock source: {source}");
            return;
        }

        _initializing = true;
        PopulateClockSourceCombo(_clockSources, _clockSource, _clockSourceSupported);
        _initializing = false;
        ShowToast($"Could not set clock source to {source}", error: true);
    }

    private void PopulateTimeSourceCombo(IReadOnlyList<string> sources, string current, bool supported)
    {
        TimeSourceCombo.Items.Clear();
        if (sources.Count == 0)
        {
            TimeSourceCombo.Items.Add(new ComboBoxItem { Content = "Internal", Tag = "Internal" });
            TimeSourceCombo.SelectedIndex = 0;
            TimeSourceCombo.IsEnabled = false;
            TimeSourceCombo.ToolTip = "PPS / time source selection is not available for this receiver";
            return;
        }

        var selectedIndex = 0;
        for (var i = 0; i < sources.Count; i++)
        {
            TimeSourceCombo.Items.Add(new ComboBoxItem { Content = sources[i], Tag = sources[i] });
            if (sources[i].Equals(current, StringComparison.OrdinalIgnoreCase))
            {
                selectedIndex = i;
            }
        }

        TimeSourceCombo.SelectedIndex = selectedIndex;
        TimeSourceCombo.IsEnabled = supported;
        TimeSourceCombo.ToolTip = "PPS / reference time source reported by the receiver";
    }

    private void TimeSourceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (TimeSourceCombo.SelectedItem is not ComboBoxItem { Tag: string source }) return;
        if (source.Equals(_timeSource, StringComparison.OrdinalIgnoreCase)) return;
        if (!_running)
        {
            _timeSource = source;
            return;
        }

        if (_engine.SetTimeSource(source))
        {
            _timeSource = source;
            ShowToast($"Time source: {source}");
            return;
        }

        _initializing = true;
        PopulateTimeSourceCombo(_timeSources, _timeSource, _timeSourceSupported);
        _initializing = false;
        ShowToast($"Could not set time source to {source}", error: true);
    }

    private void PopulateAntennaCombo(IReadOnlyList<string> antennas, string current, bool supported)
    {
        AntennaCombo.Items.Clear();
        if (antennas.Count == 0)
        {
            AntennaCombo.Items.Add(new ComboBoxItem { Content = "Default", Tag = string.Empty });
            AntennaCombo.SelectedIndex = 0;
            AntennaCombo.IsEnabled = false;
            AntennaCombo.ToolTip = "Antenna port selection is not available for this receiver";
            return;
        }

        var selectedIndex = 0;
        for (var i = 0; i < antennas.Count; i++)
        {
            AntennaCombo.Items.Add(new ComboBoxItem { Content = antennas[i], Tag = antennas[i] });
            if (antennas[i].Equals(current, StringComparison.OrdinalIgnoreCase))
            {
                selectedIndex = i;
            }
        }

        AntennaCombo.SelectedIndex = selectedIndex;
        AntennaCombo.IsEnabled = supported;
        AntennaCombo.ToolTip = "RX antenna port reported by the receiver";
    }

    private void AntennaCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (AntennaCombo.SelectedItem is not ComboBoxItem { Tag: string antenna } || antenna.Length == 0) return;
        if (antenna.Equals(_antenna, StringComparison.OrdinalIgnoreCase)) return;
        if (!_running)
        {
            _antenna = antenna;
            return;
        }

        if (_engine.SetAntenna(antenna))
        {
            _antenna = antenna;
            ShowToast($"Antenna port: {antenna}");
            return;
        }

        _initializing = true;
        PopulateAntennaCombo(_antennas, _antenna, _antennaSupported);
        _initializing = false;
        ShowToast($"Could not set antenna port to {antenna}", error: true);
    }

    private void UpdateDeviceOpenUi()
    {
        OpenRetriesValue.Text = _deviceOpenRetries.ToString(CultureInfo.InvariantCulture);
        OpenTimeoutValue.Text = $"{_deviceOpenTimeoutMs / 1000.0:0.0} s";
    }

    private void UsbBufferSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _usbBufferCount = RtlUsbBufferPolicy.NormalizeBufferCount((int)Math.Round(UsbBufferCountSlider.Value));
        _usbBufferSizeKb = RtlUsbBufferPolicy.NormalizeBufferSizeKb((int)Math.Round(UsbBufferSizeSlider.Value));
        UpdateUsbBufferUi();
    }

    private void UpdateUsbBufferUi()
    {
        UsbBufferCountValue.Text = _usbBufferCount.ToString(CultureInfo.InvariantCulture);
        UsbBufferSizeValue.Text = $"{_usbBufferSizeKb} KB";
        var modelSupports = SdrReceiverCatalog.Get(_selectedModelId).Backend == SdrBackendKind.RtlSdr;
        var enabled = modelSupports && _usbTransferSupported;
        UsbBufferCountSlider.IsEnabled = enabled;
        UsbBufferSizeSlider.IsEnabled = enabled;
        if (!enabled)
        {
            UsbBufferHint.Text = "USB transfer buffers are only available on RTL-SDR receivers.";
            return;
        }

        var summary = RtlUsbBufferPolicy.FormatSummary(_usbBufferCount, _usbBufferSizeKb);
        var pending = _running && (_usbBufferCount != _activeUsbBufferCount || _usbBufferSizeKb != _activeUsbBufferSizeKb);
        UsbBufferHint.Text = pending
            ? $"{summary} · restart the receiver to apply"
            : $"{summary} · applied on next Start Receiver";
    }

    private void SoapyStreamArgsBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        ApplySoapyStreamArgsFromBox();
    }

    private void SoapyStreamArgsButton_Click(object sender, RoutedEventArgs e)
    {
        ApplySoapyStreamArgsFromBox();
    }

    private void ApplySoapyStreamArgsFromBox()
    {
        var soapy = SdrReceiverCatalog.Get(_selectedModelId).Backend == SdrBackendKind.SoapySdr;
        if (!soapy)
        {
            ShowToast("SoapySDR stream arguments are only used on SoapySDR receivers.", error: true);
            return;
        }

        if (!SoapyStreamArgsPolicy.TryParseInput(SoapyStreamArgsBox.Text, out var parsed, out var error))
        {
            ShowToast(error ?? "Invalid SoapySDR stream arguments.", error: true);
            SoapyStreamArgsBox.Focus();
            SoapyStreamArgsBox.SelectAll();
            return;
        }

        _soapyStreamArgs = parsed;
        SoapyStreamArgsBox.Text = SoapyStreamArgsPolicy.Format(parsed);
        SaveSettings();
        UpdateSoapyStreamArgsUi();
        var pending = _running &&
            !SoapyStreamArgsPolicy.AreEqual(SoapyStreamArgsPolicy.ToArray(_soapyStreamArgs), _activeSoapyStreamArgs);
        if (pending)
        {
            ShowToast("Stream args saved · restart receiver to apply");
        }
        else
        {
            ShowToast(parsed.Count == 0 ? "Stream args cleared" : "Stream args saved");
        }
    }

    private void UpdateSoapyStreamArgsUi()
    {
        if (SoapyStreamArgsHint == null || SoapyStreamArgsBox == null || SoapyStreamArgsButton == null) return;
        var soapy = SdrReceiverCatalog.Get(_selectedModelId).Backend == SdrBackendKind.SoapySdr;
        SoapyStreamArgsBox.IsEnabled = soapy;
        SoapyStreamArgsButton.IsEnabled = soapy;
        if (!soapy)
        {
            SoapyStreamArgsHint.Text = "SoapySDR stream arguments are only used on SoapySDR receivers.";
            return;
        }

        var configured = SoapyStreamArgsPolicy.ToArray(_soapyStreamArgs);
        var configuredText = SoapyStreamArgsPolicy.FormatSummary(configured);
        var activeText = SoapyStreamArgsPolicy.FormatSummary(_activeSoapyStreamArgs);
        if (configured.Length == 0 && _activeSoapyStreamArgs.Length == 0)
        {
            SoapyStreamArgsHint.Text = $"Stream args: none · example {SoapyStreamArgsPolicy.Example} · applied on next Start Receiver";
            return;
        }

        if (_running && !SoapyStreamArgsPolicy.AreEqual(configured, _activeSoapyStreamArgs))
        {
            SoapyStreamArgsHint.Text = $"Configured: {configuredText} · active: {activeText} · restart the receiver to apply";
        }
        else if (_running)
        {
            SoapyStreamArgsHint.Text = $"Stream args: {activeText} · active";
        }
        else
        {
            SoapyStreamArgsHint.Text = $"Configured: {configuredText} · applied on next Start Receiver";
        }
    }

    private void SoapyModulePathsBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        ApplySoapyModuleSearchPathsFromBox();
    }

    private void SoapyModulePathsButton_Click(object sender, RoutedEventArgs e)
    {
        ApplySoapyModuleSearchPathsFromBox();
    }

    private void ApplySoapyModuleSearchPathsFromBox()
    {
        var soapy = SdrReceiverCatalog.Get(_selectedModelId).Backend == SdrBackendKind.SoapySdr;
        if (!soapy)
        {
            ShowToast("SoapySDR module search paths are only used on SoapySDR receivers.", error: true);
            return;
        }

        if (!SoapyModuleSearchPathPolicy.TryParseInput(SoapyModulePathsBox.Text, out var parsed, out var error))
        {
            ShowToast(error ?? "Invalid SoapySDR module search paths.", error: true);
            SoapyModulePathsBox.Focus();
            SoapyModulePathsBox.SelectAll();
            return;
        }

        _soapyModuleSearchPaths = parsed;
        SoapyModulePathsBox.Text = SoapyModuleSearchPathPolicy.Format(parsed);
        ApplySoapyModuleSearchPathsToEnvironment();
        SaveSettings();
        var modulesAvailable = SoapySdrNative.LoadModules(out _);
        RefreshDevices(showToast: false);
        UpdateSoapyModulePathsUi();
        if (!modulesAvailable || _lastDeviceRefreshError != null) return;

        var modules = SoapySdrNative.GetModules();
        var cleared = parsed.Count == 0;
        if (_devices.Count > 0)
        {
            ShowToast($"{(cleared ? "Module paths cleared" : "Module paths saved")} · {_devices.Count} device{(_devices.Count == 1 ? string.Empty : "s")} found");
        }
        else if (modules.Count > 0)
        {
            ShowToast($"{(cleared ? "Module paths cleared" : "Module paths saved")} · {modules.Count} module{(modules.Count == 1 ? string.Empty : "s")} found");
        }
        else
        {
            ShowToast(cleared ? "Module paths cleared" : "Module paths saved");
        }
    }

    private void ApplySoapyModuleSearchPathsToEnvironment()
    {
        SoapyModuleSearchPathPolicy.ApplyEnvironment(_originalSoapyPluginPath, _soapyModuleSearchPaths);
    }

    private void UpdateSoapyModulePathsUi()
    {
        if (SoapyModulePathsHint == null || SoapyModulePathsBox == null || SoapyModulePathsButton == null) return;
        var soapy = SdrReceiverCatalog.Get(_selectedModelId).Backend == SdrBackendKind.SoapySdr;
        SoapyModulePathsBox.IsEnabled = soapy;
        SoapyModulePathsButton.IsEnabled = soapy;
        if (!soapy)
        {
            SoapyModulePathsHint.Text = "SoapySDR module search paths are only used on SoapySDR receivers.";
            return;
        }

        var configured = SoapyModuleSearchPathPolicy.Normalize(_soapyModuleSearchPaths);
        var configuredText = SoapyModuleSearchPathPolicy.FormatSummary(configured);
        var active = SoapySdrNative.GetModuleSearchPaths();
        var modules = SoapySdrNative.GetModules();
        var missing = SoapyModuleSearchPathPolicy.CountMissingFolders(configured);
        var missingText = missing > 0 ? $" · {missing} folder{(missing == 1 ? string.Empty : "s")} not found" : string.Empty;
        if (configured.Count == 0)
        {
            SoapyModulePathsHint.Text = active.Count == 0
                ? "Module paths: none · SoapySDR module search paths unavailable (SoapySDR.dll not loaded)"
                : $"Module paths: none · active: {active.Count} path{(active.Count == 1 ? string.Empty : "s")}, {modules.Count} module{(modules.Count == 1 ? string.Empty : "s")}";
            return;
        }

        SoapyModulePathsHint.Text = active.Count == 0
            ? $"Configured: {configuredText}{missingText} · active search paths unavailable"
            : $"Configured: {configuredText}{missingText} · active: {active.Count} path{(active.Count == 1 ? string.Empty : "s")}, {modules.Count} module{(modules.Count == 1 ? string.Empty : "s")}";
    }

    private void TunerFilterBandwidthCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (TunerFilterBandwidthCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        var mode = tag switch
        {
            "narrow" => TunerFilterBandwidthMode.Narrow,
            "medium" => TunerFilterBandwidthMode.Medium,
            "wide" => TunerFilterBandwidthMode.Wide,
            _ => TunerFilterBandwidthMode.Auto,
        };
        if (mode == _tunerFilterBandwidth) return;
        if (!_running)
        {
            _tunerFilterBandwidth = mode;
            UpdateTunerFilterBandwidthUi();
            return;
        }

        if (_engine.SetTunerFilterBandwidth(mode))
        {
            _tunerFilterBandwidth = mode;
            ShowToast($"Tuner IF filter: {TunerFilterBandwidthPolicy.Label(mode)}");
            return;
        }

        _initializing = true;
        TunerFilterBandwidthCombo.SelectedIndex = _tunerFilterBandwidth switch
        {
            TunerFilterBandwidthMode.Narrow => 1,
            TunerFilterBandwidthMode.Medium => 2,
            TunerFilterBandwidthMode.Wide => 3,
            _ => 0,
        };
        _initializing = false;
        UpdateTunerFilterBandwidthUi();
        ShowToast("Could not set the tuner IF filter; this receiver or tuner does not support it.", error: true);
    }

    private void UpdateTunerFilterBandwidthUi()
    {
        if (TunerFilterBandwidthCombo == null) return;
        var wasInitializing = _initializing;
        _initializing = true;
        TunerFilterBandwidthCombo.SelectedIndex = _tunerFilterBandwidth switch
        {
            TunerFilterBandwidthMode.Narrow => 1,
            TunerFilterBandwidthMode.Medium => 2,
            TunerFilterBandwidthMode.Wide => 3,
            _ => 0,
        };
        _initializing = wasInitializing;
        var modelSupports = SdrReceiverCatalog.Get(_selectedModelId).Backend == SdrBackendKind.RtlSdr;
        var enabled = modelSupports && _tunerFilterBandwidthSupported;
        TunerFilterBandwidthCombo.IsEnabled = enabled;
        TunerFilterBandwidthCombo.ToolTip = enabled
            ? "Tuner IF filter bandwidth; Auto follows the sample rate"
            : "Tuner IF filter selection is only available on supported RTL-SDR tuners (R820T, R828D, E4000)";
    }


    private void UpconverterSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        var enabled = UpconverterSwitch.IsChecked == true;
        if (enabled && _upconverterMode == UpconverterMode.Difference && !UpconverterPolicy.SupportsDifferenceMode(_upconverterLoHz))
        {
            RevertUpconverterSwitch();
            ShowToast("LO must be at least 24.500 MHz for LO - RF (difference) mode.", error: true);
            return;
        }

        if (!_engine.SetUpconverter(enabled, _upconverterLoHz, _upconverterMode))
        {
            RevertUpconverterSwitch();
            ShowToast(enabled && _upconverterMode == UpconverterMode.Difference && !UpconverterPolicy.SupportsDifferenceMode(_upconverterLoHz)
                ? "LO must be at least 24.500 MHz for LO - RF (difference) mode."
                : "The virtual upconverter is only available on RTL-SDR receivers.", error: true);
            return;
        }

        _upconverterEnabled = enabled;
        if (enabled)
        {
            _directSamplingMode = DirectSamplingMode.Off;
            _initializing = true;
            DirectSamplingCombo.SelectedIndex = 0;
            DirectSamplingCombo.IsEnabled = false;
            _initializing = false;
        }

        UpdateUpconverterUi();
        ShowToast(enabled
            ? $"Virtual upconverter on: {UpconverterPolicy.Label(_upconverterMode)}, LO {UpconverterPolicy.FormatLoMhz(_upconverterLoHz)} MHz (external upconverter required for HF)"
            : "Virtual upconverter off");
    }

    private void RevertUpconverterSwitch()
    {
        _initializing = true;
        UpconverterSwitch.IsChecked = _upconverterEnabled;
        _initializing = false;
        UpdateUpconverterUi();
    }

    private void UpconverterModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (UpconverterModeCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        var mode = tag == "difference" ? UpconverterMode.Difference : UpconverterMode.Sum;
        if (mode == _upconverterMode) return;
        if (mode == UpconverterMode.Difference && !UpconverterPolicy.SupportsDifferenceMode(_upconverterLoHz))
        {
            var wasInitializing = _initializing;
            _initializing = true;
            UpconverterModeCombo.SelectedIndex = _upconverterMode == UpconverterMode.Difference ? 1 : 0;
            _initializing = wasInitializing;
            UpdateUpconverterUi();
            ShowToast("LO must be at least 24.500 MHz for LO - RF (difference) mode.", error: true);
            return;
        }

        if (!_engine.SetUpconverter(_upconverterEnabled, _upconverterLoHz, mode))
        {
            var wasInitializing = _initializing;
            _initializing = true;
            UpconverterModeCombo.SelectedIndex = _upconverterMode == UpconverterMode.Difference ? 1 : 0;
            _initializing = wasInitializing;
            UpdateUpconverterUi();
            ShowToast("The virtual upconverter is only available on RTL-SDR receivers.", error: true);
            return;
        }

        _upconverterMode = mode;
        if (_running) ClearSpectrumHistory();
        UpdateUpconverterUi();
        ShowToast($"Upconverter mixing: {UpconverterPolicy.Label(_upconverterMode)}");
    }

    private void UpconverterLoBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyUpconverterLo();
            e.Handled = true;
        }
    }

    private void UpconverterLoButton_Click(object sender, RoutedEventArgs e) => ApplyUpconverterLo();

    private void ApplyUpconverterLo()
    {
        if (!UpconverterPolicy.TryParseLoMhz(UpconverterLoBox.Text, out var loHz))
        {
            UpconverterLoBox.Text = UpconverterPolicy.FormatLoMhz(_upconverterLoHz);
            ShowToast("Upconverter LO must be between 10.000 and 1500.000 MHz.", error: true);
            return;
        }

        if (_upconverterMode == UpconverterMode.Difference && !UpconverterPolicy.SupportsDifferenceMode(loHz))
        {
            UpconverterLoBox.Text = UpconverterPolicy.FormatLoMhz(_upconverterLoHz);
            ShowToast("LO must be at least 24.500 MHz for LO - RF (difference) mode.", error: true);
            return;
        }

        if (!_engine.SetUpconverter(_upconverterEnabled, loHz, _upconverterMode))
        {
            UpconverterLoBox.Text = UpconverterPolicy.FormatLoMhz(_upconverterLoHz);
            ShowToast("The virtual upconverter is only available on RTL-SDR receivers.", error: true);
            return;
        }

        _upconverterLoHz = loHz;
        UpconverterLoBox.Text = UpconverterPolicy.FormatLoMhz(_upconverterLoHz);
        UpdateUpconverterUi();
        ShowToast(_upconverterEnabled
            ? $"Upconverter LO: {UpconverterPolicy.FormatLoMhz(_upconverterLoHz)} MHz ({UpconverterPolicy.FormatMode(_upconverterMode)})"
            : $"Upconverter LO saved: {UpconverterPolicy.FormatLoMhz(_upconverterLoHz)} MHz ({UpconverterPolicy.FormatMode(_upconverterMode)})");
    }

    private void UpdateUpconverterUi()
    {
        if (UpconverterSwitch == null || UpconverterLoBox == null || UpconverterLoButton == null || UpconverterHint == null || UpconverterModeCombo == null) return;
        var modelSupports = SdrReceiverCatalog.Get(_selectedModelId).Backend == SdrBackendKind.RtlSdr;
        var supported = modelSupports && _upconverterSupported;
        UpconverterSwitch.IsEnabled = supported;
        UpconverterLoBox.IsEnabled = supported;
        UpconverterLoButton.IsEnabled = supported;
        UpconverterModeCombo.IsEnabled = supported;
        var modeIndex = _upconverterMode == UpconverterMode.Difference ? 1 : 0;
        if (UpconverterModeCombo.SelectedIndex != modeIndex)
        {
            var wasInitializing = _initializing;
            _initializing = true;
            UpconverterModeCombo.SelectedIndex = modeIndex;
            _initializing = wasInitializing;
        }
        if (!supported)
        {
            UpconverterHint.Text = "Virtual upconverter is only available on RTL-SDR receivers.";
            UpconverterSwitch.ToolTip = "Virtual upconverter is only available on RTL-SDR receivers";
            return;
        }

        DirectSamplingCombo.IsEnabled = modelSupports && !_upconverterEnabled;
        DirectSamplingCombo.ToolTip = _upconverterEnabled
            ? "Direct sampling is bypassed while the virtual upconverter is enabled"
            : "RTL-SDR direct sampling: Off, I, Q, or Auto (Q branch below 24 MHz)";
        Display.MinFrequencyHz = MinFrequency;
        var loText = UpconverterPolicy.FormatLoMhz(_upconverterLoHz);
        var modeText = UpconverterPolicy.FormatMode(_upconverterMode);
        var invertedText = UpconverterPolicy.InvertsSpectrum(_upconverterMode) ? ", spectrum inverted" : string.Empty;
        var rangeText = UpconverterPolicy.FormatRangeMHz(_upconverterLoHz, _upconverterMode);
        var hardwareText = _running && _hardwareCenterFrequency > 0
            ? $" - hardware {_hardwareCenterFrequency / 1_000_000.0:0.000} MHz"
            : string.Empty;
        UpconverterHint.Text = _upconverterEnabled
            ? $"On - {modeText}{invertedText} - LO {loText} MHz{hardwareText} - tunes {rangeText} - external upconverter required for HF"
            : $"Off - {modeText}{invertedText} - LO {loText} MHz - with upconverter tunes {rangeText} - external upconverter required for HF";
        UpconverterSwitch.ToolTip = _upconverterEnabled
            ? $"Virtual upconverter on: hardware tunes {modeText}{invertedText}"
            : $"Virtual upconverter: tune the hardware to {modeText}{invertedText}";
        if (!UpconverterLoBox.IsKeyboardFocused)
        {
            UpconverterLoBox.Text = loText;
        }
    }

    private void OpenRetriesSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _deviceOpenRetries = DeviceOpenPolicy.NormalizeRetries((int)Math.Round(OpenRetriesSlider.Value));
        UpdateDeviceOpenUi();
    }

    private void OpenTimeoutSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _deviceOpenTimeoutMs = DeviceOpenPolicy.NormalizeTimeoutMs((int)Math.Round(OpenTimeoutSlider.Value * 1000.0));
        UpdateDeviceOpenUi();
    }

    private void DeviceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (DeviceCombo.SelectedIndex < 0 || DeviceCombo.SelectedIndex >= _devices.Count) return;
        StoreActiveSwapIqProfile();
        StoreActiveBiasTeeProfile();
        var selected = _devices[DeviceCombo.SelectedIndex];
        var selectedSerial = DeviceSerialPinPolicy.NormalizeSerial(selected.Serial);
        if (_pinnedDeviceSerial.Length > 0 &&
            !string.Equals(selectedSerial, _pinnedDeviceSerial, StringComparison.OrdinalIgnoreCase))
        {
            if (selectedSerial.Length == 0)
            {
                var pinnedIndex = DeviceSerialPinPolicy.ResolveIndex(_devices, _selectedDeviceIndex, _pinnedDeviceSerial, out _);
                _selectedDeviceIndex = pinnedIndex;
                _initializing = true;
                DeviceCombo.SelectedIndex = pinnedIndex;
                _initializing = false;
                DevicePillText.Text = pinnedIndex >= 0 ? _devices[pinnedIndex].DisplayName : $"Pinned serial {_pinnedDeviceSerial} not found";
                UpdateDeviceSerialPinUi();
                ShowToast("Selected device does not report a serial number; keeping the pinned serial.", error: true);
                return;
            }

            _pinnedDeviceSerial = selectedSerial;
            UpdateDeviceSerialPinUi();
            SaveSettings();
            ShowToast($"Device pinned to serial {_pinnedDeviceSerial}");
        }

        _selectedDeviceIndex = DeviceCombo.SelectedIndex;
        DevicePillText.Text = _devices[_selectedDeviceIndex].DisplayName;
        SwitchReceiverProfileSwap();
        if (_running)
        {
            RestartReceiver();
        }
    }

    private void DeviceSerialPinSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        if (DeviceSerialPinSwitch.IsChecked == true)
        {
            var selected = _selectedDeviceIndex >= 0 && _selectedDeviceIndex < _devices.Count
                ? _devices[_selectedDeviceIndex]
                : null;
            var serial = DeviceSerialPinPolicy.NormalizeSerial(selected?.Serial);
            if (selected == null || serial.Length == 0)
            {
                _initializing = true;
                DeviceSerialPinSwitch.IsChecked = false;
                _initializing = false;
                UpdateDeviceSerialPinUi();
                ShowToast(selected == null
                    ? "Select a connected device before pinning its serial."
                    : "Selected device does not report a serial number.", error: true);
                return;
            }

            StoreActiveSwapIqProfile();
        StoreActiveBiasTeeProfile();
            _pinnedDeviceSerial = serial;
            UpdateDeviceSerialPinUi();
            SaveSettings();
            SwitchReceiverProfileSwap();
            ShowToast($"Device pinned to serial {serial}");
        }
        else
        {
            StoreActiveSwapIqProfile();
        StoreActiveBiasTeeProfile();
            _pinnedDeviceSerial = string.Empty;
            UpdateDeviceSerialPinUi();
            RefreshDevices(showToast: false);
            SaveSettings();
            SwitchReceiverProfileSwap();
            ShowToast("Device serial pin cleared");
        }
    }

    private void UpdateDeviceSerialPinUi()
    {
        if (DeviceSerialPinSwitch == null || DeviceSerialPinText == null) return;
        var wasInitializing = _initializing;
        _initializing = true;
        DeviceSerialPinSwitch.IsChecked = _pinnedDeviceSerial.Length > 0;
        _initializing = wasInitializing;
        if (_pinnedDeviceSerial.Length == 0)
        {
            DeviceSerialPinText.Text = "Not pinned - any matching device";
            DeviceSerialPinText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            return;
        }

        if (DeviceSerialPinPolicy.FindBySerial(_devices, _pinnedDeviceSerial) != null)
        {
            DeviceSerialPinText.Text = $"Pinned to serial {_pinnedDeviceSerial}";
            DeviceSerialPinText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        }
        else
        {
            DeviceSerialPinText.Text = $"Pinned serial {_pinnedDeviceSerial} not found";
            DeviceSerialPinText.SetResourceReference(TextBlock.ForegroundProperty, "RedBrush");
        }
    }

    private void SampleRateCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (SampleRateCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        if (tag == "custom")
        {
            CustomSampleRatePanel.Visibility = Visibility.Visible;
            CustomSampleRateBox.Text = FormatMsps(_customSampleRateHz);
            CustomSampleRateBox.Focus();
            CustomSampleRateBox.SelectAll();
            return;
        }

        CustomSampleRatePanel.Visibility = Visibility.Collapsed;
        if (!uint.TryParse(tag, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rate)) return;
        _selectedSampleRate = rate;
        if (_running)
        {
            RestartReceiver();
        }
        else
        {
            _actualSampleRate = rate;
            Display.SampleRate = rate;
            UpdateSpectrumInfo();
            UpdateUiState();
        }
    }

    private uint GetRequestedSampleRate()
    {
        if (SampleRateCombo.SelectedItem is ComboBoxItem { Tag: string tag } && tag == "custom")
        {
            return _customSampleRateHz;
        }

        return _selectedSampleRate;
    }

    private static string FormatMsps(uint rate) =>
        (rate / 1_000_000.0).ToString("0.000", CultureInfo.InvariantCulture);

    private void SelectSampleRatePreset(uint rate)
    {
        for (var i = 0; i < SampleRateCombo.Items.Count; i++)
        {
            if (SampleRateCombo.Items[i] is ComboBoxItem { Tag: string tag } &&
                uint.TryParse(tag, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) &&
                value == rate)
            {
                SampleRateCombo.SelectedIndex = i;
                return;
            }
        }
    }

    private void CustomSampleRateButton_Click(object sender, RoutedEventArgs e) => ApplyCustomSampleRate();

    private void CustomSampleRateBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyCustomSampleRate();
            e.Handled = true;
        }
    }

    private void ApplyCustomSampleRate()
    {
        var text = CustomSampleRateBox.Text.Trim();
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var msps) ||
            double.IsNaN(msps) || double.IsInfinity(msps))
        {
            ShowToast("Enter a custom sample rate in MS/s, e.g. 1.800", error: true);
            return;
        }

        var hz = (uint)Math.Round(msps * 1_000_000.0);
        if (!SampleRatePolicy.IsValidCustomRate(hz))
        {
            ShowToast("Custom sample rate must be between 0.900 and 3.200 MS/s", error: true);
            return;
        }

        _customSampleRateHz = hz;
        _selectedSampleRate = hz;
        CustomSampleRateBox.Text = FormatMsps(hz);
        if (_running)
        {
            RestartReceiver();
        }
        else
        {
            _actualSampleRate = hz;
            Display.SampleRate = hz;
            UpdateSpectrumInfo();
            UpdateUiState();
            ShowToast($"Sample rate set to {FormatMsps(hz)} MS/s");
        }
    }

    private void RefreshDevicesButton_Click(object sender, RoutedEventArgs e)
    {
        var wasRunning = _running;
        if (wasRunning) StopReceiver(showToast: false);
        RefreshDevices(showToast: true);
        if (wasRunning && _devices.Count > 0 && _selectedDeviceIndex >= 0) StartReceiver();
    }

    private void AutoGainSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _gainAuto = AutoGainSwitch.IsChecked == true;
        UpdateGainUi();
        if (!_running) return;
        _engine.SetGain(_gainAuto, _gainTenthDb);
        if (!_gainAuto && _r82xxGainStagesSupported && _r82xxGainDistribution.HasValue)
        {
            var saved = _r82xxGainDistribution.Value;
            if (!_engine.SetR82xxGainDistribution(saved.LnaIndex, saved.MixerIndex, saved.VgaIndex))
            {
                _r82xxGainDistribution = null;
            }
        }

        RefreshGainStatusFromEngine();
    }

    private void GainSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingGainSlider || _gainAuto) return;
        var index = (int)Math.Round(GainSlider.Value);
        if (index >= 0 && index < _tunerGains.Length)
        {
            _gainTenthDb = _tunerGains[index];
        }

        _r82xxGainDistribution = null;
        UpdateGainUi();
        if (!_running) return;
        _engine.SetGain(false, _gainTenthDb);
        RefreshGainStatusFromEngine();
    }

    private void RefreshGainStatusFromEngine()
    {
        if (!_running) return;
        var status = _engine.GetStatus();
        _gainAuto = status.GainAuto;
        _gainTenthDb = status.GainTenthDb;
        _tunerGains = status.TunerGainsTenthDb;
        _builtInTunerGains = status.BuiltInTunerGainsTenthDb;
        _gainStagesSupported = status.GainStagesSupported;
        _gainStages = status.GainStages;
        _r82xxGainStagesSupported = status.R82xxGainStagesSupported;
        _r82xxLnaIndex = status.R82xxLnaIndex;
        _r82xxMixerIndex = status.R82xxMixerIndex;
        _r82xxVgaIndex = status.R82xxVgaIndex;
        if (_tunerGains.Length > 0)
        {
            _updatingGainSlider = true;
            GainSlider.Minimum = 0;
            GainSlider.Maximum = _tunerGains.Length - 1;
            GainSlider.Value = FindClosestGainIndex(_tunerGains, _gainTenthDb);
            _updatingGainSlider = false;
        }

        UpdateGainStageUi();
        UpdateGainUi();
        UpdateGainTableUi();
    }

    private void ConfigureGainSlider(int[] gains, int currentTenthDb)
    {
        _tunerGains = gains;
        _updatingGainSlider = true;
        if (gains.Length > 0)
        {
            GainSlider.Minimum = 0;
            GainSlider.Maximum = gains.Length - 1;
            GainSlider.Value = FindClosestGainIndex(gains, currentTenthDb);
        }
        else
        {
            GainSlider.Minimum = 0;
            GainSlider.Maximum = 0;
            GainSlider.Value = 0;
        }

        _updatingGainSlider = false;
        UpdateGainUi();
    }

    private static int FindClosestGainIndex(int[] gains, int tenthDb)
    {
        var best = 0;
        var bestDistance = int.MaxValue;
        for (var i = 0; i < gains.Length; i++)
        {
            var distance = Math.Abs(gains[i] - tenthDb);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        return best;
    }

    private void UpdateGainUi()
    {
        GainValue.Text = _gainAuto ? "Auto" : $"{_gainTenthDb / 10.0:0.0} dB";
        GainSlider.IsEnabled = !_gainAuto;
        GainSlider.ToolTip = _r82xxGainStagesSupported && !_gainAuto
            ? "Tuner gain (LNA + mixer RF gain). Moving this slider resets R820T/R828D per-stage gain distribution to automatic."
            : "Tuner gain";
        UpdateGainStageEnableState();
    }

    private void UpdateGainStageUi()
    {
        var signature = BuildGainStageSignature();
        if (!signature.Equals(_gainStagesSignature, StringComparison.Ordinal))
        {
            _gainStagesSignature = signature;
            BuildGainStageControls();
        }
        else
        {
            UpdateGainStageValues();
        }

        UpdateGainStageEnableState();
    }

    private string BuildGainStageSignature()
    {
        if (_gainStagesSupported && _gainStages.Length > 0)
        {
            return string.Join("|", _gainStages.Select(s => $"{s.Name}:{s.MinTenthDb}:{s.MaxTenthDb}:{s.StepTenthDb}"));
        }

        return _r82xxGainStagesSupported ? "r82xx" : "none";
    }

    private void BuildGainStageControls()
    {
        _updatingGainStages = true;
        GainStagesList.Children.Clear();
        _gainStageSliders.Clear();
        _gainStageValueLabels.Clear();
        if (_gainStagesSupported && _gainStages.Length > 0)
        {
            foreach (var stage in _gainStages)
            {
                var container = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
                var header = new Grid();
                header.ColumnDefinitions.Add(new ColumnDefinition());
                header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var label = new TextBlock
                {
                    Text = stage.Label,
                    FontSize = 12,
                    Foreground = (Brush)FindResource("TextBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                var value = new TextBlock
                {
                    Text = GainStagePolicy.FormatDb(stage.TenthDb),
                    Style = (Style)FindResource("ValueLabel"),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(value, 1);
                header.Children.Add(label);
                header.Children.Add(value);
                var step = Math.Max(0.1, stage.StepTenthDb / 10.0);
                var slider = new Slider
                {
                    Style = (Style)FindResource("DarkSlider"),
                    Minimum = stage.MinTenthDb / 10.0,
                    Maximum = stage.MaxTenthDb / 10.0,
                    TickFrequency = step,
                    SmallChange = step,
                    LargeChange = step * 2.0,
                    IsSnapToTickEnabled = true,
                    Value = GainStagePolicy.ClampTenthDb(stage.TenthDb, stage.MinTenthDb, stage.MaxTenthDb) / 10.0,
                    Tag = stage.Name,
                    Margin = new Thickness(0, 2, 0, 0),
                    IsEnabled = !_gainAuto,
                };
                System.Windows.Automation.AutomationProperties.SetAutomationId(slider, $"GainStageSlider_{SanitizeAutomationId(stage.Name)}");
                System.Windows.Automation.AutomationProperties.SetName(slider, $"{stage.Label} gain");
                System.Windows.Automation.AutomationProperties.SetHelpText(slider, $"Adjust the {stage.Label} gain stage from {stage.MinTenthDb / 10.0:0.0} to {stage.MaxTenthDb / 10.0:0.0} dB.");
                slider.ValueChanged += GainStageSlider_ValueChanged;
                container.Children.Add(header);
                container.Children.Add(slider);
                GainStagesList.Children.Add(container);
                _gainStageSliders[stage.Name] = slider;
                _gainStageValueLabels[stage.Name] = value;
            }
        }
        else if (_r82xxGainStagesSupported)
        {
            BuildR82xxGainStageControls();
        }

        _updatingGainStages = false;
        UpdateGainStageValues();
    }

    private void BuildR82xxGainStageControls()
    {
        foreach (var stageName in R82xxGainPolicy.StageNames)
        {
            var index = R82xxGainPolicy.IndexForStage(
                new R82xxGainDistribution(_r82xxLnaIndex, _r82xxMixerIndex, _r82xxVgaIndex),
                stageName);
            var maxIndex = R82xxGainPolicy.MaxIndexForStage(stageName);
            var container = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var label = new TextBlock
            {
                Text = R82xxGainPolicy.LabelForStage(stageName),
                FontSize = 12,
                Foreground = (Brush)FindResource("TextBrush"),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var value = new TextBlock
            {
                Text = FormatR82xxStageValue(stageName, index),
                Style = (Style)FindResource("ValueLabel"),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(value, 1);
            header.Children.Add(label);
            header.Children.Add(value);
            var slider = new Slider
            {
                Style = (Style)FindResource("DarkSlider"),
                Minimum = R82xxGainPolicy.MinStageIndex,
                Maximum = maxIndex,
                TickFrequency = 1,
                SmallChange = 1,
                LargeChange = 1,
                IsSnapToTickEnabled = true,
                Value = index,
                Tag = stageName,
                Margin = new Thickness(0, 2, 0, 0),
                IsEnabled = !_gainAuto,
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(slider, $"GainStageSlider_{SanitizeAutomationId(stageName)}");
            System.Windows.Automation.AutomationProperties.SetName(slider, $"{R82xxGainPolicy.LabelForStage(stageName)} gain");
            var rangeText = stageName == R82xxGainPolicy.VgaStage
                ? $"index 0-16, where 16 selects AGC, current {FormatR82xxStageValue(stageName, index)}"
                : $"index 0-15, current {FormatR82xxStageValue(stageName, index)}";
            System.Windows.Automation.AutomationProperties.SetHelpText(slider, $"Adjust the R820T/R828D {R82xxGainPolicy.LabelForStage(stageName)} gain stage ({rangeText}).");
            slider.ValueChanged += R82xxGainStageSlider_ValueChanged;
            container.Children.Add(header);
            container.Children.Add(slider);
            GainStagesList.Children.Add(container);
            _gainStageSliders[stageName] = slider;
            _gainStageValueLabels[stageName] = value;
        }
    }

    private static string FormatR82xxStageValue(string stageName, int index)
    {
        var normalized = R82xxGainPolicy.NormalizeStageName(stageName);
        return R82xxGainPolicy.FormatStageGain(normalized, index);
    }

    private static string SanitizeAutomationId(string name)
    {
        var chars = name.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray();
        return new string(chars);
    }

    private void UpdateGainStageValues()
    {
        if (_gainStagesSupported && _gainStages.Length > 0)
        {
            _updatingGainStages = true;
            foreach (var stage in _gainStages)
            {
                if (_gainStageSliders.TryGetValue(stage.Name, out var slider) && !slider.IsMouseCaptured)
                {
                    var value = GainStagePolicy.ClampTenthDb(stage.TenthDb, stage.MinTenthDb, stage.MaxTenthDb) / 10.0;
                    if (Math.Abs(slider.Value - value) > 1e-6) slider.Value = value;
                }

                if (_gainStageValueLabels.TryGetValue(stage.Name, out var label))
                {
                    label.Text = GainStagePolicy.FormatDb(stage.TenthDb);
                }
            }

            _updatingGainStages = false;
            return;
        }

        UpdateR82xxGainStageValues();
    }

    private void UpdateR82xxGainStageValues()
    {
        if (!_r82xxGainStagesSupported) return;
        var distribution = new R82xxGainDistribution(_r82xxLnaIndex, _r82xxMixerIndex, _r82xxVgaIndex);
        _updatingGainStages = true;
        foreach (var stageName in R82xxGainPolicy.StageNames)
        {
            var index = R82xxGainPolicy.IndexForStage(distribution, stageName);
            if (_gainStageSliders.TryGetValue(stageName, out var slider) && !slider.IsMouseCaptured)
            {
                if (Math.Abs(slider.Value - index) > 1e-6) slider.Value = index;
            }

            if (_gainStageValueLabels.TryGetValue(stageName, out var label))
            {
                label.Text = FormatR82xxStageValue(stageName, index);
            }
        }

        _updatingGainStages = false;
    }

    private void UpdateGainStageEnableState()
    {
        var hasSoapyStages = _gainStagesSupported && _gainStages.Length > 0;
        var hasR82xxStages = !hasSoapyStages && _r82xxGainStagesSupported;
        var hasStages = hasSoapyStages || hasR82xxStages;
        var enabled = hasStages && !_gainAuto;
        foreach (var slider in _gainStageSliders.Values)
        {
            slider.IsEnabled = enabled;
        }

        if (GainStagesTitle != null)
        {
            GainStagesTitle.Text = hasR82xxStages ? "TUNER GAIN DISTRIBUTION" : "FRONTEND GAIN STAGES";
        }

        if (!hasStages)
        {
            GainStagesHint.Text = "Frontend gain stages are not available for this receiver; use tuner gain.";
            return;
        }

        if (_gainAuto)
        {
            GainStagesHint.Text = hasR82xxStages
                ? "Turn off Auto gain to adjust the R820T/R828D LNA, Mixer, and VGA gain stages."
                : "Turn off Auto gain to adjust the receiver's frontend gain stages.";
            return;
        }

        if (hasR82xxStages)
        {
            var distribution = new R82xxGainDistribution(_r82xxLnaIndex, _r82xxMixerIndex, _r82xxVgaIndex);
            var rfTotal = R82xxGainPolicy.TotalRfGainTenthDb(distribution.LnaIndex, distribution.MixerIndex);
            GainStagesHint.Text =
                $"LNA {FormatR82xxStageValue(R82xxGainPolicy.LnaStage, distribution.LnaIndex)} · " +
                $"Mixer {FormatR82xxStageValue(R82xxGainPolicy.MixerStage, distribution.MixerIndex)} · " +
                $"VGA {FormatR82xxStageValue(R82xxGainPolicy.VgaStage, distribution.VgaIndex)} · " +
                $"RF total {GainStagePolicy.FormatDb(rfTotal)}. Adjusting a stage overrides tuner gain distribution; moving the tuner gain slider resets stages.";
            return;
        }

        var names = string.Join(", ", _gainStages.Select(s => s.Label));
        GainStagesHint.Text = $"Adjust frontend gain stages: {names}.";
    }

    private void GainStageSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingGainStages || _gainAuto) return;
        if (sender is not Slider { Tag: string name } slider) return;
        var stage = _gainStages.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (stage == null) return;
        var tenthDb = GainStagePolicy.QuantizeTenthDb((int)Math.Round(slider.Value * 10.0), stage.MinTenthDb, stage.MaxTenthDb, stage.StepTenthDb);
        if (_gainStageValueLabels.TryGetValue(stage.Name, out var label))
        {
            label.Text = GainStagePolicy.FormatDb(tenthDb);
        }

        _gainStageTenthDb[stage.Name] = tenthDb;
        if (_running)
        {
            if (!_engine.SetGainStage(stage.Name, tenthDb))
            {
                _gainStageTenthDb.Remove(stage.Name);
                ShowToast($"Could not set {stage.Label} gain to {GainStagePolicy.FormatDb(tenthDb)}", error: true);
                UpdateGainStageValues();
                return;
            }

            RefreshGainStatusFromEngine();
        }
    }

    private void R82xxGainStageSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingGainStages || _gainAuto) return;
        if (sender is not Slider { Tag: string name } slider) return;
        var normalizedName = R82xxGainPolicy.NormalizeStageName(name);
        if (!R82xxGainPolicy.IsKnownStage(normalizedName)) return;
        var index = R82xxGainPolicy.NormalizeIndex(normalizedName, (int)Math.Round(slider.Value));
        if (_gainStageValueLabels.TryGetValue(normalizedName, out var label))
        {
            label.Text = FormatR82xxStageValue(normalizedName, index);
        }

        if (_running)
        {
            if (!_engine.SetR82xxGainStage(normalizedName, index))
            {
                ShowToast($"Could not set {normalizedName} gain stage to {FormatR82xxStageValue(normalizedName, index)}", error: true);
                RefreshGainStatusFromEngine();
                return;
            }

            RefreshGainStatusFromEngine();
            _r82xxGainDistribution = new R82xxGainDistribution(_r82xxLnaIndex, _r82xxMixerIndex, _r82xxVgaIndex);
            return;
        }

        var current = _r82xxGainDistribution ?? new R82xxGainDistribution(_r82xxLnaIndex, _r82xxMixerIndex, _r82xxVgaIndex);
        var updated = R82xxGainPolicy.WithStageIndex(current, normalizedName, index);
        _r82xxGainDistribution = updated;
        _r82xxLnaIndex = updated.LnaIndex;
        _r82xxMixerIndex = updated.MixerIndex;
        _r82xxVgaIndex = updated.VgaIndex;
        UpdateGainStageEnableState();
    }

    private void UpdateGainTableUi()
    {
        if (GainTableButton == null || GainTableSummary == null) return;
        var rtl = SdrReceiverCatalog.Get(_selectedModelId).Backend == SdrBackendKind.RtlSdr;
        GainTableButton.IsEnabled = rtl;
        if (!rtl)
        {
            GainTableSummary.Text = "Manual gain table is only used on RTL-SDR receivers.";
            return;
        }

        if (_rtlGainTable.Count > 0)
        {
            var active = _running ? " · active" : " · applied on next Start Receiver";
            GainTableSummary.Text = $"Manual gain table: {RtlGainTablePolicy.FormatSummary(_rtlGainTable)}{active}";
            return;
        }

        var builtIn = _builtInTunerGains.Length > 0
            ? $"Built-in tuner steps ({_builtInTunerGains.Length})"
            : "Built-in tuner steps";
        GainTableSummary.Text = $"Manual gain table: off · {builtIn}";
    }

    private void GainTableButton_Click(object sender, RoutedEventArgs e)
    {
        var result = GainTableDialog.Show(this, _builtInTunerGains, _rtlGainTable);
        if (result == null) return;
        ApplyRtlGainTable(result);
    }

    private void ApplyRtlGainTable(IReadOnlyList<int> steps)
    {
        _rtlGainTable = RtlGainTablePolicy.Normalize(steps).ToList();
        if (_running)
        {
            var applied = _engine.SetGainTable(_rtlGainTable.Count > 0 ? _rtlGainTable.ToArray() : Array.Empty<int>());
            if (!applied)
            {
                ShowToast("Manual gain table is only applied on RTL-SDR receivers.", error: true);
                UpdateGainTableUi();
                return;
            }

            if (_r82xxGainStagesSupported && !_gainAuto && _r82xxGainDistribution.HasValue)
            {
                var saved = _r82xxGainDistribution.Value;
                if (!_engine.SetR82xxGainDistribution(saved.LnaIndex, saved.MixerIndex, saved.VgaIndex))
                {
                    _r82xxGainDistribution = null;
                }
            }

            var status = _engine.GetStatus();
            _gainAuto = status.GainAuto;
            _gainTenthDb = status.GainTenthDb;
            _tunerGains = status.TunerGainsTenthDb;
            _builtInTunerGains = status.BuiltInTunerGainsTenthDb;
            _gainStagesSupported = status.GainStagesSupported;
            _gainStages = status.GainStages;
            _r82xxGainStagesSupported = status.R82xxGainStagesSupported;
            _r82xxLnaIndex = status.R82xxLnaIndex;
            _r82xxMixerIndex = status.R82xxMixerIndex;
            _r82xxVgaIndex = status.R82xxVgaIndex;
            ConfigureGainSlider(_tunerGains, _gainTenthDb);
            UpdateGainStageUi();
        }
        else
        {
            _tunerGains = _rtlGainTable.Count > 0 ? _rtlGainTable.ToArray() : _builtInTunerGains;
            if (_tunerGains.Length > 0)
            {
                _gainTenthDb = _tunerGains[FindClosestGainIndex(_tunerGains, _gainTenthDb)];
            }

            ConfigureGainSlider(_tunerGains, _gainTenthDb);
        }

        UpdateGainTableUi();
        UpdateGainUi();
        SaveSettings();
        ShowToast(_rtlGainTable.Count == 0
            ? "Manual gain table cleared · using built-in tuner steps"
            : $"Manual gain table saved · {_rtlGainTable.Count} custom steps");
    }

    private void PpmSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _ppm = (int)Math.Round(PpmSlider.Value);
        UpdatePpmLabel();
        _ppmTimer.Stop();
        _ppmTimer.Start();
    }

    private void PpmBandSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        var value = PpmBandCalibrationPolicy.NormalizeOffset((int)Math.Round(e.NewValue));
        if (ReferenceEquals(sender, PpmHfSlider)) _ppmHfOffset = value;
        else if (ReferenceEquals(sender, PpmVhfSlider)) _ppmVhfOffset = value;
        else if (ReferenceEquals(sender, PpmUhfSlider)) _ppmUhfOffset = value;
        UpdatePpmLabel();
        _ppmTimer.Stop();
        _ppmTimer.Start();
    }

    private PpmBand GetActivePpmBand() => PpmBandCalibrationPolicy.ResolveBand(_currentVfo);

    private int GetPpmBandOffset(PpmBand band) =>
        PpmBandCalibrationPolicy.OffsetFor(band, _ppmHfOffset, _ppmVhfOffset, _ppmUhfOffset);

    private int GetEffectivePpm() =>
        PpmBandCalibrationPolicy.EffectivePpm(_ppm, _ppmHfOffset, _ppmVhfOffset, _ppmUhfOffset, _currentVfo);

    private void SetPpmBandOffset(PpmBand band, int offset)
    {
        offset = PpmBandCalibrationPolicy.NormalizeOffset(offset);
        _initializing = true;
        switch (band)
        {
            case PpmBand.Hf:
                _ppmHfOffset = offset;
                PpmHfSlider.Value = offset;
                break;
            case PpmBand.Vhf:
                _ppmVhfOffset = offset;
                PpmVhfSlider.Value = offset;
                break;
            case PpmBand.Uhf:
                _ppmUhfOffset = offset;
                PpmUhfSlider.Value = offset;
                break;
        }

        _initializing = false;
        UpdatePpmLabel();
    }

    private void UpdatePpmLabel()
    {
        if (PpmValue == null || PpmBandHint == null) return;
        var band = GetActivePpmBand();
        var offset = GetPpmBandOffset(band);
        var effective = GetEffectivePpm();
        PpmValue.Text = PpmBandCalibrationPolicy.FormatPpm(effective);
        PpmHfValue.Text = PpmBandCalibrationPolicy.FormatPpm(_ppmHfOffset);
        PpmVhfValue.Text = PpmBandCalibrationPolicy.FormatPpm(_ppmVhfOffset);
        PpmUhfValue.Text = PpmBandCalibrationPolicy.FormatPpm(_ppmUhfOffset);
        PpmBandHint.Text =
            $"Active: {PpmBandCalibrationPolicy.Label(band)} ({PpmBandCalibrationPolicy.RangeLabel(band)}) · " +
            $"base {PpmBandCalibrationPolicy.FormatPpm(_ppm)} + offset {PpmBandCalibrationPolicy.FormatPpm(offset)} = " +
            $"effective {PpmBandCalibrationPolicy.FormatPpm(effective)}";
        PpmHfLabel.FontWeight = band == PpmBand.Hf ? FontWeights.Bold : FontWeights.Normal;
        PpmVhfLabel.FontWeight = band == PpmBand.Vhf ? FontWeights.Bold : FontWeights.Normal;
        PpmUhfLabel.FontWeight = band == PpmBand.Uhf ? FontWeights.Bold : FontWeights.Normal;
    }

    private void ApplyEffectivePpm(bool force = false)
    {
        var effective = GetEffectivePpm();
        if (!force && effective == _lastAppliedPpm) return;
        _lastAppliedPpm = effective;
        if (_running) _engine.SetPpm(effective);
    }

    private void PpmTimer_Tick(object? sender, EventArgs e)
    {
        _ppmTimer.Stop();
        ApplyEffectivePpm();
    }

    private void PpmCalibrationButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_running)
        {
            ShowToast("Start the receiver before running PPM calibration.", error: true);
            return;
        }

        _ppmTimer.Stop();
        ApplyEffectivePpm(force: true);
        var band = GetActivePpmBand();
        var effective = GetEffectivePpm();
        var result = PpmCalibrationDialog.Show(
            this,
            _currentVfo,
            effective,
            band,
            known => _engine.TryMeasurePpmCorrection(known, out var measurement) ? measurement : null);
        if (result is not int suggestedPpm) return;

        var offset = PpmBandCalibrationPolicy.OffsetForTarget(_ppm, suggestedPpm);
        SetPpmBandOffset(band, offset);
        ApplyEffectivePpm();
        var appliedEffective = GetEffectivePpm();
        ShowToast($"{PpmBandCalibrationPolicy.Label(band)} PPM offset set to {PpmBandCalibrationPolicy.FormatPpm(offset)} · effective {PpmBandCalibrationPolicy.FormatPpm(appliedEffective)}");
    }

    private void RtlAgcSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _rtlAgc = RtlAgcSwitch.IsChecked == true;
        if (_running) _engine.SetRtlAgc(_rtlAgc);
        UpdateRtlAgcTuningUi();
    }

    private void RtlAgcTuningSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _rtlAgcThreshold = RtlAgcTuningPolicy.NormalizeThreshold((int)Math.Round(RtlAgcThresholdSlider.Value));
        _rtlAgcAttack = RtlAgcTuningPolicy.NormalizeAttack((int)Math.Round(RtlAgcAttackSlider.Value));
        _rtlAgcDecay = RtlAgcTuningPolicy.NormalizeDecay((int)Math.Round(RtlAgcDecaySlider.Value));
        UpdateRtlAgcTuningLabels();
        if (_running) _engine.SetRtlAgcTuning(_rtlAgcThreshold, _rtlAgcAttack, _rtlAgcDecay);
    }

    private void UpdateRtlAgcTuningLabels()
    {
        RtlAgcThresholdValue.Text = _rtlAgcThreshold.ToString(CultureInfo.InvariantCulture);
        RtlAgcAttackValue.Text = _rtlAgcAttack.ToString(CultureInfo.InvariantCulture);
        RtlAgcDecayValue.Text = _rtlAgcDecay.ToString(CultureInfo.InvariantCulture);
    }

    private void UpdateRtlAgcTuningUi()
    {
        UpdateRtlAgcTuningLabels();
        var enabled = _rtlAgcSupported && _rtlAgcTuningSupported && _rtlAgc;
        RtlAgcThresholdSlider.IsEnabled = enabled;
        RtlAgcAttackSlider.IsEnabled = enabled;
        RtlAgcDecaySlider.IsEnabled = enabled;

        if (!_rtlAgcSupported)
        {
            RtlAgcTuningHint.Text = "RTL AGC tuning is only available on RTL-SDR receivers";
            var tip = "RTL AGC tuning is only available on RTL-SDR receivers";
            RtlAgcThresholdSlider.ToolTip = tip;
            RtlAgcAttackSlider.ToolTip = tip;
            RtlAgcDecaySlider.ToolTip = tip;
        }
        else if (!_rtlAgcTuningSupported)
        {
            RtlAgcTuningHint.Text = "AGC tuning registers are not available in this librtlsdr build";
            var tip = "AGC tuning registers are not available in this librtlsdr build";
            RtlAgcThresholdSlider.ToolTip = tip;
            RtlAgcAttackSlider.ToolTip = tip;
            RtlAgcDecaySlider.ToolTip = tip;
        }
        else if (!_rtlAgc)
        {
            RtlAgcTuningHint.Text = "Enable RTL AGC to adjust threshold, attack, and decay";
            var tip = "Enable RTL AGC to adjust threshold, attack, and decay";
            RtlAgcThresholdSlider.ToolTip = tip;
            RtlAgcAttackSlider.ToolTip = tip;
            RtlAgcDecaySlider.ToolTip = tip;
        }
        else
        {
            RtlAgcTuningHint.Text = "RTL2832U AGC loop: threshold is the RF take-over point, attack is lock gain, decay is unlock gain";
            RtlAgcThresholdSlider.ToolTip = "RTL2832U RF AGC take-over point (0-63); 0 keeps RF gain at maximum and 63 disables RF delay";
            RtlAgcAttackSlider.ToolTip = "RTL2832U AGC lock loop gain (0-26); higher is slower and more stable";
            RtlAgcDecaySlider.ToolTip = "RTL2832U AGC unlock loop gain (0-31)";
        }
    }

    private void BiasTeeSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        var desired = BiasTeeSwitch.IsChecked == true;
        if (!_running)
        {
            _biasTee = desired;
            StoreActiveBiasTeeProfile();
            return;
        }

        if (_engine.SetBiasTee(desired))
        {
            _biasTee = desired;
            StoreActiveBiasTeeProfile();
            ShowToast(desired ? "Bias-T enabled (5 V on the antenna port)" : "Bias-T disabled");
        }
        else
        {
            _initializing = true;
            BiasTeeSwitch.IsChecked = false;
            _initializing = false;
            _biasTee = false;
            StoreActiveBiasTeeProfile();
            ShowToast("Bias-T is not supported by this dongle.", error: true);
        }
    }

    private void SwapIqSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _swapIq = SwapIqSwitch.IsChecked == true;
        StoreActiveSwapIqProfile();
        StoreActiveBiasTeeProfile();
        if (_running)
        {
            _engine.SetSwapIq(_swapIq);
            ClearSpectrumHistory();
        }

        ShowToast(_swapIq ? "I/Q swapped — spectrum mirrored" : "I/Q normal");
    }

    private string GetReceiverProfileKey()
    {
        var serial = _pinnedDeviceSerial;
        if (serial.Length == 0 && _selectedDeviceIndex >= 0 && _selectedDeviceIndex < _devices.Count)
        {
            serial = DeviceSerialPinPolicy.NormalizeSerial(_devices[_selectedDeviceIndex].Serial);
        }

        return ReceiverProfilePolicy.BuildKey(_selectedModelId, serial);
    }

    private void InitializeReceiverProfileSwap()
    {
        _activeReceiverProfileKey = GetReceiverProfileKey();
        LoadSwapIqForActiveProfile(seedIfMissing: true);
        LoadBiasTeeForActiveProfile(seedIfMissing: true);
        UpdateSignalScaleUi();
        UpdateSignalDisplay(_lastSignalDbfs);
    }

    private void StoreActiveSwapIqProfile()
    {
        if (_activeReceiverProfileKey.Length == 0)
        {
            _activeReceiverProfileKey = GetReceiverProfileKey();
        }

        SwapIqProfileStore.Set(_swapIqProfiles, _activeReceiverProfileKey, _swapIq);
    }

    private void SwitchReceiverProfileSwap()
    {
        _activeReceiverProfileKey = GetReceiverProfileKey();
        LoadSwapIqForActiveProfile(seedIfMissing: true);
        LoadBiasTeeForActiveProfile(seedIfMissing: false);
        UpdateSignalScaleUi();
        UpdateSignalDisplay(_lastSignalDbfs);
    }

    private void StoreActiveBiasTeeProfile()
    {
        if (_activeReceiverProfileKey.Length == 0)
        {
            _activeReceiverProfileKey = GetReceiverProfileKey();
        }

        BiasTeeProfileStore.Set(_biasTeeProfiles, _activeReceiverProfileKey, _biasTee);
    }

    private void LoadBiasTeeForActiveProfile(bool seedIfMissing)
    {
        if (_activeReceiverProfileKey.Length == 0) return;
        if (BiasTeeProfileStore.TryGet(_biasTeeProfiles, _activeReceiverProfileKey, out var saved))
        {
            _biasTee = saved;
        }
        else
        {
            _biasTee = seedIfMissing && _biasTee;
            BiasTeeProfileStore.Set(_biasTeeProfiles, _activeReceiverProfileKey, _biasTee);
        }

        var wasInitializing = _initializing;
        _initializing = true;
        BiasTeeSwitch.IsChecked = _biasTee;
        _initializing = wasInitializing;
        if (_running && BiasTeeSwitch.IsEnabled && !_engine.SetBiasTee(_biasTee))
        {
            _biasTee = false;
            BiasTeeProfileStore.Set(_biasTeeProfiles, _activeReceiverProfileKey, false);
            wasInitializing = _initializing;
            _initializing = true;
            BiasTeeSwitch.IsChecked = false;
            _initializing = wasInitializing;
        }
    }

    private void LoadSwapIqForActiveProfile(bool seedIfMissing)
    {
        if (_activeReceiverProfileKey.Length == 0) return;
        if (SwapIqProfileStore.TryGet(_swapIqProfiles, _activeReceiverProfileKey, out var saved))
        {
            _swapIq = saved;
        }
        else if (seedIfMissing)
        {
            SwapIqProfileStore.Set(_swapIqProfiles, _activeReceiverProfileKey, _swapIq);
        }

        var wasInitializing = _initializing;
        _initializing = true;
        SwapIqSwitch.IsChecked = _swapIq;
        _initializing = wasInitializing;
        if (_running)
        {
            _engine.SetSwapIq(_swapIq);
            ClearSpectrumHistory();
        }
    }

    private void ScanToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        if (ScanToggle.IsChecked == true)
        {
            StartScan();
        }
        else
        {
            StopScan(found: false);
        }
    }

    private void StartScan()
    {
        if (!_running)
        {
            _initializing = true;
            ScanToggle.IsChecked = false;
            _initializing = false;
            ShowToast("Start the receiver before scanning.", error: true);
            return;
        }

        _scanHoldingSignal = false;
        _scanResumeAt = null;
        _priorityChecking = false;
        if (_activeMemoryBank != null)
        {
            if (_activeMemoryBank.Channels.Count == 0)
            {
                AbortStartScan("No channels in this bank.");
                return;
            }

            var startIndex = 0;
            for (var i = 0; i < _activeMemoryBank.Channels.Count; i++)
            {
                if (Math.Abs(_activeMemoryBank.Channels[i].FrequencyHz - _currentVfo) < 1.0)
                {
                    startIndex = i;
                    break;
                }
            }

            var firstIndex = FindNextScannableBankIndex(startIndex, includeStart: true);
            if (firstIndex == null)
            {
                AbortStartScan("All channels in this bank are skipped.");
                return;
            }

            _scanBankIndex = firstIndex.Value;
            _scanNextFrequency = _activeMemoryBank.Channels[_scanBankIndex].FrequencyHz;
        }
        else
        {
            if (!TryGetScanBounds(out var startHz, out var endHz, out _))
            {
                AbortStartScan("No scan channels available.");
                return;
            }

            var start = _currentVfo >= startHz && _currentVfo <= endHz ? _currentVfo : startHz;
            var first = FindNextScannableFrequency(start);
            if (first == null)
            {
                var noun = _activeScanRange != null ? "range" : "band";
                AbortStartScan($"All channels in this {noun} are skipped.");
                return;
            }

            _scanNextFrequency = first.Value;
        }

        _scanning = true;
        _scanAudioMuted = true;
        ApplyMuteState();
        ScanToggle.Content = "Stop Scan";
        ScanStatusText.Text = "Scanning…";
        ScanStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AmberBrush");
        ApplyVfo(_scanNextFrequency);
        var now = DateTime.UtcNow;
        _scanDwellUntil = now.AddMilliseconds(_scanDwellMs);
        _priorityNextCheckAt = now.AddMilliseconds(_priorityIntervalMs);
    }

    private void AbortStartScan(string message)
    {
        ScanToggle.Content = "Start Scan";
        _initializing = true;
        ScanToggle.IsChecked = false;
        _initializing = false;
        ScanStatusText.Text = "Idle";
        ScanStatusText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        ShowToast(message, error: true);
    }

    private void StopScan(bool found)
    {
        if (!_scanning) return;
        _scanning = false;
        _scanAudioMuted = false;
        _muted = false;
        ApplyMuteState();
        _scanHoldingSignal = false;
        _scanResumeAt = null;
        _priorityChecking = false;
        _initializing = true;
        ScanToggle.IsChecked = false;
        _initializing = false;
        ScanToggle.Content = "Start Scan";
        ScanStatusText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        ScanStatusText.Text = found ? $"Found {_currentVfo / 1e6:F3} MHz" : "Idle";
    }

    private void UpdateScanInfo()
    {
        if (_activeMemoryBank != null)
        {
            var count = _activeMemoryBank.Channels.Count;
            ScanInfoText.Text = $"{_activeMemoryBank.Name} · {count} channel{(count == 1 ? string.Empty : "s")}";
            return;
        }

        if (_activeScanRange != null)
        {
            ScanInfoText.Text = $"{_activeScanRange.Name} · {_activeScanRange.StartHz / 1e6:F3} – {_activeScanRange.EndHz / 1e6:F3} MHz · {FormatStep(_activeScanRange.StepHz)} step";
            return;
        }

        ScanInfoText.Text = $"{_currentBand.Name} · {_currentBand.StartHz / 1e6:F3} – {_currentBand.EndHz / 1e6:F3} MHz · {FormatStep(_currentBand.StepHz)} step";
    }

    private void ScanDwellSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _scanDwellMs = ScanDwellPolicy.Normalize((int)Math.Round(ScanDwellSlider.Value));
        UpdateScanTimingUi();
        if (_scanning && !_scanHoldingSignal) _scanDwellUntil = DateTime.UtcNow.AddMilliseconds(_scanDwellMs);
    }

    private void ScanResumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        _scanResumeDelayMs = ScanResumePolicy.Normalize((int)Math.Round(ScanResumeSlider.Value));
        UpdateScanTimingUi();
        if (_scanHoldingSignal && _scanResumeAt != null)
        {
            _scanResumeAt = DateTime.UtcNow.AddMilliseconds(_scanResumeDelayMs);
        }
    }

    private sealed record ScanSourceOption(string Key, string Label)
    {
        public override string ToString() => Label;
    }

    private void UpdateScanTimingUi()
    {
        if (ScanDwellValue == null || ScanResumeValue == null || ScanHintText == null) return;
        ScanDwellValue.Text = $"{_scanDwellMs} ms";
        ScanResumeValue.Text = $"{_scanResumeDelayMs} ms";
        var modeText = _scanMode switch
        {
            ScanMode.Stop => "stops on signals",
            ScanMode.Loop => "loops continuously through signals",
            _ => $"holds on signals and resumes {_scanResumeDelayMs} ms after they drop",
        };
        var thresholdText = _scanAutoThreshold
            ? "automatic noise-floor threshold"
            : "squelch, or -55 dBFS when squelch is off";
        var toneText = _scanToneFilterEnabled && _squelchMode is SquelchMode.Ctcss or SquelchMode.Dcs
            ? " Hits must also match the active tone squelch."
            : string.Empty;
        ScanHintText.Text = $"Pauses {_scanDwellMs} ms per channel; {modeText}. Threshold: {thresholdText}.{toneText} Audio is muted while scanning and restored on stop.";
    }

    private void AutoThresholdSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _scanAutoThreshold = AutoThresholdSwitch.IsChecked == true;
        if (_scanAutoThreshold) UpdateAutoThresholdEstimate();
        else UpdateAutoThresholdSummary();
        UpdateScanTimingUi();
        SaveSettings();
        ShowToast(_scanAutoThreshold ? "Automatic scan threshold enabled" : "Automatic scan threshold disabled");
    }

    private void UpdateAutoThresholdEstimate()
    {
        if (!_scanAutoThreshold) return;
        if (_lastSpectrumVersion < 0)
        {
            UpdateAutoThresholdSummary();
            return;
        }

        var estimate = ScanThresholdPolicy.Estimate(
            _displaySpectrum.AsSpan(0, Math.Min(_displayFftSize, _displaySpectrum.Length)),
            _currentBandwidth,
            _actualSampleRate,
            _displayFftSize);
        _autoScanNoiseFloorDbfs = estimate.NoiseFloorDb;
        _autoScanThresholdDbfs = estimate.ThresholdDb;
        UpdateAutoThresholdSummary();
    }

    private void UpdateAutoThresholdSummary()
    {
        if (AutoThresholdSummaryText == null) return;
        var text = !_scanAutoThreshold
            ? "Auto threshold: Off (uses squelch, or -55 dBFS when off)"
            : _lastSpectrumVersion >= 0
                ? $"Auto threshold: {_autoScanThresholdDbfs:0.0} dBFS (noise floor {_autoScanNoiseFloorDbfs:0.0} dBFS)"
                : "Auto threshold: waiting for spectrum…";
        if (!string.Equals(AutoThresholdSummaryText.Text, text, StringComparison.Ordinal))
        {
            AutoThresholdSummaryText.Text = text;
        }
    }

    private double ResolveScanThreshold(double squelchDb)
    {
        if (_scanAutoThreshold && _lastSpectrumVersion >= 0) return _autoScanThresholdDbfs;
        return squelchDb > -99.5 ? squelchDb : ScanThresholdPolicy.DefaultThresholdDbfs;
    }

    private bool IsScanSignalQualified(EngineStatus status, double threshold)
    {
        if (status.SignalDbfs < threshold) return false;
        if (!_scanToneFilterEnabled || _squelchMode is not (SquelchMode.Ctcss or SquelchMode.Dcs)) return true;
        return ToneSquelchPolicy.ToneFilterMatches(
            _squelchMode,
            _detectedCtcssHz,
            _detectedDcsCode,
            _detectedDcsInverted,
            _ctcssToneHz,
            _dcsCode,
            _dcsPolarity);
    }

    private void ScanToneFilterSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _scanToneFilterEnabled = ScanToneFilterSwitch.IsChecked == true;
        UpdateScanTimingUi();
        SaveSettings();
    }

    private void ScanModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (ScanModeCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        _scanMode = tag switch
        {
            "Stop" => ScanMode.Stop,
            "Loop" => ScanMode.Loop,
            _ => ScanMode.Pause,
        };
        UpdateScanTimingUi();
        if (_scanMode != ScanMode.Pause && _scanHoldingSignal)
        {
            _scanHoldingSignal = false;
            _scanResumeAt = null;
            if (_scanMode == ScanMode.Stop)
            {
                StopScan(found: true);
                ShowToast($"Signal found at {_currentVfo / 1e6:F3} MHz");
            }
            else if (AdvanceScanChannel(DateTime.UtcNow))
            {
                ScanStatusText.Text = "Scanning…";
            }
        }

        SaveSettings();
    }

    private void ScanSourceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingScanSourceCombo) return;
        if (ScanSourceCombo.SelectedItem is not ScanSourceOption option) return;
        if (_scanning) StopScan(found: false);
        ApplyScanSource(option.Key);
        UpdateScanInfo();
        SaveSettings();
    }

    private void RebuildScanSources()
    {
        _updatingScanSourceCombo = true;
        try
        {
            var options = new List<ScanSourceOption> { new("band", "Band preset") };
            foreach (var range in _scanRanges)
            {
                options.Add(new ScanSourceOption($"range:{range.Name}", $"Range: {range.Name}"));
            }

            foreach (var bank in _memoryBanks)
            {
                options.Add(new ScanSourceOption($"bank:{bank.Name}", $"Bank: {bank.Name}"));
            }

            ScanSourceCombo.ItemsSource = options;
            var desired = options.FirstOrDefault(option => string.Equals(option.Key, _scanSourceKey, StringComparison.OrdinalIgnoreCase)) ?? options[0];
            ScanSourceCombo.SelectedItem = desired;
            ApplyScanSource(desired.Key);
        }
        finally
        {
            _updatingScanSourceCombo = false;
        }
    }

    private void ApplyScanSource(string? key)
    {
        _activeScanRange = null;
        _activeMemoryBank = null;
        _scanBankIndex = 0;
        if (!string.IsNullOrWhiteSpace(key) && key.StartsWith("range:", StringComparison.OrdinalIgnoreCase))
        {
            var name = key[6..];
            var range = _scanRanges.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
            if (range != null)
            {
                _activeScanRange = range;
                _scanSourceKey = $"range:{range.Name}";
                return;
            }
        }
        else if (!string.IsNullOrWhiteSpace(key) && key.StartsWith("bank:", StringComparison.OrdinalIgnoreCase))
        {
            var name = key[5..];
            var bank = _memoryBanks.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
            if (bank != null)
            {
                _activeMemoryBank = bank;
                _scanSourceKey = $"bank:{bank.Name}";
                return;
            }
        }

        _scanSourceKey = "band";
    }

    private void ScanRangesButton_Click(object sender, RoutedEventArgs e)
    {
        var result = ScanRangesDialog.Show(this, _scanRanges);
        if (result == null) return;
        if (_scanning) StopScan(found: false);
        _scanRanges = result;
        RebuildScanSources();
        UpdateScanInfo();
        SaveSettings();
        ShowToast(_scanRanges.Count == 0 ? "Scan ranges cleared" : "Scan ranges updated");
    }

    private void MemoryBanksButton_Click(object sender, RoutedEventArgs e)
    {
        var result = MemoryBanksDialog.Show(this, _memoryBanks);
        if (result == null) return;
        if (_scanning) StopScan(found: false);
        _memoryBanks = result;
        RebuildScanSources();
        UpdateScanInfo();
        SaveSettings();
        ShowToast(_memoryBanks.Count == 0 ? "Memory banks cleared" : "Memory banks updated");
    }

    private void PriorityChannelButton_Click(object sender, RoutedEventArgs e)
    {
        var result = PriorityChannelDialog.Show(this, _priorityFrequencyHz, _priorityIntervalMs);
        if (result == null) return;
        _priorityFrequencyHz = PriorityPolicy.NormalizeFrequencyHz(result.FrequencyHz);
        _priorityIntervalMs = PriorityPolicy.NormalizeIntervalMs(result.IntervalMs);
        _priorityChecking = false;
        if (_scanning && !_scanHoldingSignal)
        {
            ApplyVfo(_scanNextFrequency);
            _scanDwellUntil = DateTime.UtcNow.AddMilliseconds(_scanDwellMs);
            _priorityNextCheckAt = DateTime.UtcNow.AddMilliseconds(_priorityIntervalMs);
            ScanStatusText.Text = "Scanning…";
        }

        UpdatePriorityUi();
        SaveSettings();
        ShowToast($"Priority channel: {_priorityFrequencyHz / 1e6:F3} MHz every {_priorityIntervalMs / 1000.0:0.#} s");
    }

    private void PrioritySwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _priorityEnabled = PrioritySwitch.IsChecked == true;
        if (!_priorityEnabled && _priorityChecking)
        {
            _priorityChecking = false;
            if (_scanning)
            {
                ApplyVfo(_scanNextFrequency);
                _scanDwellUntil = DateTime.UtcNow.AddMilliseconds(_scanDwellMs);
                ScanStatusText.Text = "Scanning…";
            }
        }

        if (_scanning) _priorityNextCheckAt = DateTime.UtcNow.AddMilliseconds(_priorityIntervalMs);
        UpdatePriorityUi();
        SaveSettings();
        ShowToast(_priorityEnabled ? "Priority scanning enabled" : "Priority scanning disabled");
    }

    private void UpdatePriorityUi()
    {
        if (PrioritySummaryText == null) return;
        var state = _priorityEnabled ? "On" : "Off";
        PrioritySummaryText.Text = $"Priority: {_priorityFrequencyHz / 1e6:F3} MHz every {_priorityIntervalMs / 1000.0:0.#} s · {state}";
    }

    private void UpdateScanSkipSummary()
    {
        if (ScanSkipSummaryText == null) return;
        ScanSkipSummaryText.Text = _scanSkipRanges.Count == 0
            ? "Skip list: none"
            : $"Skip list: {_scanSkipRanges.Count} entr{(_scanSkipRanges.Count == 1 ? "y" : "ies")}";
    }

    private void ScanSkipListButton_Click(object sender, RoutedEventArgs e)
    {
        var result = ScanSkipListDialog.Show(this, _scanSkipRanges);
        if (result == null) return;
        _scanSkipRanges = result;
        UpdateScanSkipSummary();
        SaveSettings();
        ShowToast(_scanSkipRanges.Count == 0 ? "Scan skip list cleared" : "Scan skip list updated");
    }

    private bool TryGetScanBounds(out double startHz, out double endHz, out double stepHz)
    {
        if (_activeMemoryBank != null)
        {
            startHz = endHz = stepHz = 0;
            return false;
        }

        if (_activeScanRange != null)
        {
            startHz = _activeScanRange.StartHz;
            endHz = _activeScanRange.EndHz;
            stepHz = _activeScanRange.StepHz;
            return true;
        }

        startHz = _currentBand.StartHz;
        endHz = _currentBand.EndHz;
        stepHz = _currentBand.StepHz;
        return true;
    }

    private double? FindNextScannableFrequency(double startFrequencyHz)
    {
        if (!TryGetScanBounds(out var startHz, out var endHz, out var stepHz) || stepHz <= 0) return null;
        var candidate = startFrequencyHz;
        var maxSteps = (int)Math.Ceiling((endHz - startHz) / stepHz) + 2;
        for (var i = 0; i < maxSteps; i++)
        {
            if (candidate < startHz || candidate > endHz)
            {
                candidate = startHz;
            }

            if (!ScanSkipListStore.Contains(_scanSkipRanges, candidate)) return candidate;
            candidate += stepHz;
        }

        return null;
    }

    private int? FindNextScannableBankIndex(int startIndex, bool includeStart)
    {
        var bank = _activeMemoryBank;
        if (bank == null || bank.Channels.Count == 0) return null;
        var count = bank.Channels.Count;
        var startOffset = includeStart ? 0 : 1;
        for (var offset = startOffset; offset < count + startOffset; offset++)
        {
            var index = ((startIndex + offset) % count + count) % count;
            if (!ScanSkipListStore.Contains(_scanSkipRanges, bank.Channels[index].FrequencyHz)) return index;
        }

        return null;
    }

    private bool AdvanceScanChannel(DateTime now)
    {
        if (_activeMemoryBank != null)
        {
            var nextIndex = FindNextScannableBankIndex(_scanBankIndex, includeStart: false);
            if (nextIndex == null)
            {
                StopScan(found: false);
                ShowToast("All channels in this bank are skipped.", error: true);
                return false;
            }

            _scanBankIndex = nextIndex.Value;
            _scanNextFrequency = _activeMemoryBank.Channels[_scanBankIndex].FrequencyHz;
        }
        else
        {
            if (!TryGetScanBounds(out _, out _, out var stepHz) || stepHz <= 0)
            {
                StopScan(found: false);
                return false;
            }

            var next = FindNextScannableFrequency(_scanNextFrequency + stepHz);
            if (next == null)
            {
                StopScan(found: false);
                var noun = _activeScanRange != null ? "range" : "band";
                ShowToast($"All channels in this {noun} are skipped.", error: true);
                return false;
            }

            _scanNextFrequency = next.Value;
        }

        ApplyVfo(_scanNextFrequency);
        _scanDwellUntil = now.AddMilliseconds(_scanDwellMs);
        return true;
    }

    private void StartStopButton_Click(object sender, RoutedEventArgs e)
    {
        if (_running)
        {
            var message = _recording
                ? "Stop the receiver? The current recording will be stopped and saved."
                : "Stop the receiver? Audio and decoding will pause until you start it again.";
            if (!ConfirmDialog.Show(this, "Stop receiver?", message, "Stop"))
            {
                return;
            }

            StopReceiver(showToast: true);
        }
        else
        {
            StartReceiver();
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (_fullScreen)
            {
                ExitFullScreen();
                e.Handled = true;
                return;
            }

            if (_miniMode)
            {
                SetMiniMode(false);
                e.Handled = true;
                return;
            }

            if (_scanning) StopScan(found: false);
            e.Handled = true;
            return;
        }

        if (!ShortcutGesture.TryGetShortcut(e, out var gesture)) return;
        if (!_shortcutActions.TryGetValue(gesture, out var action)) return;
        var editing = Keyboard.FocusedElement is TextBox or ComboBox or Slider;
        if (editing && !KeyboardShortcuts.IsSafeWhileEditing(gesture)) return;
        if (ExecuteShortcut(action))
        {
            e.Handled = true;
        }
    }

    private void ShowToast(string message, bool error = false)
    {
        ToastText.Text = message;
        ToastBorder.SetResourceReference(Border.BackgroundProperty, error ? "ToastErrorBackgroundBrush" : "ToastBackgroundBrush");
        ToastBorder.SetResourceReference(Border.BorderBrushProperty, error ? "ToastErrorBorderBrush" : "ToastBorderBrush");
        ToastBorder.BeginAnimation(OpacityProperty, null);
        ToastBorder.Opacity = 1;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void ToastTimer_Tick(object? sender, EventArgs e)
    {
        _toastTimer.Stop();
        var animation = new DoubleAnimation(0, TimeSpan.FromMilliseconds(350));
        ToastBorder.BeginAnimation(OpacityProperty, animation);
    }

    private static string FormatFrequencySpaced(double frequencyHz)
    {
        var text = (frequencyHz / 1e6).ToString("F6", CultureInfo.InvariantCulture);
        return text[..^3] + " " + text[^3..];
    }

    private static string FormatStep(double stepHz)
    {
        if (stepHz >= 1_000_000) return $"{stepHz / 1e6:0.###} MHz";
        if (stepHz >= 1000) return $"{stepHz / 1000.0:0.###} kHz";
        return $"{stepHz:0} Hz";
    }

    private static string FormatTime(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return time.TotalHours >= 1 ? time.ToString(@"hh\:mm\:ss") : time.ToString(@"mm\:ss");
    }

    private static string ShortTunerName(string tunerName)
    {
        if (tunerName.Contains("R820T", StringComparison.OrdinalIgnoreCase)) return "R820T";
        if (tunerName.Contains("R828D", StringComparison.OrdinalIgnoreCase)) return "R828D";
        if (tunerName.Contains("E4000", StringComparison.OrdinalIgnoreCase)) return "E4000";
        if (tunerName.Contains("FC0012", StringComparison.OrdinalIgnoreCase)) return "FC0012";
        if (tunerName.Contains("FC0013", StringComparison.OrdinalIgnoreCase)) return "FC0013";
        if (tunerName.Contains("FC2580", StringComparison.OrdinalIgnoreCase)) return "FC2580";
        if (tunerName.Contains("HackRF", StringComparison.OrdinalIgnoreCase)) return "HACKRF";
        if (tunerName.Contains("Airspy", StringComparison.OrdinalIgnoreCase)) return "AIRSPY";
        if (tunerName.Contains("SDRplay", StringComparison.OrdinalIgnoreCase) ||
            tunerName.Contains("RSP", StringComparison.OrdinalIgnoreCase)) return "SDRPLAY";
        if (tunerName.Contains("Lime", StringComparison.OrdinalIgnoreCase)) return "LIME";
        if (tunerName.Contains("PLUTO", StringComparison.OrdinalIgnoreCase)) return "PLUTO";
        if (tunerName.Contains("Funcube", StringComparison.OrdinalIgnoreCase)) return "FCD";
        if (tunerName.Contains("USRP", StringComparison.OrdinalIgnoreCase)) return "USRP";
        if (tunerName.Contains("Soapy", StringComparison.OrdinalIgnoreCase)) return "SOAPY";
        return "TUNER";
    }

    private sealed record ScanHistoryEntry(
        DateTimeOffset Timestamp,
        double FrequencyHz,
        double SignalDbfs,
        string SourceLabel,
        string Kind,
        string ToneText)
    {
        public override string ToString() =>
            $"{Timestamp:HH:mm:ss}  {FrequencyHz / 1e6:F6} MHz  {SignalDbfs:0.0} dBFS  {Kind} · {SourceLabel}";
    }

    private sealed record ToneOption(string Label, double Hz)
    {
        public override string ToString() => Label;
    }

    private void InitializeToneSquelchCombos()
    {
        CtcssToneCombo.ItemsSource = ToneSquelchPolicy.CtcssTones
            .Select(tone => new ToneOption(ToneSquelchPolicy.FormatCtcss(tone), tone))
            .ToList();
        DcsCodeCombo.ItemsSource = ToneSquelchPolicy.DcsCodes.ToList();
        if (DcsPolarityCombo != null)
        {
            DcsPolarityCombo.ItemsSource = new[] { "Normal", "Inverted" };
            DcsPolarityCombo.SelectedIndex = 0;
        }
    }

    private void SelectDcsPolarity(DcsPolarity polarity)
    {
        var wasUpdating = _updatingToneSquelch;
        _updatingToneSquelch = true;
        try
        {
            if (DcsPolarityCombo != null)
            {
                DcsPolarityCombo.SelectedIndex = ToneSquelchPolicy.NormalizePolarity(polarity) == DcsPolarity.Inverted ? 1 : 0;
            }
        }
        finally
        {
            _updatingToneSquelch = wasUpdating;
        }
    }

    private DcsPolarity GetSelectedDcsPolarity() =>
        DcsPolarityCombo?.SelectedIndex == 1 ? DcsPolarity.Inverted : DcsPolarity.Normal;

    private void SelectCtcssTone(double hz)
    {
        var wasUpdating = _updatingToneSquelch;
        _updatingToneSquelch = true;
        try
        {
            var normalized = ToneSquelchPolicy.NormalizeCtcss(hz);
            var index = -1;
            if (CtcssToneCombo.ItemsSource is IEnumerable<ToneOption> options)
            {
                index = options.ToList().FindIndex(option => Math.Abs(option.Hz - normalized) < 0.01);
            }

            CtcssToneCombo.SelectedIndex = index >= 0 ? index : 0;
        }
        finally
        {
            _updatingToneSquelch = wasUpdating;
        }
    }

    private double GetSelectedCtcssHz() =>
        CtcssToneCombo.SelectedItem is ToneOption option ? option.Hz : ToneSquelchPolicy.NormalizeCtcss(_ctcssToneHz);

    private void SelectDcsCode(string? code)
    {
        var wasUpdating = _updatingToneSquelch;
        _updatingToneSquelch = true;
        try
        {
            var normalized = ToneSquelchPolicy.NormalizeDcs(code);
            var index = -1;
            if (DcsCodeCombo.ItemsSource is IEnumerable<string> codes)
            {
                index = codes.ToList().FindIndex(candidate => string.Equals(candidate, normalized, StringComparison.Ordinal));
            }

            DcsCodeCombo.SelectedIndex = index >= 0 ? index : 0;
        }
        finally
        {
            _updatingToneSquelch = wasUpdating;
        }
    }

    private string GetSelectedDcsCode() =>
        DcsCodeCombo.SelectedItem as string ?? ToneSquelchPolicy.NormalizeDcs(_dcsCode);

    private void SelectSquelchModeCombo(SquelchMode mode)
    {
        var wasUpdating = _updatingToneSquelch;
        _updatingToneSquelch = true;
        try
        {
            SquelchModeCombo.SelectedIndex = SquelchPolicy.NormalizeMode(mode) switch
            {
                SquelchMode.Off => 0,
                SquelchMode.Ctcss => 2,
                SquelchMode.Dcs => 3,
                _ => 1,
            };
        }
        finally
        {
            _updatingToneSquelch = wasUpdating;
        }
    }

    private void SquelchModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingToneSquelch) return;
        if (SquelchModeCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        if (!SquelchPolicy.TryParseMode(tag, out var mode)) return;
        _squelchMode = mode;
        if (mode == SquelchMode.Ctcss) _ctcssToneHz = GetSelectedCtcssHz();
        if (mode == SquelchMode.Dcs) _dcsCode = GetSelectedDcsCode();
        UpdateToneSquelchUi();
        ApplyToneSquelchSettings(showToast: false);
        SaveSettings();
    }

    private void CtcssToneCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingToneSquelch) return;
        _ctcssToneHz = GetSelectedCtcssHz();
        UpdateToneSquelchUi();
        if (_squelchMode == SquelchMode.Ctcss) ApplyToneSquelchSettings(showToast: false);
        SaveSettings();
    }

    private void DcsCodeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingToneSquelch) return;
        _dcsCode = GetSelectedDcsCode();
        UpdateToneSquelchUi();
        if (_squelchMode == SquelchMode.Dcs) ApplyToneSquelchSettings(showToast: false);
        SaveSettings();
    }

    private void DcsPolarityCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingToneSquelch) return;
        _dcsPolarity = GetSelectedDcsPolarity();
        UpdateToneSquelchUi();
        if (_squelchMode == SquelchMode.Dcs) ApplyToneSquelchSettings(showToast: false);
        SaveSettings();
    }

    private void ToneScanDurationBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing) return;
        if (!int.TryParse(ToneScanDurationBox.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) ||
            seconds is < 1 or > 60)
        {
            return;
        }

        _toneScanDurationSeconds = seconds;
        SaveSettings();
    }

    private void UpdateToneSquelchUi()
    {
        if (ToneSquelchPanel == null) return;
        var showPanel = _squelchMode is SquelchMode.Ctcss or SquelchMode.Dcs;
        ToneSquelchPanel.Visibility = showPanel ? Visibility.Visible : Visibility.Collapsed;
        CtcssToneCombo.Visibility = _squelchMode == SquelchMode.Ctcss ? Visibility.Visible : Visibility.Collapsed;
        DcsCodeCombo.Visibility = _squelchMode == SquelchMode.Dcs ? Visibility.Visible : Visibility.Collapsed;
        if (DcsPolarityCombo != null)
        {
            DcsPolarityCombo.Visibility = _squelchMode == SquelchMode.Dcs ? Visibility.Visible : Visibility.Collapsed;
            if (DcsPolarityLabel != null) DcsPolarityLabel.Visibility = DcsPolarityCombo.Visibility;
        }

        if (SquelchSlider != null)
        {
            var showLevel = _squelchMode == SquelchMode.Level;
            SquelchSlider.Visibility = showLevel ? Visibility.Visible : Visibility.Collapsed;
            if (SquelchLevelLabel != null) SquelchLevelLabel.Visibility = SquelchSlider.Visibility;
            if (SquelchValue != null) SquelchValue.Visibility = SquelchSlider.Visibility;
        }
        if (!_toneScanActive && ToneSquelchHint != null)
        {
            ToneSquelchHint.Text = _squelchMode switch
            {
                SquelchMode.Ctcss => $"CTCSS tone squelch {ToneSquelchPolicy.FormatCtcss(_ctcssToneHz)} · opens when the tone matches",
                SquelchMode.Dcs => $"DCS code squelch {ToneSquelchPolicy.FormatDcs(_dcsCode)}{(_dcsPolarity == DcsPolarity.Inverted ? " (inverted)" : string.Empty)} · opens when the code matches",
                SquelchMode.Off => "Squelch off · audio always open",
                _ => "Level squelch · threshold from -100 to 0 dBFS",
            };
        }
    }

    private void ApplyToneSquelchSettings(bool showToast)
    {
        _engine.SetSquelchMode(_squelchMode, _ctcssToneHz, _dcsCode, _dcsPolarity);
        UpdateSquelchLabel();
        UpdateToneSquelchUi();
        UpdateScanTimingUi();
        if (showToast) ShowToast($"Squelch: {SquelchPolicy.FormatSummary(_squelchMode, _squelch, _ctcssToneHz, _dcsCode, _dcsPolarity)}");
    }

    private void CycleSquelchMode()
    {
        var next = SquelchPolicy.NormalizeMode(_squelchMode) switch
        {
            SquelchMode.Off => SquelchMode.Level,
            SquelchMode.Level => SquelchMode.Ctcss,
            SquelchMode.Ctcss => SquelchMode.Dcs,
            _ => SquelchMode.Off,
        };
        _squelchMode = next;
        SelectSquelchModeCombo(next);
        UpdateToneSquelchUi();
        ApplyToneSquelchSettings(showToast: false);
        SaveSettings();
        ShowToast($"Squelch: {SquelchPolicy.FormatSummary(_squelchMode, _squelch, _ctcssToneHz, _dcsCode, _dcsPolarity)}");
    }

    private void ApplyToneSquelchFromControl(SquelchMode mode, double ctcssHz, string? dcsCode)
    {
        _squelchMode = SquelchPolicy.NormalizeMode(mode);
        _ctcssToneHz = ToneSquelchPolicy.NormalizeCtcss(ctcssHz);
        _dcsCode = ToneSquelchPolicy.NormalizeDcs(dcsCode);
        SelectSquelchModeCombo(_squelchMode);
        SelectCtcssTone(_ctcssToneHz);
        SelectDcsCode(_dcsCode);
        ApplyToneSquelchSettings(showToast: false);
    }

    private void UpdateToneSquelchStatus(EngineStatus status)
    {
        _detectedCtcssHz = status.DetectedCtcssHz;
        _detectedDcsCode = status.DetectedDcsCode ?? string.Empty;
        _detectedDcsInverted = status.DetectedDcsInverted;
        if (ToneDetectedText != null)
        {
            var detectedTone = ToneSquelchPolicy.FormatDetectedTone(_detectedCtcssHz, _detectedDcsCode, _detectedDcsInverted);
            ToneDetectedText.Text = detectedTone.Length > 0 ? $"Detected {detectedTone}" : "Tone detected: —";
        }

        if (_toneScanActive)
        {
            if (_detectedDcsCode.Length > 0)
            {
                AddToneScanCount((_detectedDcsInverted ? "dcs-inv:" : "dcs:") + _detectedDcsCode);
            }

            if (_detectedCtcssHz > 0) AddToneScanCount("ctcss:" + _detectedCtcssHz.ToString("0.0", CultureInfo.InvariantCulture));
            var best = _toneScanCounts.OrderByDescending(pair => pair.Value).Select(pair => pair.Key).FirstOrDefault();
            if (ToneSquelchHint != null && best != null)
            {
                ToneSquelchHint.Text = best.StartsWith("dcs-inv:", StringComparison.Ordinal)
                    ? $"Scanning for tone… detected DCS {best[8..]} (inverted)"
                    : best.StartsWith("dcs:", StringComparison.Ordinal)
                        ? $"Scanning for tone… detected DCS {best[4..]}"
                        : $"Scanning for tone… detected CTCSS {ToneSquelchPolicy.FormatCtcss(double.Parse(best[6..], CultureInfo.InvariantCulture))}";
            }

            return;
        }

        if (ToneSquelchHint != null && _squelchMode is SquelchMode.Ctcss or SquelchMode.Dcs)
        {
            var target = _squelchMode == SquelchMode.Ctcss
                ? $"CTCSS {ToneSquelchPolicy.FormatCtcss(_ctcssToneHz)}"
                : ToneSquelchPolicy.NormalizePolarity(_dcsPolarity) == DcsPolarity.Inverted
                    ? $"DCS {ToneSquelchPolicy.FormatDcs(_dcsCode)} (inverted)"
                    : $"DCS {ToneSquelchPolicy.FormatDcs(_dcsCode)}";
            var detectedTone = ToneSquelchPolicy.FormatDetectedTone(_detectedCtcssHz, _detectedDcsCode, _detectedDcsInverted);
            var detected = detectedTone.Length > 0 ? $"detected {detectedTone}" : "waiting for tone";
            ToneSquelchHint.Text = $"{target} · {detected}";
        }
    }

    private void AddToneScanCount(string key)
    {
        _toneScanCounts.TryGetValue(key, out var count);
        _toneScanCounts[key] = count + 1;
    }

    private void SetToneScanToggle(bool enabled)
    {
        var wasUpdating = _updatingToneScan;
        _updatingToneScan = true;
        try
        {
            ToneScanToggle.IsChecked = enabled;
        }
        finally
        {
            _updatingToneScan = wasUpdating;
        }
    }

    private void ToneScanToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing || _updatingToneScan) return;
        if (ToneScanToggle.IsChecked == true)
        {
            if (!_running)
            {
                SetToneScanToggle(false);
                ShowToast("Start the receiver before scanning tones.", error: true);
                return;
            }

            StartToneScan();
        }
        else
        {
            CancelToneScan();
        }
    }

    private void StartToneScan()
    {
        _toneScanActive = true;
        _toneScanCounts.Clear();
        _toneScanLastShownRemaining = -1;
        _toneScanEndsAt = DateTime.UtcNow.AddSeconds(_toneScanDurationSeconds);
        ToneScanToggle.Content = "Stop scan";
        if (ToneSquelchHint != null) ToneSquelchHint.Text = $"Scanning for CTCSS/DCS tone… {_toneScanDurationSeconds} s";
        ShowToast($"Scanning for CTCSS/DCS tone ({_toneScanDurationSeconds} s)");
    }

    private void CancelToneScan()
    {
        if (!_toneScanActive) return;
        _toneScanActive = false;
        _toneScanCounts.Clear();
        SetToneScanToggle(false);
        ToneScanToggle.Content = "Scan tones";
        UpdateToneSquelchUi();
        ShowToast("Tone scan cancelled");
    }

    private void UpdateToneScan(DateTime now)
    {
        if (!_toneScanActive) return;
        var remaining = (int)Math.Ceiling(Math.Max(0, (_toneScanEndsAt - now).TotalSeconds));
        if (remaining != _toneScanLastShownRemaining)
        {
            _toneScanLastShownRemaining = remaining;
            if (ToneSquelchHint != null && _toneScanCounts.Count == 0)
            {
                ToneSquelchHint.Text = $"Scanning for CTCSS/DCS tone… {remaining} s remaining";
            }
        }

        if (now >= _toneScanEndsAt) FinishToneScan();
    }

    private void FinishToneScan()
    {
        _toneScanActive = false;
        SetToneScanToggle(false);
        ToneScanToggle.Content = "Scan tones";
        var best = _toneScanCounts.OrderByDescending(pair => pair.Value).Select(pair => pair.Key).FirstOrDefault();
        if (best != null && (best.StartsWith("dcs:", StringComparison.Ordinal) || best.StartsWith("dcs-inv:", StringComparison.Ordinal)))
        {
            var inverted = best.StartsWith("dcs-inv:", StringComparison.Ordinal);
            _squelchMode = SquelchMode.Dcs;
            _dcsCode = ToneSquelchPolicy.NormalizeDcs(inverted ? best[8..] : best[4..]);
            _dcsPolarity = inverted ? DcsPolarity.Inverted : DcsPolarity.Normal;
            SelectSquelchModeCombo(_squelchMode);
            SelectDcsCode(_dcsCode);
            SelectDcsPolarity(_dcsPolarity);
            ApplyToneSquelchSettings(showToast: false);
            ShowToast($"Tone scan: DCS {_dcsCode}{(inverted ? " (inverted)" : string.Empty)}");
        }
        else if (best != null && best.StartsWith("ctcss:", StringComparison.Ordinal) &&
                 double.TryParse(best[6..], NumberStyles.Float, CultureInfo.InvariantCulture, out var hz))
        {
            _squelchMode = SquelchMode.Ctcss;
            _ctcssToneHz = ToneSquelchPolicy.NormalizeCtcss(hz);
            SelectSquelchModeCombo(_squelchMode);
            SelectCtcssTone(_ctcssToneHz);
            ApplyToneSquelchSettings(showToast: false);
            ShowToast($"Tone scan: CTCSS {ToneSquelchPolicy.FormatCtcss(_ctcssToneHz)}");
        }
        else
        {
            if (ToneSquelchHint != null) ToneSquelchHint.Text = "No CTCSS tone or DCS code detected";
            ShowToast("No CTCSS/DCS tone detected", error: true);
        }

        _toneScanCounts.Clear();
        SaveSettings();
    }

    private void UpdateRepeaterUi()
    {
        if (RepeaterSummaryText == null) return;
        RepeaterSummaryText.Text = RepeaterShiftPolicy.FormatSummary(_repeaterShift, _repeaterOffsetHz, _currentVfo);
    }

    private void RepeaterShiftCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingRepeater) return;
        if (RepeaterShiftCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        if (!RepeaterShiftPolicy.TryParseMode(tag, out var mode)) return;
        _repeaterShift = mode;
        UpdateRepeaterUi();
        SaveSettings();
    }

    private void RepeaterApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (!double.TryParse(RepeaterOffsetBox.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var offsetKHz) ||
            !double.IsFinite(offsetKHz) || offsetKHz <= 0)
        {
            ShowToast("Enter a repeater offset in kHz, for example 600.", error: true);
            return;
        }

        _repeaterOffsetHz = RepeaterShiftPolicy.NormalizeOffsetHz(offsetKHz * 1000.0);
        _updatingRepeater = true;
        RepeaterOffsetBox.Text = (_repeaterOffsetHz / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
        _updatingRepeater = false;
        UpdateRepeaterUi();
        SaveSettings();
        ShowToast($"Repeater: {RepeaterShiftPolicy.FormatSummary(_repeaterShift, _repeaterOffsetHz, _currentVfo)}");
    }

    private void ApplyRepeaterFromControl(RepeaterShiftMode mode, double offsetHz)
    {
        _repeaterShift = RepeaterShiftPolicy.NormalizeMode(mode);
        _repeaterOffsetHz = RepeaterShiftPolicy.NormalizeOffsetHz(offsetHz);
        var wasUpdating = _updatingRepeater;
        _updatingRepeater = true;
        try
        {
            RepeaterShiftCombo.SelectedIndex = _repeaterShift switch
            {
                RepeaterShiftMode.Plus => 1,
                RepeaterShiftMode.Minus => 2,
                _ => 0,
            };
            RepeaterOffsetBox.Text = (_repeaterOffsetHz / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
        }
        finally
        {
            _updatingRepeater = wasUpdating;
        }

        UpdateRepeaterUi();
    }

    private void Display_MarkersChanged()
    {
        UpdateMarkerSummary();
    }

    private void UpdateMarkerSummary()
    {
        if (MarkerSummaryText == null) return;
        MarkerSummaryText.Text = SpectrumMarkerPolicy.FormatMarkerSummary(Display.MarkerAFrequency, Display.MarkerBFrequency);
    }

    private void MarkerASetButton_Click(object sender, RoutedEventArgs e)
    {
        Display.SetMarkers(_currentVfo, Display.MarkerBFrequency);
        UpdateMarkerSummary();
        ShowToast($"Marker A: {SpectrumMarkerPolicy.FormatFrequency(_currentVfo)}");
    }

    private void MarkerBSetButton_Click(object sender, RoutedEventArgs e)
    {
        Display.SetMarkers(Display.MarkerAFrequency, _currentVfo);
        UpdateMarkerSummary();
        ShowToast($"Marker B: {SpectrumMarkerPolicy.FormatFrequency(_currentVfo)}");
    }

    private void MarkerClearButton_Click(object sender, RoutedEventArgs e)
    {
        Display.SetMarkers(null, null);
        UpdateMarkerSummary();
        ShowToast("Markers cleared");
    }

    private void BandwidthMarkersSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _bandwidthMarkersEnabled = BandwidthMarkersSwitch.IsChecked == true;
        if (BandwidthMarkersValue != null) BandwidthMarkersValue.Text = _bandwidthMarkersEnabled ? "On" : "Off";
        Display.SetBandwidthMarkersEnabled(_bandwidthMarkersEnabled);
    }

    private void EditColorMapButton_Click(object sender, RoutedEventArgs e)
    {
        EditWaterfallColorMap();
    }

    private void EditWaterfallColorMap()
    {
        var current = _waterfallCustomMap.Length > 0
            ? _waterfallCustomMap
            : WaterfallColorMap.Serialize(WaterfallColorMap.DefaultStops);
        var result = WaterfallColorMapDialog.Show(this, current);
        if (result == null)
        {
            if (_waterfallCustomMap.Length == 0)
            {
                _updatingWaterfallPalette = true;
                WaterfallPaletteCombo.SelectedIndex = PaletteIndex(GetSelectedWaterfallPalette());
                _updatingWaterfallPalette = false;
            }

            return;
        }

        _waterfallCustomMap = result;
        _updatingWaterfallPalette = true;
        WaterfallPaletteCombo.SelectedIndex = 8;
        _updatingWaterfallPalette = false;
        ApplyDisplayAppearance();
        ShowToast("Waterfall color map updated");
    }

    private void SetScanHistorySwitch(bool enabled)
    {
        var wasInitializing = _initializing;
        _initializing = true;
        ScanHistorySwitch.IsChecked = enabled;
        _initializing = wasInitializing;
    }

    private void ScanHistorySwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _scanHistoryLogEnabled = ScanHistorySwitch.IsChecked == true;
        if (_scanHistoryLogEnabled)
        {
            if (_running)
            {
                try
                {
                    StartScanHistoryLog();
                }
                catch (Exception ex)
                {
                    _scanHistoryLogEnabled = false;
                    SetScanHistorySwitch(false);
                    ScanHistoryStatusText.Text = $"Could not start scan history log: {ex.Message}";
                    ShowToast($"Could not start scan history log: {ex.Message}", error: true);
                }
            }
            else
            {
                ScanHistoryStatusText.Text = "Scan history enabled · starts with receiver";
            }
        }
        else
        {
            StopScanHistoryLog(showToast: true, updateSwitch: false);
        }

        SaveSettings();
    }

    private void StartScanHistoryLog()
    {
        CloseScanHistoryWriter();
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(documents)) documents = AppContext.BaseDirectory;
        var path = ScanHistoryLog.CreateDefaultPath(Path.Combine(documents, "AetherSDR"), DateTimeOffset.Now);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.WriteLine(ScanHistoryLog.Header);
        writer.Flush();
        _scanHistoryWriter = writer;
        _scanHistoryPath = path;
        _scanHistoryRows = 0;
        SetScanHistorySwitch(true);
        ScanHistoryStatusText.Text = $"Logging scan hits · {Path.GetFileName(path)}";
    }

    private void CloseScanHistoryWriter()
    {
        var writer = _scanHistoryWriter;
        _scanHistoryWriter = null;
        if (writer == null) return;
        try
        {
            writer.Flush();
            writer.Dispose();
        }
        catch (Exception ex)
        {
            AppLog.Warning("Scan history log close failed", ex);
        }
    }

    private void StopScanHistoryLog(bool showToast = false, bool updateSwitch = true)
    {
        var path = _scanHistoryPath;
        CloseScanHistoryWriter();
        _scanHistoryPath = null;
        if (updateSwitch) SetScanHistorySwitch(false);
        if (ScanHistoryStatusText != null)
        {
            ScanHistoryStatusText.Text = path != null
                ? $"Saved {Path.GetFileName(path)} · {_scanHistoryRows} hits"
                : _scanHistoryLogEnabled ? "Scan history enabled · starts with receiver" : "Not logging scan history";
        }

        if (showToast && path != null) ShowToast($"Scan history saved · {Path.GetFileName(path)}");
    }

    private void RecordScanHit(double frequencyHz, double signalDbfs, string source, string kind)
    {
        var now = DateTime.UtcNow;
        if (Math.Abs(frequencyHz - _lastScanHitFrequency) < 1.0 && now - _lastScanHitAt < TimeSpan.FromSeconds(2))
        {
            return;
        }

        _lastScanHitFrequency = frequencyHz;
        _lastScanHitAt = now;
        var timestamp = DateTimeOffset.Now;
        var sourceLabel = string.IsNullOrWhiteSpace(source) || source == "band" ? "Band" : source.StartsWith("range:", StringComparison.OrdinalIgnoreCase) ? source[6..] : source.StartsWith("bank:", StringComparison.OrdinalIgnoreCase) ? source[5..] : source;
        var toneText = ToneSquelchPolicy.FormatDetectedTone(_detectedCtcssHz, _detectedDcsCode, _detectedDcsInverted);
        var kindWithTone = toneText.Length > 0 ? $"{kind} · {toneText}" : kind;
        var entry = new ScanHistoryEntry(timestamp, frequencyHz, signalDbfs, sourceLabel, kindWithTone, toneText);
        _scanHistoryEntries.Insert(0, entry);
        if (_scanHistoryEntries.Count > 50) _scanHistoryEntries.RemoveAt(_scanHistoryEntries.Count - 1);
        ScanHistoryList.ItemsSource = null;
        ScanHistoryList.ItemsSource = _scanHistoryEntries;

        var writer = _scanHistoryWriter;
        if (writer == null) return;
        try
        {
            var row = new ScanHistoryRow(timestamp, frequencyHz, _currentMode.ToString(), signalDbfs, sourceLabel, kindWithTone);
            writer.WriteLine(ScanHistoryLog.FormatRow(row));
            writer.Flush();
            _scanHistoryRows++;
            ScanHistoryStatusText.Text = $"Logging {_scanHistoryRows} hits · {Path.GetFileName(_scanHistoryPath ?? string.Empty)}";
        }
        catch (Exception ex)
        {
            AppLog.Warning("Scan history logging failed", ex);
            StopScanHistoryLog(showToast: false, updateSwitch: true);
            ShowToast($"Scan history logging stopped: {ex.Message}", error: true);
        }
    }

    private ScanHistoryEntry? SelectedScanHistoryEntry => ScanHistoryList?.SelectedItem as ScanHistoryEntry;

    private void ScanHistoryList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => TuneToSelectedScanHit();

    private void ScanHistoryTuneButton_Click(object sender, RoutedEventArgs e) => TuneToSelectedScanHit();

    private void TuneToSelectedScanHit()
    {
        var entry = SelectedScanHistoryEntry;
        if (entry == null)
        {
            ShowToast("Select a scan history entry first.", error: true);
            return;
        }

        StopScan(found: false);
        ApplyTuneTo(entry.FrequencyHz);
        ShowToast($"Tuned to scan hit {entry.FrequencyHz / 1e6:F6} MHz");
    }

    private void ScanHistoryStoreButton_Click(object sender, RoutedEventArgs e)
    {
        var entry = SelectedScanHistoryEntry;
        if (entry == null)
        {
            ShowToast("Select a scan history entry first.", error: true);
            return;
        }

        var bank = _activeMemoryBank ?? _memoryBanks.FirstOrDefault();
        if (bank == null)
        {
            bank = new MemoryBank { Name = "Scan hits" };
            _memoryBanks.Add(bank);
        }

        if (bank.Channels.Any(channel => Math.Abs(channel.FrequencyHz - entry.FrequencyHz) < 1.0))
        {
            ShowToast($"Already stored in {bank.Name}");
            return;
        }

        var name = entry.ToneText.Length > 0
            ? $"{entry.FrequencyHz / 1e6:F4} MHz {entry.ToneText}"
            : $"{entry.FrequencyHz / 1e6:F4} MHz";
        bank.Channels.Add(new MemoryChannel { Name = name, FrequencyHz = entry.FrequencyHz });
        RebuildScanSources();
        SaveSettings();
        ShowToast($"Stored {entry.FrequencyHz / 1e6:F4} MHz in {bank.Name}");
    }

    private void ScheduledActionsMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var result = ScheduledActionsDialog.Show(this, _scheduledActions, ExecuteScheduledAction);
        if (result == null) return;
        _scheduledActions = result;
        _scheduledActionFired.Clear();
        SaveSettings();
        ShowToast(_scheduledActions.Count == 0
            ? "Scheduled actions cleared"
            : $"Scheduled actions saved ({_scheduledActions.Count})");
    }

    private void UpdateScheduledActions(DateTime now)
    {
        if (_initializing || _shuttingDown || !_startupComplete || _scheduledActions.Count == 0 || _scheduledActionRunning) return;
        var cutoff = now.Date.AddDays(-1).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        if (_scheduledActionFired.Count > 0)
        {
            _scheduledActionFired.RemoveWhere(key => string.CompareOrdinal(key, cutoff) < 0);
        }

        _scheduledActionRunning = true;
        try
        {
            foreach (var action in _scheduledActions.ToArray())
            {
                if (!ScheduledActionPolicy.TryGetDueOccurrence(action, now, out var occurrence)) continue;
                var key = ScheduledActionPolicy.DueKey(action, occurrence);
                if (!_scheduledActionFired.Add(key)) continue;
                ExecuteScheduledAction(action);
            }
        }
        finally
        {
            _scheduledActionRunning = false;
        }
    }

    private void ExecuteScheduledAction(ScheduledAction action)
    {
        switch (action.Type)
        {
            case ScheduledActionType.StartReceiver:
                if (!_running)
                {
                    StartReceiver();
                    ShowToast("Scheduled: receiver started");
                }

                break;
            case ScheduledActionType.StopReceiver:
                if (_running)
                {
                    StopReceiver(showToast: false);
                    ShowToast("Scheduled: receiver stopped");
                }

                break;
            case ScheduledActionType.StartRecording:
                StartScheduledRecording();
                break;
            case ScheduledActionType.StopRecording:
                if (_recording)
                {
                    var path = StopRecordingInternal();
                    if (path != null) ShowToast($"Scheduled recording saved {Path.GetFileName(path)}");
                }

                break;
            case ScheduledActionType.TuneFrequency:
                if (FrequencyParser.TryParseHz(action.Parameter, out var hz))
                {
                    StopScan(found: false);
                    ApplyTuneTo(hz);
                    ShowToast($"Scheduled: tuned to {hz / 1e6:F6} MHz");
                }

                break;
        }
    }

    private void ProfilesButton_Click(object sender, RoutedEventArgs e)
    {
        var result = DeviceProfilesDialog.Show(this, CaptureSettings, _startupProfile, _profileAutoSelectByBand, _profileAutoSelectBySerial);
        if (result == null) return;
        var previousStartup = _startupProfile;
        var previousAutoBand = _profileAutoSelectByBand;
        var previousAutoSerial = _profileAutoSelectBySerial;
        _startupProfile = ProfileStore.NormalizeName(result.StartupProfile);
        _profileAutoSelectByBand = result.AutoSelectByBand;
        _profileAutoSelectBySerial = result.AutoSelectBySerial;
        if (result.LoadProfilePath != null)
        {
            ApplyProfileHot(result.LoadProfilePath);
            return;
        }

        if (!string.Equals(previousStartup, _startupProfile, StringComparison.OrdinalIgnoreCase) ||
            previousAutoBand != _profileAutoSelectByBand ||
            previousAutoSerial != _profileAutoSelectBySerial)
        {
            SaveSettings();
            ShowToast(_startupProfile.Length == 0 ? "Startup profile cleared" : $"Startup profile: {_startupProfile}");
        }
    }

    private void ApplyProfileHot(string path)
    {
        var settings = ProfileStore.Load(path);
        settings.StartupProfile = _startupProfile;
        settings.ProfileAutoSelectByBand = _profileAutoSelectByBand;
        settings.ProfileAutoSelectBySerial = _profileAutoSelectBySerial;
        var wasRunning = _running;
        if (wasRunning) StopReceiver(showToast: false);
        ApplySettings(settings, hotApply: true);
        SaveSettings();
        if (wasRunning) StartReceiver();
        ShowToast($"Applied profile: {ProfileStore.DisplayName(path)}");
    }

    private void ControlInterfacesSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        ControlInterfacesStatusText.Text = "Changes pending · click Apply control interfaces";
    }

    private void ControlInterfacesInput_Changed(object sender, TextChangedEventArgs e)
    {
        if (_initializing) return;
        ControlInterfacesStatusText.Text = "Changes pending · click Apply control interfaces";
    }

    private void ControlInterfacesApplyButton_Click(object sender, RoutedEventArgs e)
    {
        ApplyControlInterfaces(showToast: true, save: true);
    }

    private void ControlServerHost_Error(string message)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => ControlServerHost_Error(message)));
            return;
        }

        if (_shuttingDown) return;
        var isNew = !string.Equals(_controlInterfaceError, message, StringComparison.Ordinal);
        _controlInterfaceError = message;
        AppLog.Warning($"Control interface error: {message}");
        var active = _controlServerHost.ActiveOptions;
        var running = _controlServerHost.ApiRunning || _controlServerHost.TciRunning || _controlServerHost.CatRunning;
        ControlInterfacesStatusText.Text = active != null && running
            ? $"Control interfaces error: {message} · still running: {string.Join(" · ", FormatControlParts(active))}"
            : $"Control interfaces error: {message}";
        if (isNew) ShowToast($"Control interface error: {message}", error: true);
    }

    private static List<string> FormatControlParts(ControlServerOptions options)
    {
        var parts = new List<string>();
        if (options.ApiEnabled) parts.Add($"API :{options.ApiPort}");
        if (options.TciEnabled) parts.Add($"TCI :{options.TciPort}");
        if (options.CatEnabled) parts.Add($"CAT :{options.CatPort}");
        if (!string.IsNullOrEmpty(options.ControlToken) && (options.ApiEnabled || options.TciEnabled)) parts.Add("token required (API/TCI)");
        return parts;
    }

    private void UpdateControlInterfaceUi()
    {
        if (ControlApiSwitch == null) return;
        var wasInitializing = _initializing;
        _initializing = true;
        try
        {
            ControlApiSwitch.IsChecked = _controlApiEnabled;
            TciSwitch.IsChecked = _tciEnabled;
            CatSwitch.IsChecked = _catEnabled;
            ControlApiPortBox.Text = _controlApiPort.ToString(CultureInfo.InvariantCulture);
            TciPortBox.Text = _tciPort.ToString(CultureInfo.InvariantCulture);
            CatPortBox.Text = _catPort.ToString(CultureInfo.InvariantCulture);
            ControlTokenBox.Text = _controlToken;
        }
        finally
        {
            _initializing = wasInitializing;
        }

        var options = new ControlServerOptions(_controlApiEnabled, _controlApiPort, _tciEnabled, _tciPort, _catEnabled, _catPort, _controlToken);
        var parts = FormatControlParts(options);
        ControlInterfacesStatusText.Text = parts.Count == 0
            ? "Control interfaces off"
            : "Configured · " + string.Join(" · ", parts) + " · click Apply to start";
    }

    private static bool TryParsePort(string? text, int defaultPort, out int port)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            port = defaultPort;
            return true;
        }

        return int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) && port is >= 1 and <= 65535;
    }

    private bool ApplyControlInterfaces(bool showToast, bool save)
    {
        if (!TryParsePort(ControlApiPortBox.Text, 7356, out var apiPort) ||
            !TryParsePort(TciPortBox.Text, 50001, out var tciPort) ||
            !TryParsePort(CatPortBox.Text, 4532, out var catPort))
        {
            const string error = "Control interface ports must be whole numbers from 1 to 65535.";
            ControlInterfacesStatusText.Text = error;
            if (showToast) ShowToast(error, error: true);
            return false;
        }

        var token = ControlTokenBox.Text.Trim();
        if (token.Length > 128 || token.Contains(';') || token.Any(char.IsControl))
        {
            const string error = "Control token must be 128 characters or fewer and cannot contain semicolons or control characters.";
            ControlInterfacesStatusText.Text = error;
            if (showToast) ShowToast(error, error: true);
            return false;
        }

        _controlApiEnabled = ControlApiSwitch.IsChecked == true;
        _tciEnabled = TciSwitch.IsChecked == true;
        _catEnabled = CatSwitch.IsChecked == true;
        _controlApiPort = apiPort;
        _tciPort = tciPort;
        _catPort = catPort;
        _controlToken = token;
        var options = new ControlServerOptions(_controlApiEnabled, _controlApiPort, _tciEnabled, _tciPort, _catEnabled, _catPort, _controlToken);
        try
        {
            _controlHandlerAdapter ??= new ControlHandlerAdapter(this);
            _controlServerHost.Configure(_controlHandlerAdapter, options);
            _controlInterfaceError = string.Empty;
            var parts = FormatControlParts(options);
            ControlInterfacesStatusText.Text = parts.Count == 0
                ? "Control interfaces off"
                : "Running · " + string.Join(" · ", parts);
            if (showToast)
            {
                ShowToast(parts.Count == 0 ? "Control interfaces stopped" : "Control interfaces running · " + string.Join(" · ", parts));
            }

            if (save) SaveSettings();
            return true;
        }
        catch (Exception ex)
        {
            _controlInterfaceError = ex.Message;
            var active = _controlServerHost.ActiveOptions;
            if (active != null)
            {
                _controlApiEnabled = active.ApiEnabled;
                _controlApiPort = active.ApiPort;
                _tciEnabled = active.TciEnabled;
                _tciPort = active.TciPort;
                _catEnabled = active.CatEnabled;
                _catPort = active.CatPort;
                _controlToken = active.ControlToken ?? string.Empty;
                UpdateControlInterfaceUi();
                ControlInterfacesStatusText.Text = $"Control interfaces failed: {ex.Message} · still running: {string.Join(" · ", FormatControlParts(active))}";
            }
            else
            {
                ControlInterfacesStatusText.Text = $"Control interfaces failed: {ex.Message}";
            }

            if (showToast) ShowToast($"Control interfaces failed: {ex.Message}", error: true);
            return false;
        }
    }

    private ControlState GetControlState()
    {
        return new ControlState
        {
            FrequencyHz = _currentVfo,
            CenterFrequencyHz = _currentCenter,
            Mode = _currentMode.ToString(),
            BandwidthHz = _currentBandwidth,
            Volume = _volume,
            Muted = _muted,
            SquelchDb = _squelch,
            SquelchMode = _squelchMode.ToString(),
            CtcssHz = _ctcssToneHz,
            DcsCode = _dcsCode,
            DcsPolarity = _dcsPolarity,
            DetectedCtcssHz = _detectedCtcssHz,
            DetectedDcsCode = _detectedDcsCode,
            DetectedDcsInverted = _detectedDcsInverted,
            Ptt = _controlPtt,
            RitEnabled = _controlRitEnabled,
            RitOffsetHz = _controlRitOffsetHz,
            Split = _controlSplit,
            SampleRateHz = _running ? (int)Math.Round((double)_actualSampleRate) : (int)Math.Round((double)GetRequestedSampleRate()),
            AudioSampleRateHz = _audioOutputSampleRate,
            RepeaterShift = _repeaterShift.ToString(),
            RepeaterOffsetHz = _repeaterOffsetHz,
            RepeaterTxFrequencyHz = RepeaterShiftPolicy.ShiftedFrequency(_currentVfo, _repeaterShift, _repeaterOffsetHz),
            Running = _running,
            Recording = _recording,
            SignalDbfs = _lastSignalDbfs,
        };
    }

    private bool ApplyPttFromControl(bool transmit)
    {
        _controlPtt = transmit;
        ShowToast(transmit ? "PTT on · receive-only build (no transmitter)" : "PTT off");
        return true;
    }

    private bool ApplyRitFromControl(double offsetHz)
    {
        if (!double.IsFinite(offsetHz) || Math.Abs(offsetHz) > 10000.0) return false;
        _controlRitOffsetHz = Math.Round(offsetHz);
        _controlRitEnabled = Math.Abs(_controlRitOffsetHz) >= 0.5;
        var text = _controlRitEnabled ? string.Create(CultureInfo.InvariantCulture, $"{_controlRitOffsetHz:+0;-0;0} Hz") : "off";
        ShowToast("RIT " + text);
        return true;
    }

    private bool ApplySplitFromControl(bool split)
    {
        _controlSplit = split;
        ShowToast(split ? "Split on · receive-only build (no transmitter)" : "Split off");
        return true;
    }

    private bool ApplyFrequencyFromControl(double hz)
    {
        if (!double.IsFinite(hz) || hz <= 0) return false;
        StopScan(found: false);
        ApplyTuneTo(hz);
        return true;
    }

    private bool ApplyModeFromControl(DemodMode mode, double? bandwidthHz)
    {
        if (!Enum.IsDefined(typeof(DemodMode), mode)) return false;
        if (bandwidthHz.HasValue && (!double.IsFinite(bandwidthHz.Value) || bandwidthHz.Value <= 0)) return false;
        StopScan(found: false);
        if (_autoModeEnabled)
        {
            _autoModeEnabled = false;
            _initializing = true;
            AutoModeSwitch.IsChecked = false;
            _initializing = false;
            UpdateAutoModeUi();
            if (_running) _engine.SetAutoMode(false);
        }

        _currentMode = mode;
        _initializing = true;
        SetModeRadio(mode);
        _initializing = false;
        ConfigureBandwidthForMode(mode, bandwidthHz);
        return true;
    }

    private bool ApplyVolumeFromControl(double volume)
    {
        _volume = Math.Clamp(volume, 0.0, 1.0);
        _initializing = true;
        VolumeSlider.Value = _volume * 100.0;
        _initializing = false;
        UpdateVolumeLabel();
        _engine.SetVolume(_volume);
        return true;
    }

    private bool ApplyMutedFromControl(bool muted)
    {
        _muted = muted;
        _initializing = true;
        MuteToggle.IsChecked = muted;
        _initializing = false;
        ApplyMuteState();
        return true;
    }

    private bool ApplySquelchFromControl(double dbfs)
    {
        _squelch = SquelchPolicy.NormalizeThreshold(dbfs);
        _initializing = true;
        SquelchSlider.Value = _squelch;
        _initializing = false;
        UpdateSquelchLabel();
        _engine.SetSquelch(_squelch);
        return true;
    }

    private sealed class ControlHandlerAdapter : IControlHandler
    {
        private readonly MainWindow _window;

        public ControlHandlerAdapter(MainWindow window)
        {
            _window = window;
        }

        public ControlState GetState() => _window.Dispatcher.Invoke(_window.GetControlState);

        public bool SetFrequency(double frequencyHz) =>
            _window.Dispatcher.Invoke(() => _window.ApplyFrequencyFromControl(frequencyHz));

        public bool SetMode(DemodMode mode, double? bandwidthHz) =>
            _window.Dispatcher.Invoke(() => _window.ApplyModeFromControl(mode, bandwidthHz));

        public bool SetVolume(double volume) =>
            _window.Dispatcher.Invoke(() => _window.ApplyVolumeFromControl(volume));

        public bool SetMuted(bool muted) =>
            _window.Dispatcher.Invoke(() => _window.ApplyMutedFromControl(muted));

        public bool SetSquelch(double dbfs) =>
            _window.Dispatcher.Invoke(() => _window.ApplySquelchFromControl(dbfs));

        public bool SetSquelchMode(SquelchMode mode, double ctcssHz, string? dcsCode) =>
            _window.Dispatcher.Invoke(() =>
            {
                _window.ApplyToneSquelchFromControl(mode, ctcssHz, dcsCode);
                return true;
            });

        public bool SetRepeaterShift(RepeaterShiftMode mode, double offsetHz) =>
            _window.Dispatcher.Invoke(() =>
            {
                _window.ApplyRepeaterFromControl(mode, offsetHz);
                return true;
            });

        public bool StartReceiver() =>
            _window.Dispatcher.Invoke(() =>
            {
                if (_window._running) return true;
                _window.StartReceiver();
                return _window._running;
            });

        public bool StopReceiver() =>
            _window.Dispatcher.Invoke(() =>
            {
                if (!_window._running) return false;
                _window.StopReceiver(showToast: false);
                return !_window._running;
            });

        public bool SetPtt(bool transmit) =>
            _window.Dispatcher.Invoke(() => _window.ApplyPttFromControl(transmit));

        public bool SetRit(double offsetHz) =>
            _window.Dispatcher.Invoke(() => _window.ApplyRitFromControl(offsetHz));

        public bool SetSplit(bool enabled) =>
            _window.Dispatcher.Invoke(() => _window.ApplySplitFromControl(enabled));
    }

    private sealed record DetachablePanel(
        string Id,
        string Title,
        string? VisibilityKey,
        FrameworkElement Element,
        double Width,
        double Height,
        double MinWidth,
        double MinHeight,
        bool ScrollContent);

    private sealed record DockedPanelSlot(DependencyObject Parent, FrameworkElement Element, int Index);
}
