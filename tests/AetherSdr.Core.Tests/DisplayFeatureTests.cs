using AetherSdr.Core.Dsp;
using AetherSdr.Core.Engine;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class DisplayFeatureTests
{
    [Fact]
    public void FftPolicy_ComputesResolutionBandwidth()
    {
        Assert.Equal(1.0, FftPolicy.EquivalentNoiseBandwidthFactor(FftWindow.Rectangular), 6);
        Assert.InRange(FftPolicy.EquivalentNoiseBandwidthFactor(FftWindow.Hann), 1.49, 1.51);
        Assert.InRange(FftPolicy.EquivalentNoiseBandwidthFactor(FftWindow.Hamming), 1.35, 1.37);
        Assert.InRange(FftPolicy.EquivalentNoiseBandwidthFactor(FftWindow.BlackmanHarris), 1.99, 2.02);
        Assert.InRange(FftPolicy.EquivalentNoiseBandwidthFactor(FftWindow.FlatTop), 3.70, 3.85);
        Assert.Equal(1.5, FftPolicy.EquivalentNoiseBandwidthFactor((FftWindow)99), 6);

        var hann = FftPolicy.ResolutionBandwidthHz(2_400_000, 4096, FftWindow.Hann);
        Assert.InRange(hann, 878.0, 880.0);
        var rectangular = FftPolicy.ResolutionBandwidthHz(2_400_000, 4096, FftWindow.Rectangular);
        Assert.InRange(rectangular, 585.8, 586.1);
        Assert.Equal(0.0, FftPolicy.ResolutionBandwidthHz(0, 4096, FftWindow.Hann));
        Assert.Equal(0.0, FftPolicy.ResolutionBandwidthHz(double.NaN, 4096, FftWindow.Hann));
        Assert.Equal(0.0, FftPolicy.ResolutionBandwidthHz(-1000, 4096, FftWindow.Hann));
    }

    [Fact]
    public void FftPolicy_FormatsResolutionBandwidth()
    {
        Assert.Equal("0 Hz", FftPolicy.FormatRbw(0));
        Assert.Equal("0 Hz", FftPolicy.FormatRbw(-10));
        Assert.Equal("0 Hz", FftPolicy.FormatRbw(double.NaN));
        Assert.Equal("585.9 Hz", FftPolicy.FormatRbw(585.9375));
        Assert.Equal("1.50 kHz", FftPolicy.FormatRbw(1500));
        Assert.Equal("8.79 kHz", FftPolicy.FormatRbw(8789.0625));
    }

    [Fact]
    public void SpectrumDisplayPolicy_FormatsNewDisplayMetadata()
    {
        Assert.Equal(1.6, SpectrumDisplayPolicy.DefaultTraceThickness);
        Assert.Equal(0.5, SpectrumDisplayPolicy.NormalizeTraceThickness(-1));
        Assert.Equal(5.0, SpectrumDisplayPolicy.NormalizeTraceThickness(99));
        Assert.Equal(1.6, SpectrumDisplayPolicy.NormalizeTraceThickness(double.NaN));
        Assert.Equal("1.6 px", SpectrumDisplayPolicy.FormatTraceThickness(1.6));
        Assert.Equal("5.0 px", SpectrumDisplayPolicy.FormatTraceThickness(20));
        Assert.Equal("Min/max hold", SpectrumDisplayPolicy.TraceModeLabel(SpectrumTraceMode.MinMaxHold));
        Assert.Equal("NF -95.5 dBFS", SpectrumDisplayPolicy.FormatNoiseFloorLineLabel(-95.5));
        Assert.Equal("NF --", SpectrumDisplayPolicy.FormatNoiseFloorLineLabel(double.NaN));
        Assert.Equal("NF --", SpectrumDisplayPolicy.FormatNoiseFloorLineLabel(double.PositiveInfinity));
        Assert.Equal("0 Hz", SpectrumDisplayPolicy.FormatFrequencyOffset(0.2));
        Assert.Equal("+250 Hz", SpectrumDisplayPolicy.FormatFrequencyOffset(250));
        Assert.Equal("-1.500 kHz", SpectrumDisplayPolicy.FormatFrequencyOffset(-1500));
        Assert.Equal("+2.520 MHz", SpectrumDisplayPolicy.FormatFrequencyOffset(2_520_000));
        Assert.Equal("0 Hz", SpectrumDisplayPolicy.FormatFrequencyOffset(double.NaN));
        Assert.Equal("LO Δ -1.500 kHz", SpectrumDisplayPolicy.FormatCenterOffsetLabel(-1500));
        Assert.Equal("LO Δ 0 Hz", SpectrumDisplayPolicy.FormatCenterOffsetLabel(double.PositiveInfinity));
    }

    [Fact]
    public void TraceProcessor_TracksMinHoldAlongsideMaxHold()
    {
        var processor = new SpectrumTraceProcessor();
        var first = new[] { -20f, -60f, -40f };
        processor.Update(first, 3, 0.0, 0.0);
        Assert.Equal(first, processor.MinHold.ToArray());
        Assert.Equal(first, processor.MaxHold.ToArray());
        Assert.Equal(first, processor.ForMode(SpectrumTraceMode.MinMaxHold).ToArray());

        var second = new[] { -50f, -10f, -70f };
        processor.Update(second, 3, 0.1, 0.0);
        Assert.Equal(new[] { -50f, -60f, -70f }, processor.MinHold.ToArray());
        Assert.Equal(new[] { -20f, -10f, -40f }, processor.MaxHold.ToArray());
        Assert.Equal(second, processor.ForMode(SpectrumTraceMode.MinMaxHold).ToArray());

        processor.Reset();
        Assert.Equal(0, processor.Count);
        Assert.Empty(processor.MinHold.ToArray());
    }

    [Fact]
    public void TraceProcessor_HandlesInvalidSamplesForMinHold()
    {
        var processor = new SpectrumTraceProcessor();
        processor.Update(new[] { float.NaN, -80f }, 2, 0.0, 0.0);
        Assert.Equal(new[] { SpectrumDisplayPolicy.TraceFloorDb, -80f }, processor.MinHold.ToArray());
        processor.Update(new[] { -120f, float.PositiveInfinity }, 2, 0.1, 0.0);
        Assert.Equal(new[] { -140f, -140f }, processor.MinHold.ToArray());
    }

    [Fact]
    public void ZoomPresetStore_RoundTripsAndNormalizes()
    {
        var presets = new List<PanadapterZoomPreset>
        {
            new("Airband", 121_500_000, 2_048_000, 4.0),
            new("  Weak   ", 7_100_000, 10, 0.1),
            new("", 100, 100, 1),
            new("TooWide", -5, 100, 1),
            new("BigSpan", 14_000_000, 99_000_000, 99),
            new("Airband", 122_000_000, 1_000_000, 8.0),
        };

        var json = PanadapterZoomPresetStore.Serialize(presets);
        var parsed = PanadapterZoomPresetStore.Parse(json);
        Assert.Equal(3, parsed.Count);
        Assert.Equal("Weak", parsed[0].Name);
        Assert.Equal(PanadapterZoomPresetStore.MinSpanHz, parsed[0].SpanHz);
        Assert.Equal(PanadapterZoomPresetStore.MinZoom, parsed[0].Zoom);
        Assert.Equal("BigSpan", parsed[1].Name);
        Assert.Equal(PanadapterZoomPresetStore.MaxSpanHz, parsed[1].SpanHz);
        Assert.Equal(PanadapterZoomPresetStore.MaxZoom, parsed[1].Zoom);
        Assert.Equal("Airband", parsed[2].Name);
        Assert.Equal(122_000_000, parsed[2].CenterFrequencyHz);
        Assert.Contains("122.000 MHz", parsed[2].DetailText);
    }

    [Fact]
    public void ZoomPresetStore_HandlesInvalidInputAndNames()
    {
        Assert.Empty(PanadapterZoomPresetStore.Parse(null));
        Assert.Empty(PanadapterZoomPresetStore.Parse("not json"));
        Assert.Empty(PanadapterZoomPresetStore.Parse("{}"));
        Assert.Equal(string.Empty, PanadapterZoomPresetStore.Serialize(null));
        Assert.Equal(string.Empty, PanadapterZoomPresetStore.Serialize(Array.Empty<PanadapterZoomPreset>()));

        var longName = new string('A', 60);
        var normalized = PanadapterZoomPresetStore.Normalize(new PanadapterZoomPreset(longName, 27_520_000, 2_048_000, double.NaN));
        Assert.NotNull(normalized);
        Assert.Equal(40, normalized!.Name.Length);
        Assert.Equal(PanadapterZoomPresetStore.MinZoom, normalized.Zoom);

        Assert.Equal("Preset 1", PanadapterZoomPresetStore.NextName(Array.Empty<PanadapterZoomPreset>()));
        Assert.Equal("Preset 2", PanadapterZoomPresetStore.NextName(new[]
        {
            new PanadapterZoomPreset("Preset 1", 1_000_000, 1_000_000, 1),
        }));
    }

    [Fact]
    public void ZoomPresetStore_CapsPresetCount()
    {
        var presets = Enumerable.Range(1, 25)
            .Select(i => new PanadapterZoomPreset($"P{i}", 1_000_000 * i, 1_000_000, 1))
            .ToList();
        var json = PanadapterZoomPresetStore.Serialize(presets);
        Assert.Equal(PanadapterZoomPresetStore.MaxPresets, PanadapterZoomPresetStore.Parse(json).Count);
    }

    [Fact]
    public void SpectrumExportPolicy_BuildsUniquePngPaths()
    {
        var stamp = new DateTime(2026, 12, 31, 18, 45, 9);
        Assert.Equal("spectrum_20261231_184509.png",
            Path.GetFileName(SpectrumExportPolicy.BuildFilePath("folder", stamp)));
        Assert.Equal(Path.Combine("folder", "spectrum_20261231_184509.png"),
            SpectrumExportPolicy.BuildFilePath("folder", stamp));

        var dir = Path.Combine(Path.GetTempPath(), "aethersdr-export-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var first = SpectrumExportPolicy.EnsureUniquePath(dir, stamp);
            Assert.Equal(Path.Combine(dir, "spectrum_20261231_184509.png"), first);
            File.WriteAllBytes(first, Array.Empty<byte>());
            var second = SpectrumExportPolicy.EnsureUniquePath(dir, stamp);
            Assert.Equal(Path.Combine(dir, "spectrum_20261231_184509_002.png"), second);
            File.WriteAllBytes(second, Array.Empty<byte>());
            var third = SpectrumExportPolicy.EnsureUniquePath(dir, stamp);
            Assert.Equal(Path.Combine(dir, "spectrum_20261231_184509_003.png"), third);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void NewDisplaySettings_RoundTripJsonAndIni()
    {
        var presetJson = PanadapterZoomPresetStore.Serialize(new[]
        {
            new PanadapterZoomPreset("Airband", 121_500_000, 2_048_000, 4),
            new PanadapterZoomPreset("Shortwave", 27_520_000, 1_000_000, 2),
        });
        var settings = new AppSettings
        {
            TraceMode = SpectrumTraceMode.MinMaxHold,
            SpectrumSmoothing = 42,
            SpectrumTraceThickness = 3.2,
            NoiseFloorLineEnabled = false,
            PanadapterZoomPresets = presetJson,
            GridDensity = SpectrumGridDensity.Sparse,
            FrequencyAxisUnits = SpectrumFrequencyUnit.Hz,
            FrequencyLabelFormat = SpectrumLabelFormat.Detailed,
        };

        var json = SettingsStore.ToJson(settings);
        Assert.Contains("\"TraceMode\": \"MinMaxHold\"", json);
        Assert.Contains("\"NoiseFloorLineEnabled\": false", json);
        Assert.True(SettingsStore.TryFromJson(json, out var fromJson));
        Assert.Equal(SpectrumTraceMode.MinMaxHold, fromJson.TraceMode);
        Assert.Equal(3.2, fromJson.SpectrumTraceThickness);
        Assert.False(fromJson.NoiseFloorLineEnabled);
        Assert.Equal(presetJson, fromJson.PanadapterZoomPresets);
        Assert.Equal(2, PanadapterZoomPresetStore.Parse(fromJson.PanadapterZoomPresets).Count);

        var ini = IniSettings.Write(settings);
        Assert.Contains("TraceMode=MinMaxHold", ini);
        Assert.Contains("SpectrumTraceThickness=3.2", ini);
        Assert.Contains("NoiseFloorLineEnabled=false", ini);
        Assert.Contains("PanadapterZoomPresets=", ini);
        var fromIni = IniSettings.Parse(ini);
        Assert.Equal(SpectrumTraceMode.MinMaxHold, fromIni.TraceMode);
        Assert.Equal(42, fromIni.SpectrumSmoothing);
        Assert.Equal(3.2, fromIni.SpectrumTraceThickness);
        Assert.False(fromIni.NoiseFloorLineEnabled);
        Assert.Equal(SpectrumGridDensity.Sparse, fromIni.GridDensity);
        Assert.Equal(SpectrumFrequencyUnit.Hz, fromIni.FrequencyAxisUnits);
        Assert.Equal(SpectrumLabelFormat.Detailed, fromIni.FrequencyLabelFormat);
        Assert.Equal(presetJson, fromIni.PanadapterZoomPresets);
    }
}
