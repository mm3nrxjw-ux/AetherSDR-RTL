using AetherSdr.Core.Dsp;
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
        SelectedSampleRate = 1_800_000,
        CustomSampleRateHz = 1_800_000,
        VfoFrequencyHz = 145_500_000,
        BandwidthHz = 12_500,
        Mode = DemodMode.NFM,
        SquelchDb = -55,
        Volume = 0.42,
        Muted = true,
        Ppm = 12,
        GainAuto = false,
        GainTenthDb = 197,
        GainStageTable = "{\"LNA\":120,\"Mixer\":45}",
        RtlUsbBufferCount = 32,
        RtlUsbBufferSizeKb = 512,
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
            Assert.Contains("RtlUsbBufferCount=32", text);
            Assert.Contains("RtlUsbBufferSizeKb=512", text);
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
            Assert.Equal(settings.SelectedSampleRate, loaded.SelectedSampleRate);
            Assert.Equal(settings.CustomSampleRateHz, loaded.CustomSampleRateHz);
            Assert.Equal(settings.VfoFrequencyHz, loaded.VfoFrequencyHz);
            Assert.Equal(settings.BandwidthHz, loaded.BandwidthHz);
            Assert.Equal(settings.Mode, loaded.Mode);
            Assert.Equal(settings.SquelchDb, loaded.SquelchDb);
            Assert.Equal(settings.Volume, loaded.Volume);
            Assert.Equal(settings.Muted, loaded.Muted);
            Assert.Equal(settings.Ppm, loaded.Ppm);
            Assert.Equal(settings.GainAuto, loaded.GainAuto);
            Assert.Equal(settings.GainTenthDb, loaded.GainTenthDb);
            Assert.Equal(settings.GainStageTable, loaded.GainStageTable);
            Assert.Equal(settings.RtlAgc, loaded.RtlAgc);
            Assert.Equal(settings.RtlAgcThreshold, loaded.RtlAgcThreshold);
            Assert.Equal(settings.RtlAgcAttack, loaded.RtlAgcAttack);
            Assert.Equal(settings.RtlAgcDecay, loaded.RtlAgcDecay);
            Assert.Equal(settings.DirectSampling, loaded.DirectSampling);
            Assert.Equal(settings.DeviceOpenRetries, loaded.DeviceOpenRetries);
            Assert.Equal(settings.DeviceOpenTimeoutMs, loaded.DeviceOpenTimeoutMs);
            Assert.Equal(settings.ClockSource, loaded.ClockSource);
            Assert.Equal(settings.TimeSource, loaded.TimeSource);
            Assert.Equal(settings.OffsetTuningEnabled, loaded.OffsetTuningEnabled);
            Assert.Equal(settings.OffsetTuningHz, loaded.OffsetTuningHz);
            Assert.Equal(settings.UpconverterEnabled, loaded.UpconverterEnabled);
            Assert.Equal(settings.UpconverterLoHz, loaded.UpconverterLoHz);
            Assert.Equal(settings.UpconverterMode, loaded.UpconverterMode);
            Assert.Equal(settings.GpioBandSwitchingEnabled, loaded.GpioBandSwitchingEnabled);
            Assert.Equal(settings.GpioBandTable, loaded.GpioBandTable);
            Assert.Equal(settings.GpioDirectionTable, loaded.GpioDirectionTable);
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
            Assert.Contains("\"RtlAgcThreshold\": 42", text);
            Assert.Contains("\"RtlAgcAttack\": 9", text);
            Assert.Contains("\"RtlAgcDecay\": 27", text);
            Assert.Contains("\"TimeSource\": \"PPS\"", text);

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
            Assert.Equal(settings.IqImbalanceEnabled, loaded.IqImbalanceEnabled);
            Assert.Equal(settings.IqImbalanceAmplitudeDb, loaded.IqImbalanceAmplitudeDb);
            Assert.Equal(settings.IqImbalancePhaseDeg, loaded.IqImbalancePhaseDeg);
            Assert.Equal(settings.RtlAgcThreshold, loaded.RtlAgcThreshold);
            Assert.Equal(settings.RtlAgcAttack, loaded.RtlAgcAttack);
            Assert.Equal(settings.RtlAgcDecay, loaded.RtlAgcDecay);
            Assert.Equal(settings.TimeSource, loaded.TimeSource);
            Assert.Equal(settings.WindowMaximized, loaded.WindowMaximized);
            Assert.Equal(settings.LastMonitorId, loaded.LastMonitorId);
            Assert.Equal(settings.MonitorLayouts, loaded.MonitorLayouts);
            Assert.Equal(settings.DetachedPanels, loaded.DetachedPanels);
            Assert.Equal(settings.DetachedPanelLayouts, loaded.DetachedPanelLayouts);
            Assert.Equal(settings.LeftPanelWidth, loaded.LeftPanelWidth);
            Assert.Equal(settings.RightPanelWidth, loaded.RightPanelWidth);
            Assert.Equal(settings.PanelLayoutPresets, loaded.PanelLayoutPresets);
            Assert.Equal(settings.GainStageTable, loaded.GainStageTable);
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
            """;

        var settings = IniSettings.Parse(text);

        Assert.Equal(100_100_000, settings.VfoFrequencyHz);
        Assert.Equal(DemodMode.USB, settings.Mode);
        Assert.True(settings.GainAuto);
        Assert.Equal(0.25, settings.Volume);
        Assert.True(settings.Muted);
        Assert.Equal("speaker-1", settings.SelectedAudioDeviceId);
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
