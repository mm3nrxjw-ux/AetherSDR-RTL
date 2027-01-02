using System.Globalization;
using System.Reflection;
using System.Text;

namespace AetherSdr.Core.Settings;

public static class IniSettings
{
    private static readonly string[] SectionOrder =
    {
        "General",
        "Logging",
        "Receiver",
        "Audio",
        "NoiseReduction",
        "Display",
        "Control",
        "Shortcuts",
        "Window",
    };

    private static readonly Dictionary<string, string> SectionByProperty = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Version"] = "General",
        ["Theme"] = "General",
        ["AccentColor"] = "General",
        ["LogLevel"] = "Logging",
        ["LogRotationSizeMb"] = "Logging",
        ["LogMaxFiles"] = "Logging",
        ["WheelMode"] = "Display",
        ["ToastDurationMs"] = "Display",
        ["WaterfallTimeAxis"] = "Display",
        ["DpiAwareness"] = "Display",
        ["FontScalePercent"] = "Display",
        ["SelectedDeviceIndex"] = "Receiver",
        ["PinnedDeviceSerial"] = "Receiver",
        ["SelectedSampleRate"] = "Receiver",
        ["CustomSampleRateHz"] = "Receiver",
        ["VfoFrequencyHz"] = "Receiver",
        ["BandwidthHz"] = "Receiver",
        ["Mode"] = "Receiver",
        ["Ppm"] = "Receiver",
        ["PpmHfOffset"] = "Receiver",
        ["PpmVhfOffset"] = "Receiver",
        ["PpmUhfOffset"] = "Receiver",
        ["FrequencyCalibrationTable"] = "Receiver",
        ["DspThreadPriority"] = "Receiver",
        ["DspThreadAffinityCore"] = "Receiver",
        ["WatchdogEnabled"] = "Receiver",
        ["WatchdogStallSeconds"] = "Receiver",
        ["GainAuto"] = "Receiver",
        ["GainTenthDb"] = "Receiver",
        ["GainStageTable"] = "Receiver",
        ["RtlGainDistribution"] = "Receiver",
        ["RtlGainTable"] = "Receiver",
        ["RtlAgc"] = "Receiver",
        ["RtlAgcThreshold"] = "Receiver",
        ["RtlAgcAttack"] = "Receiver",
        ["RtlAgcDecay"] = "Receiver",
        ["RtlUsbBufferCount"] = "Receiver",
        ["RtlUsbBufferSizeKb"] = "Receiver",
        ["SoapyStreamArgs"] = "Receiver",
        ["SoapyModuleSearchPaths"] = "Receiver",
        ["TunerFilterBandwidth"] = "Receiver",
        ["DirectSampling"] = "Receiver",
        ["DeviceOpenRetries"] = "Receiver",
        ["DeviceOpenTimeoutMs"] = "Receiver",
        ["ClockSource"] = "Receiver",
        ["TimeSource"] = "Receiver",
        ["Antenna"] = "Receiver",
        ["AmDetector"] = "Receiver",
        ["SquelchMode"] = "Receiver",
        ["CtcssToneHz"] = "Receiver",
        ["DcsCode"] = "Receiver",
        ["DcsPolarity"] = "Receiver",
        ["ScanToneFilterEnabled"] = "Receiver",
        ["ToneScanDurationSeconds"] = "Receiver",
        ["RepeaterShift"] = "Receiver",
        ["RepeaterOffsetHz"] = "Receiver",
        ["ScanHistoryLogEnabled"] = "Receiver",
        ["BandwidthMarkersEnabled"] = "Display",
        ["MarkerAFrequencyHz"] = "Display",
        ["MarkerBFrequencyHz"] = "Display",
        ["WaterfallCustomMap"] = "Display",
        ["ScheduledActions"] = "General",
        ["StartupProfile"] = "General",
        ["ProfileAutoSelectByBand"] = "General",
        ["ProfileAutoSelectBySerial"] = "General",
        ["ControlApiEnabled"] = "Control",
        ["ControlApiPort"] = "Control",
        ["TciEnabled"] = "Control",
        ["TciPort"] = "Control",
        ["CatEnabled"] = "Control",
        ["CatPort"] = "Control",
        ["ControlToken"] = "Control",
        ["OffsetTuningEnabled"] = "Receiver",
        ["OffsetTuningHz"] = "Receiver",
        ["UpconverterEnabled"] = "Receiver",
        ["UpconverterLoHz"] = "Receiver",
        ["UpconverterMode"] = "Receiver",
        ["GpioBandSwitchingEnabled"] = "Receiver",
        ["GpioBandTable"] = "Receiver",
        ["GpioDirectionTable"] = "Receiver",
        ["DcOffsetMode"] = "Receiver",
        ["DcOffsetManualI"] = "Receiver",
        ["DcOffsetManualQ"] = "Receiver",
        ["IqImbalanceEnabled"] = "Receiver",
        ["IqImbalanceAmplitudeDb"] = "Receiver",
        ["IqImbalancePhaseDeg"] = "Receiver",
        ["BiasTee"] = "Receiver",
        ["BiasTeeProfiles"] = "Receiver",
        ["SelectedManufacturer"] = "Receiver",
        ["SelectedModelId"] = "Receiver",
        ["SwapIq"] = "Receiver",
        ["SwapIqProfiles"] = "Receiver",
        ["FmStereoEnabled"] = "Receiver",
        ["FmDeEmphasis"] = "Receiver",
        ["FmPilotLockThresholdPercent"] = "Receiver",
        ["FmStereoBlendPercent"] = "Receiver",
        ["FmNoiseReductionPercent"] = "Audio",
        ["SsbOffsetHz"] = "Receiver",
        ["SsbLowCutHz"] = "Receiver",
        ["SsbHighCutHz"] = "Receiver",
        ["CwPitchHz"] = "Receiver",
        ["CwBandwidthHz"] = "Receiver",
        ["CwDecoderEnabled"] = "Receiver",
        ["CwDecoderWpm"] = "Receiver",
        ["CwDecoderThresholdPercent"] = "Receiver",
        ["AutoModeEnabled"] = "Receiver",
        ["BandIndex"] = "Receiver",
        ["StepHz"] = "Receiver",
        ["BandPlan"] = "Receiver",
        ["ScanDwellMs"] = "Receiver",
        ["ScanResumeDelayMs"] = "Receiver",
        ["ScanSkipList"] = "Receiver",
        ["ScanMode"] = "Receiver",
        ["ScanAutoThreshold"] = "Receiver",
        ["ScanSource"] = "Receiver",
        ["ScanRanges"] = "Receiver",
        ["MemoryBanks"] = "Receiver",
        ["PriorityEnabled"] = "Receiver",
        ["PriorityFrequencyHz"] = "Receiver",
        ["PriorityIntervalMs"] = "Receiver",
        ["SelectedAudioDeviceId"] = "Audio",
        ["SquelchDb"] = "Audio",
        ["Volume"] = "Audio",
        ["Muted"] = "Audio",
        ["AudioExclusiveMode"] = "Audio",
        ["AudioLatencyMs"] = "Audio",
        ["AudioJitterBufferMs"] = "Audio",
        ["AudioOutputSampleRate"] = "Audio",
        ["AudioChannelMode"] = "Audio",
        ["AudioChannelMapping"] = "Audio",
        ["RecordFormat"] = "Audio",
        ["RecordScheduleEnabled"] = "Audio",
        ["RecordScheduleStart"] = "Audio",
        ["RecordScheduleStop"] = "Audio",
        ["RecordSplitMode"] = "Audio",
        ["RecordSplitDurationSeconds"] = "Audio",
        ["RecordSplitSizeMb"] = "Audio",
        ["AgcMode"] = "Audio",
        ["AgcTargetLevelPercent"] = "Audio",
        ["AgcAttackMs"] = "Audio",
        ["AgcReleaseMs"] = "Audio",
        ["AgcDecayMs"] = "Audio",
        ["CompressorEnabled"] = "Audio",
        ["CompressorThresholdDb"] = "Audio",
        ["CompressorRatio"] = "Audio",
        ["CompressorAttackMs"] = "Audio",
        ["CompressorReleaseMs"] = "Audio",
        ["NbEnabled"] = "NoiseReduction",
        ["NbLevel"] = "NoiseReduction",
        ["AnlEnabled"] = "NoiseReduction",
        ["AnlLevel"] = "NoiseReduction",
        ["NotchEnabled"] = "NoiseReduction",
        ["NotchFrequencyHz"] = "NoiseReduction",
        ["AutoNotchEnabled"] = "NoiseReduction",
        ["AutoNotchLevel"] = "NoiseReduction",
        ["SpectralNrEnabled"] = "NoiseReduction",
        ["SpectralNrMode"] = "NoiseReduction",
        ["SpectralNrStrength"] = "NoiseReduction",
        ["AdaptiveFilterEnabled"] = "NoiseReduction",
        ["AdaptiveFilterMode"] = "NoiseReduction",
        ["AdaptiveFilterStrength"] = "NoiseReduction",
        ["EqualizerEnabled"] = "Audio",
        ["EqualizerGains"] = "Audio",
        ["SignalScaleSPoints"] = "Display",
        ["GpuRenderingEnabled"] = "Display",
        ["SignalScaleDbm"] = "Display",
        ["SignalDbmOffsetDb"] = "Display",
        ["AntennaOffsetDb"] = "Display",
        ["SignalMeterOffsetDb"] = "Display",
        ["GainCalibrationTable"] = "Display",
        ["S9ReceiverOffsets"] = "Display",
        ["S9BandOffsets"] = "Display",
        ["SpectrumHue"] = "Display",
        ["SpectrumContrast"] = "Display",
        ["SpectrumBrightness"] = "Display",
        ["SpectrumSensitivity"] = "Display",
        ["WaterfallHue"] = "Display",
        ["WaterfallContrast"] = "Display",
        ["WaterfallBrightness"] = "Display",
        ["WaterfallSensitivity"] = "Display",
        ["WaterfallPalette"] = "Display",
        ["WaterfallGamma"] = "Display",
        ["WaterfallRowsPerSecond"] = "Display",
        ["WaterfallHistoryRows"] = "Display",
        ["TraceMode"] = "Display",
        ["PeakHoldDecayDbPerSecond"] = "Display",
        ["SpectrumSmoothing"] = "Display",
        ["GridDensity"] = "Display",
        ["FrequencyAxisUnits"] = "Display",
        ["FrequencyLabelFormat"] = "Display",
        ["SpectrumTraceThickness"] = "Display",
        ["NoiseFloorLineEnabled"] = "Display",
        ["PanadapterZoomPresets"] = "Display",
        ["AutoNoiseFloorEnabled"] = "Display",
        ["FftSize"] = "Display",
        ["FftWindow"] = "Display",
        ["FftAveraging"] = "Display",
        ["FftOverlapPercent"] = "Display",
        ["ShowFrequencyPanel"] = "Window",
        ["ShowDemodulationPanel"] = "Window",
        ["ShowNoiseReductionPanel"] = "Window",
        ["ShowCompressorPanel"] = "Window",
        ["ShowAudioPanel"] = "Window",
        ["ShowHardwarePanel"] = "Window",
        ["ShowBandPresetsPanel"] = "Window",
        ["ShowBandScannerPanel"] = "Window",
        ["ShowDisplayControlsPanel"] = "Window",
        ["ShowStatusReceiver"] = "Window",
        ["ShowStatusSampleRate"] = "Window",
        ["ShowStatusTuner"] = "Window",
        ["ShowStatusFft"] = "Window",
        ["ShowStatusHint"] = "Window",
        ["ShowStatusAudio"] = "Window",
        ["ShowStatusBuffer"] = "Window",
        ["ShortcutStepUp"] = "Shortcuts",
        ["ShortcutStepDown"] = "Shortcuts",
        ["ShortcutStepPageUp"] = "Shortcuts",
        ["ShortcutStepPageDown"] = "Shortcuts",
        ["ShortcutToggleRecord"] = "Shortcuts",
        ["ShortcutToggleMute"] = "Shortcuts",
        ["ShortcutZoomIn"] = "Shortcuts",
        ["ShortcutZoomOut"] = "Shortcuts",
        ["ShortcutResetZoom"] = "Shortcuts",
        ["ShortcutRefreshDevices"] = "Shortcuts",
        ["ShortcutToggleFullScreen"] = "Shortcuts",
        ["ShortcutToggleMiniMode"] = "Shortcuts",
        ["ShortcutToggleAlwaysOnTop"] = "Shortcuts",
        ["ShortcutMinimizeToTray"] = "Shortcuts",
        ["ShortcutShowAbout"] = "Shortcuts",
        ["ShortcutShowProfiles"] = "Shortcuts",
        ["ShortcutShowScheduledActions"] = "Shortcuts",
        ["ShortcutScanTones"] = "Shortcuts",
        ["ShortcutCycleSquelchMode"] = "Shortcuts",
        ["ShortcutSetMarkerA"] = "Shortcuts",
        ["ShortcutSetMarkerB"] = "Shortcuts",
        ["ShortcutClearMarkers"] = "Shortcuts",
        ["WindowWidth"] = "Window",
        ["WindowHeight"] = "Window",
        ["WindowMaximized"] = "Window",
        ["LastMonitorId"] = "Window",
        ["MonitorLayouts"] = "Window",
        ["DetachedPanels"] = "Window",
        ["DetachedPanelLayouts"] = "Window",
        ["LeftPanelWidth"] = "Window",
        ["RightPanelWidth"] = "Window",
        ["PanelLayoutPresets"] = "Window",
        ["AlwaysOnTop"] = "Window",
        ["MiniMode"] = "Window",
    };

    private static readonly PropertyInfo[] Properties = typeof(AppSettings)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.CanRead && p.CanWrite)
        .ToArray();

    public static string Write(AppSettings settings)
    {
        var sb = new StringBuilder();
        sb.AppendLine("; AetherSDR configuration file");
        sb.AppendLine("; Edit values and restart AetherSDR. Booleans: true/false. Enums use their names.");
        sb.AppendLine("; Values are saved back here when the app exits.");

        foreach (var section in SectionOrder)
        {
            var sectionProperties = Properties
                .Where(p => string.Equals(SectionFor(p.Name), section, StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (sectionProperties.Length == 0) continue;

            sb.AppendLine();
            sb.AppendLine($"[{section}]");
            foreach (var property in sectionProperties)
            {
                sb.AppendLine($"{property.Name}={FormatValue(property.GetValue(settings))}");
            }
        }

        return sb.ToString();
    }

    public static AppSettings Parse(string text) =>
        TryParse(text, out var settings) ? settings : new AppSettings();

    public static bool TryParse(string text, out AppSettings settings)
    {
        settings = new AppSettings();
        if (string.IsNullOrWhiteSpace(text)) return false;

        var recognized = false;
        var properties = Properties.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#') || line.StartsWith('['))
            {
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator <= 0) continue;

            var key = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim();
            if (!properties.TryGetValue(key, out var property)) continue;
            if (TryParseValue(property.PropertyType, value, out var parsed))
            {
                property.SetValue(settings, parsed);
                recognized = true;
            }
        }

        return recognized;
    }

    private static string SectionFor(string propertyName) =>
        SectionByProperty.TryGetValue(propertyName, out var section) ? section : "General";

    private static string FormatValue(object? value) => value switch
    {
        null => string.Empty,
        bool boolean => boolean ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    private static bool TryParseValue(Type type, string value, out object? parsed)
    {
        parsed = null;
        var underlying = Nullable.GetUnderlyingType(type) ?? type;

        if (underlying == typeof(string))
        {
            parsed = Unquote(value);
            return true;
        }

        if (underlying == typeof(bool))
        {
            if (bool.TryParse(value, out var boolean))
            {
                parsed = boolean;
                return true;
            }

            if (value == "1" || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "on", StringComparison.OrdinalIgnoreCase))
            {
                parsed = true;
                return true;
            }

            if (value == "0" || string.Equals(value, "no", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "off", StringComparison.OrdinalIgnoreCase))
            {
                parsed = false;
                return true;
            }

            return false;
        }

        if (underlying.IsEnum)
        {
            if (Enum.TryParse(underlying, value, ignoreCase: true, out var enumValue) &&
                enumValue != null &&
                Enum.IsDefined(underlying, enumValue))
            {
                parsed = enumValue;
                return true;
            }

            return false;
        }

        if (underlying == typeof(int))
        {
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
            {
                parsed = integer;
                return true;
            }

            return false;
        }

        if (underlying == typeof(uint))
        {
            if (uint.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unsigned))
            {
                parsed = unsigned;
                return true;
            }

            return false;
        }

        if (underlying == typeof(double))
        {
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            {
                parsed = number;
                return true;
            }

            return false;
        }

        try
        {
            parsed = Convert.ChangeType(value, underlying, CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string Unquote(string value)
    {
        if (value.Length >= 2 &&
            ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
        {
            return value[1..^1];
        }

        return value;
    }
}
