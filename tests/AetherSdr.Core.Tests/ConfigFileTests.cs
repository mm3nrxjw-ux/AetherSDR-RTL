using AetherSdr.Core.Dsp;
using AetherSdr.Core.Engine;
using AetherSdr.Core.Receivers;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class ConfigFileTests
{
    private static AppSettings SampleSettings() => new()
    {
        Theme = AppTheme.HighContrast,
        AccentColor = AppAccent.Purple,
        WheelMode = WheelBehavior.Step5kHz,
        DpiAwareness = DpiAwarenessMode.PerMonitor,
        FontScalePercent = 120,
        ShowFrequencyPanel = false,
        ShowAudioPanel = false,
        ShowStatusReceiver = false,
        ShowStatusTuner = false,
        ShowStatusHint = false,
        ShowStatusBuffer = false,
        ShortcutStepUp = "K",
        ShortcutToggleRecord = "Ctrl+Shift+R",
        ShortcutZoomIn = "Ctrl+Alt+P",
        ShortcutMinimizeToTray = "Ctrl+Shift+H",
        SelectedDeviceIndex = 2,
        PinnedDeviceSerial = "00000001",
        SelectedAudioDeviceId = "audio-device",
        AudioExclusiveMode = true,
        AudioLatencyMs = 40,
        AudioJitterBufferMs = 120,
        AudioOutputSampleRate = 96_000,
        AudioChannelMode = AudioChannelMode.MonoMix,
        AudioChannelMapping = AudioChannelMapping.Swap,
        SelectedSampleRate = 1_800_000,
        CustomSampleRateHz = 1_800_000,
        VfoFrequencyHz = 145_500_000,
        BandwidthHz = 12_500,
        Mode = DemodMode.NFM,
        SquelchDb = -55,
        Volume = 0.42,
        Muted = true,
        RecordFormat = RecordingFormat.Flac,
        RecordScheduleEnabled = true,
        RecordScheduleStart = "06:30",
        RecordScheduleStop = "07:45",
        RecordSplitMode = RecordingSplitMode.Duration,
        RecordSplitDurationSeconds = 120,
        RecordSplitSizeMb = 250,
        Ppm = 12,
        PpmHfOffset = 5,
        PpmVhfOffset = -8,
        PpmUhfOffset = 12,
        GainAuto = false,
        GainTenthDb = 197,
        GainStageTable = "{\"LNA\":120,\"Mixer\":45}",
        RtlGainDistribution = "3,2,16",
        RtlGainTable = "[0,30,60,120]",
        RtlUsbBufferCount = 32,
        RtlUsbBufferSizeKb = 512,
        SoapyStreamArgs = "{\"bufferLength\":\"4096\",\"WIRE\":\"CS16\"}",
        SoapyModuleSearchPaths = "[\"C:\\\\SoapySDR\\\\modules\",\"D:\\\\SDR\\\\modules\"]",
        TunerFilterBandwidth = TunerFilterBandwidthMode.Wide,
        RtlAgc = true,
        RtlAgcThreshold = 42,
        RtlAgcAttack = 9,
        RtlAgcDecay = 27,
        DirectSampling = DirectSamplingMode.Q,
        DeviceOpenRetries = 5,
        DeviceOpenTimeoutMs = 3500,
        ClockSource = "external",
        TimeSource = "PPS",
        Antenna = "RX2",
        OffsetTuningEnabled = true,
        OffsetTuningHz = 750_000,
        UpconverterEnabled = true,
        UpconverterLoHz = 100_000_000,
        UpconverterMode = UpconverterMode.Difference,
        GpioBandSwitchingEnabled = true,
        GpioBandTable = "{\"2m Ham\":{\"Bank\":\"gpio\",\"Value\":2},\"70cm Ham\":{\"Bank\":\"gpio\",\"Value\":4}}",
        GpioDirectionTable = "{\"gpio\":15}",
        DcOffsetMode = DcOffsetMode.Auto,
        DcOffsetManualI = 2.5,
        DcOffsetManualQ = -1.5,
        IqImbalanceEnabled = true,
        IqImbalanceAmplitudeDb = 1.25,
        IqImbalancePhaseDeg = -4.5,
        BiasTee = true,
        SelectedManufacturer = "Airspy",
        SelectedModelId = "airspy-r2",
        SwapIq = true,
        SwapIqProfiles = "{\"rtl-r820t|serial:00000001\":true}",
        FmStereoEnabled = false,
        FmDeEmphasis = FmDeEmphasisMode.Us75,
        FmPilotLockThresholdPercent = 2.5,
        FmStereoBlendPercent = 80,
        SsbOffsetHz = 1800,
        AutoModeEnabled = true,
        AgcMode = AgcMode.Slow,
        AgcTargetLevelPercent = 18,
        AgcAttackMs = 40,
        AgcReleaseMs = 500,
        AgcDecayMs = 900,
        CompressorEnabled = true,
        CompressorThresholdDb = -24,
        CompressorRatio = 8,
        CompressorAttackMs = 5,
        CompressorReleaseMs = 250,
        SignalScaleSPoints = true,
        SignalMeterOffsetDb = 6,
        GainCalibrationTable = "{\"FM Broadcast\":-1.5,\"2m Ham\":3}",
        NbEnabled = true,
        NbLevel = 70,
        AnlEnabled = true,
        AnlLevel = 60,
        NotchEnabled = true,
        NotchFrequencyHz = 1200,
        AutoNotchEnabled = true,
        AutoNotchLevel = 80,
        SpectralNrEnabled = true,
        SpectralNrMode = SpectralNoiseReductionMode.SpectralSubtraction,
        SpectralNrStrength = 72,
        AdaptiveFilterEnabled = true,
        AdaptiveFilterMode = AdaptiveFilterMode.Rls,
        AdaptiveFilterStrength = 64,
        EqualizerEnabled = true,
        EqualizerGains = "3,-2.5,0,6,0,-1.5,0,0,4,0",
        BandIndex = 4,
        StepHz = 12_500,
        BandPlan = "[{\"Name\":\"Airband Custom\",\"RangeLabel\":\"118-136 MHz\",\"StartHz\":118000000,\"EndHz\":136000000,\"DefaultHz\":121500000,\"StepHz\":12500,\"Mode\":\"NFM\",\"BandwidthHz\":12500}]",
        ScanDwellMs = 850,
        ScanResumeDelayMs = 2500,
        ScanSkipList = "145.5-146;433.92",
        ScanMode = ScanMode.Stop,
        ScanAutoThreshold = true,
        ScanSource = "range:CB",
        ScanRanges = "[{\"Name\":\"CB\"}]",
        MemoryBanks = "[{\"Name\":\"Local\"}]",
        PriorityEnabled = true,
        PriorityFrequencyHz = 121_500_000,
        PriorityIntervalMs = 3000,
        SpectrumHue = 210,
        SpectrumContrast = 1.4,
        SpectrumBrightness = 12,
        SpectrumSensitivity = -80,
        WaterfallHue = 45,
        WaterfallContrast = 0.8,
        WaterfallBrightness = -10,
        WaterfallSensitivity = -70,
        WaterfallPalette = WaterfallPalettePreset.Viridis,
        WaterfallGamma = 1.25,
        WaterfallRowsPerSecond = 45,
        WaterfallHistoryRows = 480,
        TraceMode = SpectrumTraceMode.MaxHold,
        PeakHoldDecayDbPerSecond = 3.5,
        SpectrumSmoothing = 35,
        GridDensity = SpectrumGridDensity.Dense,
        FrequencyAxisUnits = SpectrumFrequencyUnit.kHz,
        FrequencyLabelFormat = SpectrumLabelFormat.Detailed,
        FftSize = 8192,
        FftWindow = FftWindow.BlackmanHarris,
        FftAveraging = 8,
        FftOverlapPercent = 75,
        WindowWidth = 1600,
        WindowHeight = 900,
        WindowMaximized = true,
        LastMonitorId = "\\\\.\\DISPLAY2",
        MonitorLayouts = "\\\\.\\DISPLAY1|-1920|0|1400|900|0;\\\\.\\DISPLAY2|0|0|1600|900|1",
        DetachedPanels = "Frequency;Spectrum",
        DetachedPanelLayouts = "Frequency|\\\\.\\DISPLAY1|100|80|360|300|0;Spectrum|\\\\.\\DISPLAY2|-1920|40|1000|680|1",
        LeftPanelWidth = 280,
        RightPanelWidth = 360,
        PanelLayoutPresets = "[{\"Name\":\"Tuning\"}]",
        AlwaysOnTop = true,
        MiniMode = true,
    };

    [Fact]
    public void Ini_RoundTripsSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), $"aethersdr-config-{Guid.NewGuid():N}.ini");
        try
        {
            var settings = SampleSettings();
            ConfigFile.Save(settings, path);

            var text = File.ReadAllText(path);
            Assert.Contains("[Receiver]", text);
            Assert.Contains("[Audio]", text);
            Assert.Contains("[NoiseReduction]", text);
            Assert.Contains("[Display]", text);
            Assert.Contains("[Shortcuts]", text);
            Assert.Contains("[Window]", text);
            Assert.Contains("VfoFrequencyHz=145500000", text);
            Assert.Contains("Mode=NFM", text);
            Assert.Contains("AgcMode=Slow", text);
            Assert.Contains("AgcTargetLevelPercent=18", text);
            Assert.Contains("AgcAttackMs=40", text);
            Assert.Contains("AgcReleaseMs=500", text);
            Assert.Contains("AgcDecayMs=900", text);
            Assert.Contains("FmDeEmphasis=Us75", text);
            Assert.Contains("FmPilotLockThresholdPercent=2.5", text);
            Assert.Contains("FmStereoBlendPercent=80", text);
            Assert.Contains("DirectSampling=Q", text);
            Assert.Contains("RtlAgcThreshold=42", text);
            Assert.Contains("RtlAgcAttack=9", text);
            Assert.Contains("RtlAgcDecay=27", text);
            Assert.Contains("TimeSource=PPS", text);
            Assert.Contains("Antenna=RX2", text);
            Assert.Contains("UpconverterEnabled=true", text);
            Assert.Contains("UpconverterMode=Difference", text);
            Assert.Contains("UpconverterLoHz=100000000", text);
            Assert.Contains("GpioBandSwitchingEnabled=true", text);
            Assert.Contains("GpioBandTable=", text);
            Assert.Contains("GpioDirectionTable=", text);
            Assert.Contains("Theme=HighContrast", text);
            Assert.Contains("AccentColor=Purple", text);
            Assert.Contains("WheelMode=Step5kHz", text);
            Assert.Contains("DpiAwareness=PerMonitor", text);
            Assert.Contains("FontScalePercent=120", text);
            Assert.Contains("ShowFrequencyPanel=false", text);
            Assert.Contains("ShowStatusReceiver=false", text);
            Assert.Contains("ShowStatusBuffer=false", text);
            Assert.Contains("ShortcutStepUp=K", text);
            Assert.Contains("ShortcutToggleRecord=Ctrl+Shift+R", text);
            Assert.Contains("ShortcutZoomIn=Ctrl+Alt+P", text);
            Assert.Contains("ShortcutMinimizeToTray=Ctrl+Shift+H", text);
            Assert.Contains("WindowMaximized=true", text);
            Assert.Contains("LastMonitorId=\\\\.\\DISPLAY2", text);
            Assert.Contains("MonitorLayouts=\\\\.\\DISPLAY1|-1920|0|1400|900|0;\\\\.\\DISPLAY2|0|0|1600|900|1", text);
            Assert.Contains("DetachedPanels=Frequency;Spectrum", text);
            Assert.Contains("DetachedPanelLayouts=Frequency|\\\\.\\DISPLAY1|100|80|360|300|0;Spectrum|\\\\.\\DISPLAY2|-1920|40|1000|680|1", text);
            Assert.Contains("LeftPanelWidth=280", text);
            Assert.Contains("RightPanelWidth=360", text);
            Assert.Contains("PanelLayoutPresets=", text);
            Assert.Contains("GainStageTable={\"LNA\":120,\"Mixer\":45}", text);
            Assert.Contains("RtlGainDistribution=3,2,16", text);
            Assert.Contains("RtlGainTable=[0,30,60,120]", text);
            Assert.Contains("RtlUsbBufferCount=32", text);
            Assert.Contains("RtlUsbBufferSizeKb=512", text);
            Assert.Contains("SoapyStreamArgs={\"bufferLength\":\"4096\",\"WIRE\":\"CS16\"}", text);
            Assert.Contains("SoapyModuleSearchPaths=[\"C:\\\\SoapySDR\\\\modules\",\"D:\\\\SDR\\\\modules\"]", text);
            Assert.Contains("RecordFormat=Flac", text);
            Assert.Contains("RecordScheduleEnabled=true", text);
            Assert.Contains("RecordScheduleStart=06:30", text);
            Assert.Contains("RecordScheduleStop=07:45", text);
            Assert.Contains("RecordSplitMode=Duration", text);
            Assert.Contains("RecordSplitDurationSeconds=120", text);
            Assert.Contains("RecordSplitSizeMb=250", text);
            Assert.Contains("AudioExclusiveMode=true", text);
            Assert.Contains("AudioLatencyMs=40", text);
            Assert.Contains("AudioJitterBufferMs=120", text);
            Assert.Contains("AudioOutputSampleRate=96000", text);
            Assert.Contains("AudioChannelMode=MonoMix", text);
            Assert.Contains("AudioChannelMapping=Swap", text);
            Assert.Contains("WaterfallPalette=Viridis", text);
            Assert.Contains("WaterfallGamma=1.25", text);
            Assert.Contains("WaterfallRowsPerSecond=45", text);
            Assert.Contains("WaterfallHistoryRows=480", text);
            Assert.Contains("TraceMode=MaxHold", text);
            Assert.Contains("PeakHoldDecayDbPerSecond=3.5", text);
            Assert.Contains("SpectrumSmoothing=35", text);
            Assert.Contains("GridDensity=Dense", text);
            Assert.Contains("FrequencyAxisUnits=kHz", text);
            Assert.Contains("FrequencyLabelFormat=Detailed", text);
            Assert.Contains("FftSize=8192", text);
            Assert.Contains("FftWindow=BlackmanHarris", text);
            Assert.Contains("FftAveraging=8", text);
            Assert.Contains("FftOverlapPercent=75", text);
            Assert.Contains("SpectralNrEnabled=true", text);
            Assert.Contains("SpectralNrMode=SpectralSubtraction", text);
            Assert.Contains("SpectralNrStrength=72", text);
            Assert.Contains("AdaptiveFilterEnabled=true", text);
            Assert.Contains("AdaptiveFilterMode=Rls", text);
            Assert.Contains("AdaptiveFilterStrength=64", text);
            Assert.Contains("EqualizerEnabled=true", text);
            Assert.Contains("EqualizerGains=3,-2.5,0,6,0,-1.5,0,0,4,0", text);
            Assert.Contains("PpmHfOffset=5", text);
            Assert.Contains("PpmVhfOffset=-8", text);
            Assert.Contains("PpmUhfOffset=12", text);
            Assert.Contains("TunerFilterBandwidth=Wide", text);
            Assert.Contains("SwapIqProfiles={\"rtl-r820t|serial:00000001\":true}", text);
            Assert.Contains("GainCalibrationTable={\"FM Broadcast\":-1.5,\"2m Ham\":3}", text);
            Assert.Contains("AlwaysOnTop=true", text);
            Assert.Contains("MiniMode=true", text);
            Assert.Contains("PinnedDeviceSerial=00000001", text);
            Assert.Contains("DcOffsetMode=Auto", text);
            Assert.Contains("DcOffsetManualI=2.5", text);
            Assert.Contains("DcOffsetManualQ=-1.5", text);
            Assert.Contains("IqImbalanceEnabled=true", text);
            Assert.Contains("IqImbalanceAmplitudeDb=1.25", text);
            Assert.Contains("IqImbalancePhaseDeg=-4.5", text);

            var loaded = ConfigFile.Load(path);
            Assert.Equal(settings.Theme, loaded.Theme);
            Assert.Equal(settings.AccentColor, loaded.AccentColor);
            Assert.Equal(settings.WheelMode, loaded.WheelMode);
            Assert.Equal(settings.DpiAwareness, loaded.DpiAwareness);
            Assert.Equal(settings.FontScalePercent, loaded.FontScalePercent);
            Assert.Equal(settings.ShowFrequencyPanel, loaded.ShowFrequencyPanel);
            Assert.Equal(settings.ShowAudioPanel, loaded.ShowAudioPanel);
            Assert.Equal(settings.ShowStatusReceiver, loaded.ShowStatusReceiver);
            Assert.Equal(settings.ShowStatusTuner, loaded.ShowStatusTuner);
            Assert.Equal(settings.ShowStatusHint, loaded.ShowStatusHint);
            Assert.Equal(settings.ShowStatusBuffer, loaded.ShowStatusBuffer);
            Assert.Equal(settings.ShortcutStepUp, loaded.ShortcutStepUp);
            Assert.Equal(settings.ShortcutToggleRecord, loaded.ShortcutToggleRecord);
            Assert.Equal(settings.ShortcutZoomIn, loaded.ShortcutZoomIn);
            Assert.Equal(settings.ShortcutMinimizeToTray, loaded.ShortcutMinimizeToTray);
            Assert.Equal(settings.SelectedDeviceIndex, loaded.SelectedDeviceIndex);
            Assert.Equal(settings.PinnedDeviceSerial, loaded.PinnedDeviceSerial);
            Assert.Equal(settings.SelectedAudioDeviceId, loaded.SelectedAudioDeviceId);
            Assert.Equal(settings.AudioExclusiveMode, loaded.AudioExclusiveMode);
            Assert.Equal(settings.AudioLatencyMs, loaded.AudioLatencyMs);
            Assert.Equal(settings.AudioJitterBufferMs, loaded.AudioJitterBufferMs);
            Assert.Equal(settings.AudioOutputSampleRate, loaded.AudioOutputSampleRate);
            Assert.Equal(settings.AudioChannelMode, loaded.AudioChannelMode);
            Assert.Equal(settings.AudioChannelMapping, loaded.AudioChannelMapping);
            Assert.Equal(settings.SelectedSampleRate, loaded.SelectedSampleRate);
            Assert.Equal(settings.CustomSampleRateHz, loaded.CustomSampleRateHz);
            Assert.Equal(settings.VfoFrequencyHz, loaded.VfoFrequencyHz);
            Assert.Equal(settings.BandwidthHz, loaded.BandwidthHz);
            Assert.Equal(settings.Mode, loaded.Mode);
            Assert.Equal(settings.SquelchDb, loaded.SquelchDb);
            Assert.Equal(settings.Volume, loaded.Volume);
            Assert.Equal(settings.Muted, loaded.Muted);
            Assert.Equal(settings.RecordFormat, loaded.RecordFormat);
            Assert.Equal(settings.RecordScheduleEnabled, loaded.RecordScheduleEnabled);
            Assert.Equal(settings.RecordScheduleStart, loaded.RecordScheduleStart);
            Assert.Equal(settings.RecordScheduleStop, loaded.RecordScheduleStop);
            Assert.Equal(settings.RecordSplitMode, loaded.RecordSplitMode);
            Assert.Equal(settings.RecordSplitDurationSeconds, loaded.RecordSplitDurationSeconds);
            Assert.Equal(settings.RecordSplitSizeMb, loaded.RecordSplitSizeMb);
            Assert.Equal(settings.Ppm, loaded.Ppm);
            Assert.Equal(settings.PpmHfOffset, loaded.PpmHfOffset);
            Assert.Equal(settings.PpmVhfOffset, loaded.PpmVhfOffset);
            Assert.Equal(settings.PpmUhfOffset, loaded.PpmUhfOffset);
            Assert.Equal(settings.GainAuto, loaded.GainAuto);
            Assert.Equal(settings.GainTenthDb, loaded.GainTenthDb);
            Assert.Equal(settings.GainStageTable, loaded.GainStageTable);
            Assert.Equal(settings.RtlGainDistribution, loaded.RtlGainDistribution);
            Assert.Equal(settings.RtlGainTable, loaded.RtlGainTable);
            Assert.Equal(settings.RtlAgc, loaded.RtlAgc);
            Assert.Equal(settings.RtlAgcThreshold, loaded.RtlAgcThreshold);
            Assert.Equal(settings.RtlAgcAttack, loaded.RtlAgcAttack);
            Assert.Equal(settings.RtlAgcDecay, loaded.RtlAgcDecay);
            Assert.Equal(settings.DirectSampling, loaded.DirectSampling);
            Assert.Equal(settings.DeviceOpenRetries, loaded.DeviceOpenRetries);
            Assert.Equal(settings.DeviceOpenTimeoutMs, loaded.DeviceOpenTimeoutMs);
            Assert.Equal(settings.ClockSource, loaded.ClockSource);
            Assert.Equal(settings.TimeSource, loaded.TimeSource);
            Assert.Equal(settings.Antenna, loaded.Antenna);
            Assert.Equal(settings.OffsetTuningEnabled, loaded.OffsetTuningEnabled);
            Assert.Equal(settings.OffsetTuningHz, loaded.OffsetTuningHz);
            Assert.Equal(settings.UpconverterEnabled, loaded.UpconverterEnabled);
            Assert.Equal(settings.UpconverterLoHz, loaded.UpconverterLoHz);
            Assert.Equal(settings.UpconverterMode, loaded.UpconverterMode);
            Assert.Equal(settings.GpioBandSwitchingEnabled, loaded.GpioBandSwitchingEnabled);
            Assert.Equal(settings.GpioBandTable, loaded.GpioBandTable);
            Assert.Equal(settings.GpioDirectionTable, loaded.GpioDirectionTable);
            Assert.Equal(settings.SoapyStreamArgs, loaded.SoapyStreamArgs);
            Assert.Equal(settings.SoapyModuleSearchPaths, loaded.SoapyModuleSearchPaths);
            Assert.Equal(settings.DcOffsetMode, loaded.DcOffsetMode);
            Assert.Equal(settings.DcOffsetManualI, loaded.DcOffsetManualI);
            Assert.Equal(settings.DcOffsetManualQ, loaded.DcOffsetManualQ);
            Assert.Equal(settings.IqImbalanceEnabled, loaded.IqImbalanceEnabled);
            Assert.Equal(settings.IqImbalanceAmplitudeDb, loaded.IqImbalanceAmplitudeDb);
            Assert.Equal(settings.IqImbalancePhaseDeg, loaded.IqImbalancePhaseDeg);
            Assert.Equal(settings.BiasTee, loaded.BiasTee);
            Assert.Equal(settings.SelectedManufacturer, loaded.SelectedManufacturer);
            Assert.Equal(settings.SelectedModelId, loaded.SelectedModelId);
            Assert.Equal(settings.SwapIq, loaded.SwapIq);
            Assert.Equal(settings.SwapIqProfiles, loaded.SwapIqProfiles);
            Assert.Equal(settings.FmStereoEnabled, loaded.FmStereoEnabled);
            Assert.Equal(settings.FmDeEmphasis, loaded.FmDeEmphasis);
            Assert.Equal(settings.SsbOffsetHz, loaded.SsbOffsetHz);
            Assert.Equal(settings.AutoModeEnabled, loaded.AutoModeEnabled);
            Assert.Equal(settings.AgcMode, loaded.AgcMode);
            Assert.Equal(settings.CompressorEnabled, loaded.CompressorEnabled);
            Assert.Equal(settings.CompressorThresholdDb, loaded.CompressorThresholdDb);
            Assert.Equal(settings.CompressorRatio, loaded.CompressorRatio);
            Assert.Equal(settings.CompressorAttackMs, loaded.CompressorAttackMs);
            Assert.Equal(settings.CompressorReleaseMs, loaded.CompressorReleaseMs);
            Assert.Equal(settings.SignalScaleSPoints, loaded.SignalScaleSPoints);
            Assert.Equal(settings.SignalMeterOffsetDb, loaded.SignalMeterOffsetDb);
            Assert.Equal(settings.NbEnabled, loaded.NbEnabled);
            Assert.Equal(settings.NbLevel, loaded.NbLevel);
            Assert.Equal(settings.AnlEnabled, loaded.AnlEnabled);
            Assert.Equal(settings.AnlLevel, loaded.AnlLevel);
            Assert.Equal(settings.NotchEnabled, loaded.NotchEnabled);
            Assert.Equal(settings.NotchFrequencyHz, loaded.NotchFrequencyHz);
            Assert.Equal(settings.AutoNotchEnabled, loaded.AutoNotchEnabled);
            Assert.Equal(settings.AutoNotchLevel, loaded.AutoNotchLevel);
            Assert.Equal(settings.SpectralNrEnabled, loaded.SpectralNrEnabled);
            Assert.Equal(settings.SpectralNrMode, loaded.SpectralNrMode);
            Assert.Equal(settings.SpectralNrStrength, loaded.SpectralNrStrength);
            Assert.Equal(settings.AdaptiveFilterEnabled, loaded.AdaptiveFilterEnabled);
            Assert.Equal(settings.AdaptiveFilterMode, loaded.AdaptiveFilterMode);
            Assert.Equal(settings.AdaptiveFilterStrength, loaded.AdaptiveFilterStrength);
            Assert.Equal(settings.EqualizerEnabled, loaded.EqualizerEnabled);
            Assert.Equal(settings.EqualizerGains, loaded.EqualizerGains);
            Assert.Equal(settings.BandIndex, loaded.BandIndex);
            Assert.Equal(settings.StepHz, loaded.StepHz);
            Assert.Equal(settings.BandPlan, loaded.BandPlan);
            Assert.Contains("BandPlan=", text);
            Assert.Contains("Airband Custom", text);
            Assert.Contains("ScanDwellMs=850", text);
            Assert.Contains("ScanResumeDelayMs=2500", text);
            Assert.Contains("ScanSkipList=145.5-146;433.92", text);
            Assert.Contains("ScanMode=Stop", text);
            Assert.Contains("ScanAutoThreshold=true", text);
            Assert.Contains("ScanSource=range:CB", text);
            Assert.Contains("PriorityEnabled=true", text);
            Assert.Contains("PriorityIntervalMs=3000", text);
            Assert.Equal(settings.ScanDwellMs, loaded.ScanDwellMs);
            Assert.Equal(settings.ScanResumeDelayMs, loaded.ScanResumeDelayMs);
            Assert.Equal(settings.ScanSkipList, loaded.ScanSkipList);
            Assert.Equal(settings.ScanMode, loaded.ScanMode);
            Assert.Equal(settings.ScanAutoThreshold, loaded.ScanAutoThreshold);
            Assert.Equal(settings.ScanSource, loaded.ScanSource);
            Assert.Equal(settings.ScanRanges, loaded.ScanRanges);
            Assert.Equal(settings.MemoryBanks, loaded.MemoryBanks);
            Assert.Equal(settings.PriorityEnabled, loaded.PriorityEnabled);
            Assert.Equal(settings.PriorityFrequencyHz, loaded.PriorityFrequencyHz);
            Assert.Equal(settings.PriorityIntervalMs, loaded.PriorityIntervalMs);
            Assert.Equal(settings.SpectrumHue, loaded.SpectrumHue);
            Assert.Equal(settings.SpectrumContrast, loaded.SpectrumContrast);
            Assert.Equal(settings.SpectrumBrightness, loaded.SpectrumBrightness);
            Assert.Equal(settings.SpectrumSensitivity, loaded.SpectrumSensitivity);
            Assert.Equal(settings.WaterfallHue, loaded.WaterfallHue);
            Assert.Equal(settings.WaterfallContrast, loaded.WaterfallContrast);
            Assert.Equal(settings.WaterfallBrightness, loaded.WaterfallBrightness);
            Assert.Equal(settings.WaterfallSensitivity, loaded.WaterfallSensitivity);
            Assert.Equal(settings.WaterfallPalette, loaded.WaterfallPalette);
            Assert.Equal(settings.WaterfallGamma, loaded.WaterfallGamma);
            Assert.Equal(settings.WaterfallRowsPerSecond, loaded.WaterfallRowsPerSecond);
            Assert.Equal(settings.WaterfallHistoryRows, loaded.WaterfallHistoryRows);
            Assert.Equal(settings.TraceMode, loaded.TraceMode);
            Assert.Equal(settings.PeakHoldDecayDbPerSecond, loaded.PeakHoldDecayDbPerSecond);
            Assert.Equal(settings.SpectrumSmoothing, loaded.SpectrumSmoothing);
            Assert.Equal(settings.GridDensity, loaded.GridDensity);
            Assert.Equal(settings.FrequencyAxisUnits, loaded.FrequencyAxisUnits);
            Assert.Equal(settings.FrequencyLabelFormat, loaded.FrequencyLabelFormat);
            Assert.Equal(settings.FftSize, loaded.FftSize);
            Assert.Equal(settings.FftWindow, loaded.FftWindow);
            Assert.Equal(settings.FftAveraging, loaded.FftAveraging);
            Assert.Equal(settings.FftOverlapPercent, loaded.FftOverlapPercent);
            Assert.Equal(settings.WindowWidth, loaded.WindowWidth);
            Assert.Equal(settings.WindowHeight, loaded.WindowHeight);
            Assert.Equal(settings.WindowMaximized, loaded.WindowMaximized);
            Assert.Equal(settings.LastMonitorId, loaded.LastMonitorId);
            Assert.Equal(settings.MonitorLayouts, loaded.MonitorLayouts);
            Assert.Equal(settings.DetachedPanels, loaded.DetachedPanels);
            Assert.Equal(settings.DetachedPanelLayouts, loaded.DetachedPanelLayouts);
            Assert.Equal(settings.LeftPanelWidth, loaded.LeftPanelWidth);
            Assert.Equal(settings.RightPanelWidth, loaded.RightPanelWidth);
            Assert.Equal(settings.PanelLayoutPresets, loaded.PanelLayoutPresets);
            Assert.Equal(settings.GainStageTable, loaded.GainStageTable);
            Assert.Equal(settings.RtlGainDistribution, loaded.RtlGainDistribution);
            Assert.Equal(settings.RtlGainTable, loaded.RtlGainTable);
            Assert.Equal(settings.GainCalibrationTable, loaded.GainCalibrationTable);
            Assert.Equal(settings.BandPlan, loaded.BandPlan);
            Assert.Equal(settings.ScanDwellMs, loaded.ScanDwellMs);
            Assert.Equal(settings.AlwaysOnTop, loaded.AlwaysOnTop);
            Assert.Equal(settings.MiniMode, loaded.MiniMode);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Json_RoundTripsSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), $"aethersdr-config-{Guid.NewGuid():N}.json");
        try
        {
            var settings = SampleSettings();
            ConfigFile.Save(settings, path);

            var text = File.ReadAllText(path);
            Assert.Contains("\"VfoFrequencyHz\": 145500000", text);
            Assert.Contains("\"Mode\": \"NFM\"", text);
            Assert.Contains("\"AgcMode\": \"Slow\"", text);
            Assert.Contains("\"AgcTargetLevelPercent\": 18", text);
            Assert.Contains("\"AgcAttackMs\": 40", text);
            Assert.Contains("\"AgcReleaseMs\": 500", text);
            Assert.Contains("\"AgcDecayMs\": 900", text);
            Assert.Contains("\"FmPilotLockThresholdPercent\": 2.5", text);
            Assert.Contains("\"FmStereoBlendPercent\": 80", text);
            Assert.Contains("\"AccentColor\": \"Purple\"", text);
            Assert.Contains("\"WheelMode\": \"Step5kHz\"", text);
            Assert.Contains("\"DpiAwareness\": \"PerMonitor\"", text);
            Assert.Contains("\"FontScalePercent\": 120", text);
            Assert.Contains("\"LastMonitorId\": \"\\\\\\\\.\\\\DISPLAY2\"", text);
            Assert.Contains("\"ShortcutStepUp\": \"K\"", text);
            Assert.Contains("\"ShortcutToggleRecord\": \"Ctrl+Shift+R\"", text);
            Assert.Contains("GainStageTable", text);
            Assert.Contains("\"RtlGainDistribution\": \"3,2,16\"", text);
            Assert.Contains("\"RtlGainTable\": \"[0,30,60,120]\"", text);
            Assert.Contains("GainCalibrationTable", text);
            Assert.Contains("\"ScanDwellMs\": 850", text);
            Assert.Contains("\"ScanResumeDelayMs\": 2500", text);
            Assert.Contains("\"ScanSkipList\": \"145.5-146;433.92\"", text);
            Assert.Contains("\"BandPlan\":", text);
            Assert.Contains("\"ScanAutoThreshold\": true", text);
            Assert.Contains("Airband Custom", text);
            Assert.Contains("\"PinnedDeviceSerial\": \"00000001\"", text);
            Assert.Contains("\"DcOffsetMode\": \"Auto\"", text);
            Assert.Contains("\"DcOffsetManualI\": 2.5", text);
            Assert.Contains("\"DcOffsetManualQ\": -1.5", text);
            Assert.Contains("\"UpconverterMode\": \"Difference\"", text);
            Assert.Contains("\"GpioBandSwitchingEnabled\": true", text);
            Assert.Contains("\"GpioBandTable\":", text);
            Assert.Contains("\"GpioDirectionTable\":", text);
            Assert.Contains("\"IqImbalanceEnabled\": true", text);
            Assert.Contains("\"IqImbalanceAmplitudeDb\": 1.25", text);
            Assert.Contains("\"IqImbalancePhaseDeg\": -4.5", text);
            Assert.Contains("\"SoapyStreamArgs\": \"{\\\"bufferLength\\\":\\\"4096\\\",\\\"WIRE\\\":\\\"CS16\\\"}\"", text);
            Assert.Contains("\"SoapyModuleSearchPaths\":", text);
            Assert.Contains("\"RecordFormat\": \"Flac\"", text);
            Assert.Contains("\"RecordScheduleEnabled\": true", text);
            Assert.Contains("\"RecordScheduleStart\": \"06:30\"", text);
            Assert.Contains("\"RecordScheduleStop\": \"07:45\"", text);
            Assert.Contains("\"RecordSplitMode\": \"Duration\"", text);
            Assert.Contains("\"RecordSplitDurationSeconds\": 120", text);
            Assert.Contains("\"RecordSplitSizeMb\": 250", text);
            Assert.Contains("\"AudioExclusiveMode\": true", text);
            Assert.Contains("\"AudioLatencyMs\": 40", text);
            Assert.Contains("\"AudioJitterBufferMs\": 120", text);
            Assert.Contains("\"AudioOutputSampleRate\": 96000", text);
            Assert.Contains("\"AudioChannelMode\": \"MonoMix\"", text);
            Assert.Contains("\"AudioChannelMapping\": \"Swap\"", text);
            Assert.Contains("\"WaterfallPalette\": \"Viridis\"", text);
            Assert.Contains("\"WaterfallGamma\": 1.25", text);
            Assert.Contains("\"WaterfallRowsPerSecond\": 45", text);
            Assert.Contains("\"WaterfallHistoryRows\": 480", text);
            Assert.Contains("\"TraceMode\": \"MaxHold\"", text);
            Assert.Contains("\"PeakHoldDecayDbPerSecond\": 3.5", text);
            Assert.Contains("\"SpectrumSmoothing\": 35", text);
            Assert.Contains("\"GridDensity\": \"Dense\"", text);
            Assert.Contains("\"FrequencyAxisUnits\": \"kHz\"", text);
            Assert.Contains("\"FrequencyLabelFormat\": \"Detailed\"", text);
            Assert.Contains("\"FftSize\": 8192", text);
            Assert.Contains("\"FftWindow\": \"BlackmanHarris\"", text);
            Assert.Contains("\"FftAveraging\": 8", text);
            Assert.Contains("\"FftOverlapPercent\": 75", text);
            Assert.Contains("\"SpectralNrEnabled\": true", text);
            Assert.Contains("\"SpectralNrMode\": \"SpectralSubtraction\"", text);
            Assert.Contains("\"SpectralNrStrength\": 72", text);
            Assert.Contains("\"AdaptiveFilterEnabled\": true", text);
            Assert.Contains("\"AdaptiveFilterMode\": \"Rls\"", text);
            Assert.Contains("\"AdaptiveFilterStrength\": 64", text);
            Assert.Contains("\"EqualizerEnabled\": true", text);
            Assert.Contains("\"EqualizerGains\": \"3,-2.5,0,6,0,-1.5,0,0,4,0\"", text);
            Assert.Contains("\"PpmHfOffset\": 5", text);
            Assert.Contains("\"PpmVhfOffset\": -8", text);
            Assert.Contains("\"PpmUhfOffset\": 12", text);
            Assert.Contains("\"RtlAgcThreshold\": 42", text);
            Assert.Contains("\"RtlAgcAttack\": 9", text);
            Assert.Contains("\"RtlAgcDecay\": 27", text);
            Assert.Contains("\"TimeSource\": \"PPS\"", text);
            Assert.Contains("\"Antenna\": \"RX2\"", text);

            var loaded = ConfigFile.Load(path);
            Assert.Equal(settings.VfoFrequencyHz, loaded.VfoFrequencyHz);
            Assert.Equal(settings.Mode, loaded.Mode);
            Assert.Equal(settings.AgcMode, loaded.AgcMode);
            Assert.Equal(settings.FmDeEmphasis, loaded.FmDeEmphasis);
            Assert.Equal(settings.AccentColor, loaded.AccentColor);
            Assert.Equal(settings.WheelMode, loaded.WheelMode);
            Assert.Equal(settings.DpiAwareness, loaded.DpiAwareness);
            Assert.Equal(settings.FontScalePercent, loaded.FontScalePercent);
            Assert.Equal(settings.ShowFrequencyPanel, loaded.ShowFrequencyPanel);
            Assert.Equal(settings.ShowStatusReceiver, loaded.ShowStatusReceiver);
            Assert.Equal(settings.ShowStatusBuffer, loaded.ShowStatusBuffer);
            Assert.Equal(settings.ShortcutStepUp, loaded.ShortcutStepUp);
            Assert.Equal(settings.ShortcutToggleRecord, loaded.ShortcutToggleRecord);
            Assert.Equal(settings.ShortcutZoomIn, loaded.ShortcutZoomIn);
            Assert.Equal(settings.ShortcutMinimizeToTray, loaded.ShortcutMinimizeToTray);
            Assert.Equal(settings.PinnedDeviceSerial, loaded.PinnedDeviceSerial);
            Assert.Equal(settings.DcOffsetMode, loaded.DcOffsetMode);
            Assert.Equal(settings.DcOffsetManualI, loaded.DcOffsetManualI);
            Assert.Equal(settings.DcOffsetManualQ, loaded.DcOffsetManualQ);
            Assert.Equal(settings.UpconverterMode, loaded.UpconverterMode);
            Assert.Equal(settings.GpioBandSwitchingEnabled, loaded.GpioBandSwitchingEnabled);
            Assert.Equal(settings.GpioBandTable, loaded.GpioBandTable);
            Assert.Equal(settings.GpioDirectionTable, loaded.GpioDirectionTable);
            Assert.Equal(settings.SoapyStreamArgs, loaded.SoapyStreamArgs);
            Assert.Equal(settings.SoapyModuleSearchPaths, loaded.SoapyModuleSearchPaths);
            Assert.Equal(settings.RecordFormat, loaded.RecordFormat);
            Assert.Equal(settings.RecordScheduleEnabled, loaded.RecordScheduleEnabled);
            Assert.Equal(settings.RecordScheduleStart, loaded.RecordScheduleStart);
            Assert.Equal(settings.RecordScheduleStop, loaded.RecordScheduleStop);
            Assert.Equal(settings.RecordSplitMode, loaded.RecordSplitMode);
            Assert.Equal(settings.RecordSplitDurationSeconds, loaded.RecordSplitDurationSeconds);
            Assert.Equal(settings.RecordSplitSizeMb, loaded.RecordSplitSizeMb);
            Assert.Equal(settings.Ppm, loaded.Ppm);
            Assert.Equal(settings.PpmHfOffset, loaded.PpmHfOffset);
            Assert.Equal(settings.PpmVhfOffset, loaded.PpmVhfOffset);
            Assert.Equal(settings.PpmUhfOffset, loaded.PpmUhfOffset);
            Assert.Equal(settings.IqImbalanceEnabled, loaded.IqImbalanceEnabled);
            Assert.Equal(settings.IqImbalanceAmplitudeDb, loaded.IqImbalanceAmplitudeDb);
            Assert.Equal(settings.IqImbalancePhaseDeg, loaded.IqImbalancePhaseDeg);
            Assert.Equal(settings.RtlAgcThreshold, loaded.RtlAgcThreshold);
            Assert.Equal(settings.RtlAgcAttack, loaded.RtlAgcAttack);
            Assert.Equal(settings.RtlAgcDecay, loaded.RtlAgcDecay);
            Assert.Equal(settings.TimeSource, loaded.TimeSource);
            Assert.Equal(settings.Antenna, loaded.Antenna);
            Assert.Equal(settings.WindowMaximized, loaded.WindowMaximized);
            Assert.Equal(settings.LastMonitorId, loaded.LastMonitorId);
            Assert.Equal(settings.MonitorLayouts, loaded.MonitorLayouts);
            Assert.Equal(settings.DetachedPanels, loaded.DetachedPanels);
            Assert.Equal(settings.DetachedPanelLayouts, loaded.DetachedPanelLayouts);
            Assert.Equal(settings.LeftPanelWidth, loaded.LeftPanelWidth);
            Assert.Equal(settings.RightPanelWidth, loaded.RightPanelWidth);
            Assert.Equal(settings.PanelLayoutPresets, loaded.PanelLayoutPresets);
            Assert.Equal(settings.GainStageTable, loaded.GainStageTable);
            Assert.Equal(settings.RtlGainDistribution, loaded.RtlGainDistribution);
            Assert.Equal(settings.RtlGainTable, loaded.RtlGainTable);
            Assert.Equal(settings.GainCalibrationTable, loaded.GainCalibrationTable);
            Assert.Equal(settings.BandPlan, loaded.BandPlan);
            Assert.Equal(settings.ScanDwellMs, loaded.ScanDwellMs);
            Assert.Equal(settings.AlwaysOnTop, loaded.AlwaysOnTop);
            Assert.Equal(settings.MiniMode, loaded.MiniMode);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Ini_ParsesCommentsUnknownKeysAndInvalidValues()
    {
        var text = """
            ; comment
            # another comment
            [Receiver]
            VfoFrequencyHz=100100000
            Mode=USB
            GainAuto=not-a-bool
            UnknownKey=ignored

            [Audio]
            Volume=0.25
            Muted=yes
            SelectedAudioDeviceId="speaker-1"
            AudioExclusiveMode=true
            AudioLatencyMs=40
            AudioJitterBufferMs=120
            AudioOutputSampleRate=96000
            AudioChannelMode=MonoMix
            AudioChannelMapping=Swap

            [Display]
            WaterfallPalette=Ocean
            WaterfallGamma=1.4
            WaterfallRowsPerSecond=20
            WaterfallHistoryRows=420
            TraceMode=Average
            PeakHoldDecayDbPerSecond=1.5
            SpectrumSmoothing=45
            GridDensity=Sparse
            FrequencyAxisUnits=MHz
            FrequencyLabelFormat=Compact
            FftSize=2048
            FftWindow=Hamming
            FftAveraging=4
            FftOverlapPercent=50

            [NoiseReduction]
            SpectralNrEnabled=true
            SpectralNrMode=SpectralSubtraction
            SpectralNrStrength=72
            AdaptiveFilterEnabled=true
            AdaptiveFilterMode=Rls
            AdaptiveFilterStrength=64
            EqualizerEnabled=true
            EqualizerGains=3,-2.5,0,6,0,-1.5,0,0,4,0
            """;

        var settings = IniSettings.Parse(text);

        Assert.Equal(100_100_000, settings.VfoFrequencyHz);
        Assert.Equal(DemodMode.USB, settings.Mode);
        Assert.True(settings.GainAuto);
        Assert.Equal(0.25, settings.Volume);
        Assert.True(settings.Muted);
        Assert.Equal("speaker-1", settings.SelectedAudioDeviceId);
        Assert.True(settings.AudioExclusiveMode);
        Assert.Equal(40, settings.AudioLatencyMs);
        Assert.Equal(120, settings.AudioJitterBufferMs);
        Assert.Equal(96_000, settings.AudioOutputSampleRate);
        Assert.Equal(AudioChannelMode.MonoMix, settings.AudioChannelMode);
        Assert.Equal(AudioChannelMapping.Swap, settings.AudioChannelMapping);
        Assert.Equal(WaterfallPalettePreset.Ocean, settings.WaterfallPalette);
        Assert.Equal(1.4, settings.WaterfallGamma);
        Assert.Equal(20, settings.WaterfallRowsPerSecond);
        Assert.Equal(420, settings.WaterfallHistoryRows);
        Assert.Equal(SpectrumTraceMode.Average, settings.TraceMode);
        Assert.Equal(1.5, settings.PeakHoldDecayDbPerSecond);
        Assert.Equal(45, settings.SpectrumSmoothing);
        Assert.Equal(SpectrumGridDensity.Sparse, settings.GridDensity);
        Assert.Equal(SpectrumFrequencyUnit.MHz, settings.FrequencyAxisUnits);
        Assert.Equal(SpectrumLabelFormat.Compact, settings.FrequencyLabelFormat);
        Assert.Equal(2048, settings.FftSize);
        Assert.Equal(FftWindow.Hamming, settings.FftWindow);
        Assert.Equal(4, settings.FftAveraging);
        Assert.Equal(50, settings.FftOverlapPercent);
        Assert.True(settings.SpectralNrEnabled);
        Assert.Equal(SpectralNoiseReductionMode.SpectralSubtraction, settings.SpectralNrMode);
        Assert.Equal(72, settings.SpectralNrStrength);
        Assert.True(settings.AdaptiveFilterEnabled);
        Assert.Equal(AdaptiveFilterMode.Rls, settings.AdaptiveFilterMode);
        Assert.Equal(64, settings.AdaptiveFilterStrength);
        Assert.True(settings.EqualizerEnabled);
        Assert.Equal("3,-2.5,0,6,0,-1.5,0,0,4,0", settings.EqualizerGains);
    }

    [Fact]
    public void Ini_AcceptsBooleanAliasesAndQuotedStrings()
    {
        var text = """
            [Audio]
            Muted=on
            [Receiver]
            GainAuto=0
            ClockSource='external'
            RtlAgcThreshold=35
            RtlAgcAttack=7
            RtlAgcDecay=20
            TimeSource='PPS'
            """;

        var settings = IniSettings.Parse(text);

        Assert.True(settings.Muted);
        Assert.False(settings.GainAuto);
        Assert.Equal("external", settings.ClockSource);
        Assert.Equal(35, settings.RtlAgcThreshold);
        Assert.Equal(7, settings.RtlAgcAttack);
        Assert.Equal(20, settings.RtlAgcDecay);
        Assert.Equal("PPS", settings.TimeSource);
    }

    [Fact]
    public void Ini_WriteIncludesEverySettingProperty()
    {
        var text = IniSettings.Write(new AppSettings());
        var properties = typeof(AppSettings).GetProperties()
            .Where(p => p.CanRead && p.CanWrite)
            .Select(p => p.Name);

        foreach (var property in properties)
        {
            Assert.Contains($"{property}=", text);
        }
    }

    [Fact]
    public void Load_MissingOrCorruptConfig_ReturnsDefaults()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"aethersdr-missing-{Guid.NewGuid():N}.ini");
        var defaults = ConfigFile.Load(missing);
        Assert.Equal(2_048_000u, defaults.SelectedSampleRate);
        Assert.Equal(DemodMode.WFM, defaults.Mode);

        var corruptIni = Path.Combine(Path.GetTempPath(), $"aethersdr-corrupt-{Guid.NewGuid():N}.ini");
        var corruptJson = Path.Combine(Path.GetTempPath(), $"aethersdr-corrupt-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(corruptIni, "[Receiver\nVfoFrequencyHz=not-a-number\nMode=NotAMode\n");
            File.WriteAllText(corruptJson, "{ not valid json");
            Assert.Equal(2_048_000u, ConfigFile.Load(corruptIni).SelectedSampleRate);
            Assert.Equal(2_048_000u, ConfigFile.Load(corruptJson).SelectedSampleRate);
            Assert.False(ConfigFile.TryLoad(new ConfigFileInfo(corruptIni, ConfigFormat.Ini), out _));
            Assert.False(ConfigFile.TryLoad(new ConfigFileInfo(corruptJson, ConfigFormat.Json), out _));
            Assert.False(ConfigFile.TryLoad(new ConfigFileInfo(missing, ConfigFormat.Ini), out _));
        }
        finally
        {
            if (File.Exists(corruptIni)) File.Delete(corruptIni);
            if (File.Exists(corruptJson)) File.Delete(corruptJson);
        }
    }

    [Fact]
    public void Ini_RejectsUndefinedEnumValues()
    {
        var text = """
            [General]
            Theme=99
            AccentColor=NotAnAccent
            [Receiver]
            Mode=42
            [Display]
            WheelMode=NotAWheelMode
            DpiAwareness=NotADpiMode
            """;

        var settings = IniSettings.Parse(text);

        Assert.Equal(AppTheme.Dark, settings.Theme);
        Assert.Equal(AppAccent.Cyan, settings.AccentColor);
        Assert.Equal(DemodMode.WFM, settings.Mode);
        Assert.Equal(WheelBehavior.SelectedStep, settings.WheelMode);
        Assert.Equal(DpiAwarenessMode.PerMonitorV2, settings.DpiAwareness);
    }

    [Fact]
    public void Json_RejectsNumericEnumValuesAndNullConfig()
    {
        var numeric = Path.Combine(Path.GetTempPath(), $"aethersdr-numeric-{Guid.NewGuid():N}.json");
        var nullConfig = Path.Combine(Path.GetTempPath(), $"aethersdr-null-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(numeric, "{\"Theme\": 1}");
            File.WriteAllText(nullConfig, "null");
            Assert.False(ConfigFile.TryLoad(new ConfigFileInfo(numeric, ConfigFormat.Json), out _));
            Assert.False(ConfigFile.TryLoad(new ConfigFileInfo(nullConfig, ConfigFormat.Json), out _));
            Assert.False(SettingsStore.TryFromJson("null", out _));
        }
        finally
        {
            if (File.Exists(numeric)) File.Delete(numeric);
            if (File.Exists(nullConfig)) File.Delete(nullConfig);
        }
    }

    [Fact]
    public void FormatForPath_DetectsJsonAndIni()
    {
        Assert.Equal(ConfigFormat.Json, ConfigFile.FormatForPath("AetherSDR.json"));
        Assert.Equal(ConfigFormat.Json, ConfigFile.FormatForPath("C:\\temp\\AetherSDR.JSON"));
        Assert.Equal(ConfigFormat.Ini, ConfigFile.FormatForPath("AetherSDR.ini"));
        Assert.Equal(ConfigFormat.Ini, ConfigFile.FormatForPath("AetherSDR.cfg"));
    }
}
