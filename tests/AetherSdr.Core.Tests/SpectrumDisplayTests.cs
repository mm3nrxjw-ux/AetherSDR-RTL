using AetherSdr.Core.Dsp;
using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Tests;

public class SpectrumDisplayTests
{
    [Fact]
    public void Policy_NormalizesAndFormats()
    {
        Assert.Equal(30.0, SpectrumDisplayPolicy.DefaultRowsPerSecond);
        Assert.Equal(360, SpectrumDisplayPolicy.DefaultHistoryRows);
        Assert.Equal(1.0, SpectrumDisplayPolicy.DefaultGamma);
        Assert.Equal(2.4, SpectrumDisplayPolicy.DefaultPeakDecayDbPerSecond);
        Assert.Equal(5.0, SpectrumDisplayPolicy.NormalizeRowsPerSecond(1));
        Assert.Equal(60.0, SpectrumDisplayPolicy.NormalizeRowsPerSecond(100));
        Assert.Equal(30.0, SpectrumDisplayPolicy.NormalizeRowsPerSecond(double.NaN));
        Assert.Equal(60, SpectrumDisplayPolicy.NormalizeHistoryRows(1));
        Assert.Equal(600, SpectrumDisplayPolicy.NormalizeHistoryRows(1000));
        Assert.Equal(120, SpectrumDisplayPolicy.NormalizeHistoryRows(120));
        Assert.Equal(0.5, SpectrumDisplayPolicy.NormalizeGamma(0.1));
        Assert.Equal(2.0, SpectrumDisplayPolicy.NormalizeGamma(5));
        Assert.Equal(1.0, SpectrumDisplayPolicy.NormalizeGamma(double.NaN));
        Assert.Equal(0.0, SpectrumDisplayPolicy.NormalizePeakDecay(-5));
        Assert.Equal(20.0, SpectrumDisplayPolicy.NormalizePeakDecay(99));
        Assert.Equal(2.4, SpectrumDisplayPolicy.NormalizePeakDecay(double.NaN));
        Assert.Equal(WaterfallPalettePreset.Magma, SpectrumDisplayPolicy.NormalizePalette((WaterfallPalettePreset)99));
        Assert.Equal(SpectrumTraceMode.Live, SpectrumDisplayPolicy.NormalizeTraceMode((SpectrumTraceMode)99));
        Assert.Equal("Magma", SpectrumDisplayPolicy.PaletteLabel(WaterfallPalettePreset.Magma));
        Assert.Equal("Inferno", SpectrumDisplayPolicy.PaletteLabel(WaterfallPalettePreset.Inferno));
        Assert.Equal("Plasma", SpectrumDisplayPolicy.PaletteLabel(WaterfallPalettePreset.Plasma));
        Assert.Equal("Viridis", SpectrumDisplayPolicy.PaletteLabel(WaterfallPalettePreset.Viridis));
        Assert.Equal("Ocean", SpectrumDisplayPolicy.PaletteLabel(WaterfallPalettePreset.Ocean));
        Assert.Equal("Fire", SpectrumDisplayPolicy.PaletteLabel(WaterfallPalettePreset.Fire));
        Assert.Equal("Grayscale", SpectrumDisplayPolicy.PaletteLabel(WaterfallPalettePreset.Grayscale));
        Assert.Equal("Classic", SpectrumDisplayPolicy.PaletteLabel(WaterfallPalettePreset.Classic));
        Assert.Equal("Live", SpectrumDisplayPolicy.TraceModeLabel(SpectrumTraceMode.Live));
        Assert.Equal("Max hold", SpectrumDisplayPolicy.TraceModeLabel(SpectrumTraceMode.MaxHold));
        Assert.Equal("Average", SpectrumDisplayPolicy.TraceModeLabel(SpectrumTraceMode.Average));
        Assert.Equal("30 rows/s", SpectrumDisplayPolicy.FormatRowsPerSecond(30));
        Assert.Equal("360 rows", SpectrumDisplayPolicy.FormatHistoryRows(360));
        Assert.Equal("1.00", SpectrumDisplayPolicy.FormatGamma(1));
        Assert.Equal("2.4 dB/s", SpectrumDisplayPolicy.FormatPeakDecay(2.4));
        Assert.Equal("Viridis palette · gamma 1.20 · 20 rows/s · 240 rows",
            SpectrumDisplayPolicy.FormatWaterfallSummary(WaterfallPalettePreset.Viridis, 1.2, 20, 240));
        Assert.Equal("Max hold · peak decay 0.0 dB/s",
            SpectrumDisplayPolicy.FormatTraceSummary(SpectrumTraceMode.MaxHold, 0));
        Assert.Equal(0.0, SpectrumDisplayPolicy.DefaultSmoothing);
        Assert.Equal(0.0, SpectrumDisplayPolicy.NormalizeSmoothing(-5));
        Assert.Equal(100.0, SpectrumDisplayPolicy.NormalizeSmoothing(200));
        Assert.Equal(0.0, SpectrumDisplayPolicy.NormalizeSmoothing(double.NaN));
        Assert.Equal(1.0, SpectrumDisplayPolicy.SmoothingAlpha(0));
        Assert.InRange(SpectrumDisplayPolicy.SmoothingAlpha(100), 0.0384, 0.0385);
        Assert.Equal(SpectrumGridDensity.Standard, SpectrumDisplayPolicy.NormalizeGridDensity((SpectrumGridDensity)99));
        Assert.Equal(SpectrumFrequencyUnit.Auto, SpectrumDisplayPolicy.NormalizeFrequencyUnit((SpectrumFrequencyUnit)99));
        Assert.Equal(SpectrumLabelFormat.Standard, SpectrumDisplayPolicy.NormalizeLabelFormat((SpectrumLabelFormat)99));
        Assert.Equal(4, SpectrumDisplayPolicy.HorizontalDivisions(SpectrumGridDensity.Sparse));
        Assert.Equal(5, SpectrumDisplayPolicy.HorizontalDivisions(SpectrumGridDensity.Standard));
        Assert.Equal(10, SpectrumDisplayPolicy.HorizontalDivisions(SpectrumGridDensity.Dense));
        Assert.Equal(4, SpectrumDisplayPolicy.VerticalDivisions(SpectrumGridDensity.Sparse));
        Assert.Equal(6, SpectrumDisplayPolicy.VerticalDivisions(SpectrumGridDensity.Standard));
        Assert.Equal(12, SpectrumDisplayPolicy.VerticalDivisions(SpectrumGridDensity.Dense));
        Assert.Equal(1, SpectrumDisplayPolicy.FrequencyLabelStep(SpectrumGridDensity.Standard));
        Assert.Equal(2, SpectrumDisplayPolicy.FrequencyLabelStep(SpectrumGridDensity.Dense));
        Assert.Equal("Sparse", SpectrumDisplayPolicy.GridDensityLabel(SpectrumGridDensity.Sparse));
        Assert.Equal("Standard", SpectrumDisplayPolicy.GridDensityLabel(SpectrumGridDensity.Standard));
        Assert.Equal("Dense", SpectrumDisplayPolicy.GridDensityLabel(SpectrumGridDensity.Dense));
        Assert.Equal("Auto", SpectrumDisplayPolicy.FrequencyUnitLabel(SpectrumFrequencyUnit.Auto));
        Assert.Equal("MHz", SpectrumDisplayPolicy.FrequencyUnitLabel(SpectrumFrequencyUnit.MHz));
        Assert.Equal("kHz", SpectrumDisplayPolicy.FrequencyUnitLabel(SpectrumFrequencyUnit.kHz));
        Assert.Equal("Hz", SpectrumDisplayPolicy.FrequencyUnitLabel(SpectrumFrequencyUnit.Hz));
        Assert.Equal("Compact", SpectrumDisplayPolicy.LabelFormatLabel(SpectrumLabelFormat.Compact));
        Assert.Equal("Detailed", SpectrumDisplayPolicy.LabelFormatLabel(SpectrumLabelFormat.Detailed));
        Assert.Equal(SpectrumFrequencyUnit.MHz, SpectrumDisplayPolicy.ResolveFrequencyUnit(2_048_000, SpectrumFrequencyUnit.Auto));
        Assert.Equal(SpectrumFrequencyUnit.kHz, SpectrumDisplayPolicy.ResolveFrequencyUnit(50_000, SpectrumFrequencyUnit.Auto));
        Assert.Equal(SpectrumFrequencyUnit.Hz, SpectrumDisplayPolicy.ResolveFrequencyUnit(500, SpectrumFrequencyUnit.Auto));
        Assert.Equal(SpectrumFrequencyUnit.Hz, SpectrumDisplayPolicy.ResolveFrequencyUnit(2_048_000, SpectrumFrequencyUnit.Hz));
        Assert.Equal("27.520 MHz", SpectrumDisplayPolicy.FormatFrequencyLabel(27_520_000, 2_048_000, SpectrumFrequencyUnit.Auto, SpectrumLabelFormat.Standard));
        Assert.Equal("27.52", SpectrumDisplayPolicy.FormatFrequencyLabel(27_520_000, 2_048_000, SpectrumFrequencyUnit.Auto, SpectrumLabelFormat.Compact));
        Assert.Equal("27.5200 MHz", SpectrumDisplayPolicy.FormatFrequencyLabel(27_520_000, 2_048_000, SpectrumFrequencyUnit.Auto, SpectrumLabelFormat.Detailed));
        Assert.Equal("27520 kHz", SpectrumDisplayPolicy.FormatFrequencyLabel(27_520_000, 2_048_000, SpectrumFrequencyUnit.kHz, SpectrumLabelFormat.Standard));
        Assert.Equal("27520000 Hz", SpectrumDisplayPolicy.FormatFrequencyLabel(27_520_000, 500, SpectrumFrequencyUnit.Hz, SpectrumLabelFormat.Standard));
        Assert.Equal("27520000", SpectrumDisplayPolicy.FormatFrequencyLabel(27_520_000, 500, SpectrumFrequencyUnit.Hz, SpectrumLabelFormat.Compact));
        Assert.Equal("-20", SpectrumDisplayPolicy.FormatDbAxisLabel(-20, false, false, SpectrumLabelFormat.Standard));
        Assert.Equal("0 dBFS", SpectrumDisplayPolicy.FormatDbAxisLabel(0, false, true, SpectrumLabelFormat.Standard));
        Assert.Equal("0", SpectrumDisplayPolicy.FormatDbAxisLabel(0, false, true, SpectrumLabelFormat.Compact));
        Assert.Equal("-20 dBFS", SpectrumDisplayPolicy.FormatDbAxisLabel(-20, false, false, SpectrumLabelFormat.Detailed));
        Assert.Equal(SignalScale.FormatSPoints(-20), SpectrumDisplayPolicy.FormatDbAxisLabel(-20, true, false, SpectrumLabelFormat.Standard));
        Assert.Equal("50%", SpectrumDisplayPolicy.FormatSmoothing(50));
        Assert.Equal("Standard (6x5 divisions) · Auto units · Standard labels",
            SpectrumDisplayPolicy.FormatGridSummary(SpectrumGridDensity.Standard, SpectrumFrequencyUnit.Auto, SpectrumLabelFormat.Standard));
    }

    [Fact]
    public void TraceProcessor_SmoothsLiveTraceWithoutChangingRawTraces()
    {
        var processor = new SpectrumTraceProcessor();
        processor.Update(new[] { -80f, -80f }, 2, 0.0, 5.0, 0.2, 50.0);
        processor.Update(new[] { -20f, -20f }, 2, 0.1, 5.0, 0.2, 50.0);
        var expectedLive = -80f + 60f * (float)SpectrumDisplayPolicy.SmoothingAlpha(50.0);
        Assert.InRange(processor.ForMode(SpectrumTraceMode.Live)[0], expectedLive - 0.001f, expectedLive + 0.001f);
        Assert.Equal(-20f, processor.Peak[0]);
        Assert.Equal(-20f, processor.MaxHold[0]);
        Assert.Equal(-68f, processor.Average[0]);
        processor.Update(new[] { -30f, -30f }, 2, 0.1, 5.0, 0.2, 0.0);
        Assert.Equal(-30f, processor.ForMode(SpectrumTraceMode.Live)[0]);
    }

    [Fact]
    public void TraceProcessor_UpdatesLivePeakMaxHoldAndAverage()
    {
        var processor = new SpectrumTraceProcessor();
        var first = new[] { 0f, -40f, -80f };
        processor.Update(first, 3, 0.0, 10.0);
        Assert.Equal(3, processor.Count);
        Assert.Equal(first, processor.ForMode(SpectrumTraceMode.Live).ToArray());
        Assert.Equal(first, processor.Peak.ToArray());
        Assert.Equal(first, processor.MaxHold.ToArray());
        Assert.Equal(first, processor.Average.ToArray());

        var second = new[] { -20f, -20f, -20f };
        processor.Update(second, 3, 0.1, 10.0);
        Assert.Equal(second, processor.ForMode(SpectrumTraceMode.Live).ToArray());
        Assert.Equal(new[] { -1f, -20f, -20f }, processor.Peak.ToArray());
        Assert.Equal(new[] { 0f, -20f, -20f }, processor.MaxHold.ToArray());
        Assert.Equal(new[] { -4f, -36f, -68f }, processor.Average.ToArray());

        var third = new[] { -100f, -100f, -100f };
        processor.Update(third, 3, 0.1, 10.0);
        Assert.Equal(new[] { -2f, -21f, -21f }, processor.Peak.ToArray());
        Assert.Equal(new[] { 0f, -20f, -20f }, processor.MaxHold.ToArray());
        Assert.Equal(-100f, processor.ForMode(SpectrumTraceMode.Live)[0]);
        Assert.InRange(processor.Average[0], -23.2f, -23.1f);
    }

    [Fact]
    public void TraceProcessor_ZeroPeakDecayHoldsPeak()
    {
        var processor = new SpectrumTraceProcessor();
        processor.Update(new[] { -10f, -30f }, 2, 0.0, 0.0);
        processor.Update(new[] { -80f, -90f }, 2, 0.2, 0.0);
        Assert.Equal(new[] { -10f, -30f }, processor.Peak.ToArray());
        Assert.Equal(new[] { -10f, -30f }, processor.MaxHold.ToArray());
    }

    [Fact]
    public void TraceProcessor_PeakDecayClampsToFloorAndElapsedTime()
    {
        var processor = new SpectrumTraceProcessor();
        processor.Update(new[] { 0f, 0f }, 2, 0.0, 20.0);
        processor.Update(new[] { -200f, -200f }, 2, 5.0, 20.0);
        Assert.Equal(new[] { -10f, -10f }, processor.Peak.ToArray());
        for (var i = 0; i < 40; i++)
        {
            processor.Update(new[] { -200f, -200f }, 2, 0.5, 20.0);
        }

        Assert.Equal(SpectrumDisplayPolicy.TraceFloorDb, processor.Peak[0]);
        Assert.Equal(SpectrumDisplayPolicy.TraceFloorDb, processor.Peak[1]);
        Assert.Equal(0f, processor.MaxHold[0]);
    }

    [Fact]
    public void TraceProcessor_ResetAndCountChangeReseed()
    {
        var processor = new SpectrumTraceProcessor();
        processor.Update(new[] { -10f, -20f, -30f }, 3, 0.0, 5.0);
        processor.Update(new[] { -80f, -80f, -80f }, 3, 0.1, 5.0);
        processor.Reset();
        Assert.Equal(0, processor.Count);
        processor.Update(new[] { -50f, -60f }, 2, 0.0, 5.0);
        Assert.Equal(2, processor.Count);
        Assert.Equal(new[] { -50f, -60f }, processor.Peak.ToArray());
        Assert.Equal(new[] { -50f, -60f }, processor.MaxHold.ToArray());
        Assert.Equal(new[] { -50f, -60f }, processor.Average.ToArray());
        processor.Update(new[] { -40f, -70f, -10f }, 3, 0.1, 5.0);
        Assert.Equal(3, processor.Count);
        Assert.Equal(new[] { -40f, -70f, -10f }, processor.MaxHold.ToArray());
    }

    [Fact]
    public void TraceProcessor_HandlesNonFiniteAndAverageAlphaBounds()
    {
        var processor = new SpectrumTraceProcessor();
        processor.Update(new[] { float.NaN, -20f }, 2, 0.0, 5.0);
        Assert.Equal(new[] { SpectrumDisplayPolicy.TraceFloorDb, -20f }, processor.Peak.ToArray());
        processor.Update(new[] { -10f, float.PositiveInfinity }, 2, 0.1, 5.0, 0.0);
        Assert.Equal(new[] { -10f, -20.5f }, processor.Peak.ToArray());
        Assert.Equal(new[] { SpectrumDisplayPolicy.TraceFloorDb, -20f }, processor.Average.ToArray());
        processor.Update(new[] { -10f, -10f }, 2, 0.1, 5.0, 1.0);
        Assert.Equal(new[] { -10f, -10f }, processor.Average.ToArray());
        Assert.Equal(processor.ForMode(SpectrumTraceMode.Live).ToArray(), processor.ForMode((SpectrumTraceMode)99).ToArray());
    }
}
