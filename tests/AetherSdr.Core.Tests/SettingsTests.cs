using AetherSdr.Core.Dsp;
using AetherSdr.Core.Receivers;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class SettingsTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), $"aethersdr-settings-{Guid.NewGuid():N}.json");
        try
        {
            var settings = new AppSettings
            {
                Theme = AppTheme.HighContrast,
                AccentColor = AppAccent.Purple,
                WheelMode = WheelBehavior.Zoom,
                DpiAwareness = DpiAwarenessMode.System,
                FontScalePercent = 130,
                ShowFrequencyPanel = false,
                ShowDemodulationPanel = false,
                ShowNoiseReductionPanel = false,
                ShowCompressorPanel = false,
                ShowAudioPanel = false,
                ShowHardwarePanel = false,
                ShowBandPresetsPanel = false,
                ShowBandScannerPanel = false,
                ShowDisplayControlsPanel = false,
                ShowStatusReceiver = false,
                ShowStatusSampleRate = false,
                ShowStatusTuner = false,
                ShowStatusFft = false,
                ShowStatusHint = false,
                ShowStatusAudio = false,
                ShowStatusBuffer = false,
                ShortcutStepUp = "K",
                ShortcutStepDown = "J",
                ShortcutStepPageUp = "Ctrl+PageUp",
                ShortcutStepPageDown = "Ctrl+PageDown",
                ShortcutToggleRecord = "Ctrl+Shift+R",
                ShortcutToggleMute = "Alt+M",
                ShortcutZoomIn = "Ctrl+Alt+P",
                ShortcutZoomOut = "Ctrl+Alt+M",
                ShortcutResetZoom = "Ctrl+Alt+0",
                ShortcutRefreshDevices = "F2",
                ShortcutToggleFullScreen = "F12",
                ShortcutToggleMiniMode = "Ctrl+Shift+N",
                ShortcutToggleAlwaysOnTop = "Ctrl+Shift+A",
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
                DcOffsetMode = DcOffsetMode.Manual,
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
                ScanMode = ScanMode.Loop,
                ScanAutoThreshold = true,
                ScanSource = "bank:Local",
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

            SettingsStore.Save(settings, path);
            var loaded = SettingsStore.Load(path);

            Assert.Equal(settings.Theme, loaded.Theme);
            Assert.Equal(settings.AccentColor, loaded.AccentColor);
            Assert.Equal(settings.WheelMode, loaded.WheelMode);
            Assert.Equal(settings.DpiAwareness, loaded.DpiAwareness);
            Assert.Equal(settings.FontScalePercent, loaded.FontScalePercent);
            Assert.Equal(settings.ShowFrequencyPanel, loaded.ShowFrequencyPanel);
            Assert.Equal(settings.ShowDemodulationPanel, loaded.ShowDemodulationPanel);
            Assert.Equal(settings.ShowNoiseReductionPanel, loaded.ShowNoiseReductionPanel);
            Assert.Equal(settings.ShowCompressorPanel, loaded.ShowCompressorPanel);
            Assert.Equal(settings.ShowAudioPanel, loaded.ShowAudioPanel);
            Assert.Equal(settings.ShowHardwarePanel, loaded.ShowHardwarePanel);
            Assert.Equal(settings.ShowBandPresetsPanel, loaded.ShowBandPresetsPanel);
            Assert.Equal(settings.ShowBandScannerPanel, loaded.ShowBandScannerPanel);
            Assert.Equal(settings.ShowDisplayControlsPanel, loaded.ShowDisplayControlsPanel);
            Assert.Equal(settings.ShowStatusReceiver, loaded.ShowStatusReceiver);
            Assert.Equal(settings.ShowStatusSampleRate, loaded.ShowStatusSampleRate);
            Assert.Equal(settings.ShowStatusTuner, loaded.ShowStatusTuner);
            Assert.Equal(settings.ShowStatusFft, loaded.ShowStatusFft);
            Assert.Equal(settings.ShowStatusHint, loaded.ShowStatusHint);
            Assert.Equal(settings.ShowStatusAudio, loaded.ShowStatusAudio);
            Assert.Equal(settings.ShowStatusBuffer, loaded.ShowStatusBuffer);
            Assert.Equal(settings.ShortcutStepUp, loaded.ShortcutStepUp);
            Assert.Equal(settings.ShortcutStepDown, loaded.ShortcutStepDown);
            Assert.Equal(settings.ShortcutStepPageUp, loaded.ShortcutStepPageUp);
            Assert.Equal(settings.ShortcutStepPageDown, loaded.ShortcutStepPageDown);
            Assert.Equal(settings.ShortcutToggleRecord, loaded.ShortcutToggleRecord);
            Assert.Equal(settings.ShortcutToggleMute, loaded.ShortcutToggleMute);
            Assert.Equal(settings.ShortcutZoomIn, loaded.ShortcutZoomIn);
            Assert.Equal(settings.ShortcutZoomOut, loaded.ShortcutZoomOut);
            Assert.Equal(settings.ShortcutResetZoom, loaded.ShortcutResetZoom);
            Assert.Equal(settings.ShortcutRefreshDevices, loaded.ShortcutRefreshDevices);
            Assert.Equal(settings.ShortcutToggleFullScreen, loaded.ShortcutToggleFullScreen);
            Assert.Equal(settings.ShortcutToggleMiniMode, loaded.ShortcutToggleMiniMode);
            Assert.Equal(settings.ShortcutToggleAlwaysOnTop, loaded.ShortcutToggleAlwaysOnTop);
            Assert.Equal(settings.ShortcutMinimizeToTray, loaded.ShortcutMinimizeToTray);
            Assert.Equal(settings.SelectedDeviceIndex, loaded.SelectedDeviceIndex);
            Assert.Equal(settings.PinnedDeviceSerial, loaded.PinnedDeviceSerial);
            Assert.Equal(settings.SelectedAudioDeviceId, loaded.SelectedAudioDeviceId);
            Assert.Equal(settings.SelectedSampleRate, loaded.SelectedSampleRate);
            Assert.Equal(settings.CustomSampleRateHz, loaded.CustomSampleRateHz);
            Assert.Equal(settings.VfoFrequencyHz, loaded.VfoFrequencyHz);
            Assert.Equal(settings.Mode, loaded.Mode);
            Assert.Equal(settings.DirectSampling, loaded.DirectSampling);
            Assert.Equal(settings.DcOffsetMode, loaded.DcOffsetMode);
            Assert.Equal(settings.DcOffsetManualI, loaded.DcOffsetManualI);
            Assert.Equal(settings.DcOffsetManualQ, loaded.DcOffsetManualQ);
            Assert.Equal(settings.IqImbalanceEnabled, loaded.IqImbalanceEnabled);
            Assert.Equal(settings.IqImbalanceAmplitudeDb, loaded.IqImbalanceAmplitudeDb);
            Assert.Equal(settings.IqImbalancePhaseDeg, loaded.IqImbalancePhaseDeg);
            Assert.Equal(settings.ClockSource, loaded.ClockSource);
            Assert.Equal(settings.TimeSource, loaded.TimeSource);
            Assert.Equal(settings.RtlAgc, loaded.RtlAgc);
            Assert.Equal(settings.RtlAgcThreshold, loaded.RtlAgcThreshold);
            Assert.Equal(settings.RtlAgcAttack, loaded.RtlAgcAttack);
            Assert.Equal(settings.RtlAgcDecay, loaded.RtlAgcDecay);
            Assert.Equal(settings.FmDeEmphasis, loaded.FmDeEmphasis);
            Assert.Equal(settings.FmPilotLockThresholdPercent, loaded.FmPilotLockThresholdPercent);
            Assert.Equal(settings.FmStereoBlendPercent, loaded.FmStereoBlendPercent);
            Assert.Equal(settings.AgcMode, loaded.AgcMode);
            Assert.Equal(settings.AgcTargetLevelPercent, loaded.AgcTargetLevelPercent);
            Assert.Equal(settings.AgcAttackMs, loaded.AgcAttackMs);
            Assert.Equal(settings.AgcReleaseMs, loaded.AgcReleaseMs);
            Assert.Equal(settings.AgcDecayMs, loaded.AgcDecayMs);
            Assert.Equal(settings.CompressorRatio, loaded.CompressorRatio);
            Assert.Equal(settings.NotchFrequencyHz, loaded.NotchFrequencyHz);
            Assert.Equal(settings.StepHz, loaded.StepHz);
            Assert.Equal(settings.BandPlan, loaded.BandPlan);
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
            Assert.Equal(settings.WaterfallSensitivity, loaded.WaterfallSensitivity);
            Assert.Equal(settings.WindowMaximized, loaded.WindowMaximized);
            Assert.Equal(settings.LastMonitorId, loaded.LastMonitorId);
            Assert.Equal(settings.MonitorLayouts, loaded.MonitorLayouts);
            Assert.Equal(settings.DetachedPanels, loaded.DetachedPanels);
            Assert.Equal(settings.DetachedPanelLayouts, loaded.DetachedPanelLayouts);
            Assert.Equal(settings.LeftPanelWidth, loaded.LeftPanelWidth);
            Assert.Equal(settings.RightPanelWidth, loaded.RightPanelWidth);
            Assert.Equal(settings.PanelLayoutPresets, loaded.PanelLayoutPresets);
            Assert.Equal(settings.SignalMeterOffsetDb, loaded.SignalMeterOffsetDb);
            Assert.Equal(settings.GainStageTable, loaded.GainStageTable);
            Assert.Equal(settings.SwapIqProfiles, loaded.SwapIqProfiles);
            Assert.Equal(settings.RtlUsbBufferCount, loaded.RtlUsbBufferCount);
            Assert.Equal(settings.RtlUsbBufferSizeKb, loaded.RtlUsbBufferSizeKb);
            Assert.Equal(settings.TunerFilterBandwidth, loaded.TunerFilterBandwidth);
            Assert.Equal(settings.UpconverterEnabled, loaded.UpconverterEnabled);
            Assert.Equal(settings.UpconverterLoHz, loaded.UpconverterLoHz);
            Assert.Equal(settings.UpconverterMode, loaded.UpconverterMode);
            Assert.Equal(settings.GpioBandSwitchingEnabled, loaded.GpioBandSwitchingEnabled);
            Assert.Equal(settings.GpioBandTable, loaded.GpioBandTable);
            Assert.Equal(settings.GpioDirectionTable, loaded.GpioDirectionTable);
            Assert.Equal(settings.GainCalibrationTable, loaded.GainCalibrationTable);
            Assert.Equal(settings.AlwaysOnTop, loaded.AlwaysOnTop);
            Assert.Equal(settings.MiniMode, loaded.MiniMode);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Load_MissingOrCorruptFile_ReturnsDefaults()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"aethersdr-missing-{Guid.NewGuid():N}.json");
        var defaults = SettingsStore.Load(missing);
        Assert.Equal(2_048_000u, defaults.SelectedSampleRate);
        Assert.Equal(DemodMode.WFM, defaults.Mode);

        var corrupt = Path.Combine(Path.GetTempPath(), $"aethersdr-corrupt-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(corrupt, "{ not valid json");
            var loaded = SettingsStore.Load(corrupt);
            Assert.Equal(2_048_000u, loaded.SelectedSampleRate);
            Assert.Equal(DemodMode.WFM, loaded.Mode);
        }
        finally
        {
            if (File.Exists(corrupt)) File.Delete(corrupt);
        }
    }
}
