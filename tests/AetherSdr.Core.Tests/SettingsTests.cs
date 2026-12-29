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
                SelectedDeviceIndex = 2,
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
                RtlAgc = true,
                DirectSampling = DirectSamplingMode.Q,
                DeviceOpenRetries = 5,
                DeviceOpenTimeoutMs = 3500,
                ClockSource = "external",
                OffsetTuningEnabled = true,
                OffsetTuningHz = 750_000,
                BiasTee = true,
                SelectedManufacturer = "Airspy",
                SelectedModelId = "airspy-r2",
                SwapIq = true,
                FmStereoEnabled = false,
                FmDeEmphasis = FmDeEmphasisMode.Us75,
                SsbOffsetHz = 1800,
                AutoModeEnabled = true,
                AgcMode = AgcMode.Slow,
                CompressorEnabled = true,
                CompressorThresholdDb = -24,
                CompressorRatio = 8,
                CompressorAttackMs = 5,
                CompressorReleaseMs = 250,
                SignalScaleSPoints = true,
                SignalMeterOffsetDb = 6,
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
            };

            SettingsStore.Save(settings, path);
            var loaded = SettingsStore.Load(path);

            Assert.Equal(settings.SelectedDeviceIndex, loaded.SelectedDeviceIndex);
            Assert.Equal(settings.SelectedAudioDeviceId, loaded.SelectedAudioDeviceId);
            Assert.Equal(settings.SelectedSampleRate, loaded.SelectedSampleRate);
            Assert.Equal(settings.CustomSampleRateHz, loaded.CustomSampleRateHz);
            Assert.Equal(settings.VfoFrequencyHz, loaded.VfoFrequencyHz);
            Assert.Equal(settings.Mode, loaded.Mode);
            Assert.Equal(settings.DirectSampling, loaded.DirectSampling);
            Assert.Equal(settings.ClockSource, loaded.ClockSource);
            Assert.Equal(settings.FmDeEmphasis, loaded.FmDeEmphasis);
            Assert.Equal(settings.AgcMode, loaded.AgcMode);
            Assert.Equal(settings.CompressorRatio, loaded.CompressorRatio);
            Assert.Equal(settings.NotchFrequencyHz, loaded.NotchFrequencyHz);
            Assert.Equal(settings.StepHz, loaded.StepHz);
            Assert.Equal(settings.SpectrumHue, loaded.SpectrumHue);
            Assert.Equal(settings.WaterfallSensitivity, loaded.WaterfallSensitivity);
            Assert.Equal(settings.WindowMaximized, loaded.WindowMaximized);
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
