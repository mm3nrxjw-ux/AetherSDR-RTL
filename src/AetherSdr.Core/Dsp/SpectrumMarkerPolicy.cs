using System.Globalization;

namespace AetherSdr.Core.Dsp;

public readonly record struct BandwidthEdges(double LowHz, double HighHz);

public static class SpectrumMarkerPolicy
{
    public static string FormatFrequency(double frequencyHz) =>
        string.Create(CultureInfo.InvariantCulture, $"{frequencyHz / 1e6:F6} MHz");

    public static string FormatDelta(double frequencyAHz, double frequencyBHz)
    {
        var delta = frequencyBHz - frequencyAHz;
        var sign = delta >= 0 ? "+" : "−";
        var magnitude = Math.Abs(delta);
        if (magnitude >= 1_000_000.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Δ {sign}{magnitude / 1e6:F6} MHz");
        }

        if (magnitude >= 1_000.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Δ {sign}{magnitude / 1e3:F3} kHz");
        }

        return string.Create(CultureInfo.InvariantCulture, $"Δ {sign}{magnitude:F1} Hz");
    }

    public static string FormatBandwidth(double bandwidthHz) =>
        string.Create(CultureInfo.InvariantCulture, $"{bandwidthHz / 1000.0:F3} kHz");

    public static BandwidthEdges BandwidthEdges(double centerHz, double bandwidthHz)
    {
        var half = Math.Max(0.0, bandwidthHz) / 2.0;
        return new BandwidthEdges(centerHz - half, centerHz + half);
    }

    public static string FormatBandwidthMarker(double centerHz, double bandwidthHz)
    {
        var edges = BandwidthEdges(centerHz, bandwidthHz);
        return string.Create(CultureInfo.InvariantCulture,
            $"BW {FormatBandwidth(bandwidthHz)} · {FormatFrequency(edges.LowHz)} – {FormatFrequency(edges.HighHz)}");
    }

    public static string FormatMarkerSummary(double? markerAHz, double? markerBHz)
    {
        if (!markerAHz.HasValue && !markerBHz.HasValue) return "Markers: none";
        if (markerAHz.HasValue && markerBHz.HasValue)
        {
            return $"A {FormatFrequency(markerAHz.Value)} · B {FormatFrequency(markerBHz.Value)} · {FormatDelta(markerAHz.Value, markerBHz.Value)}";
        }

        return markerAHz.HasValue
            ? $"A {FormatFrequency(markerAHz.Value)}"
            : $"B {FormatFrequency(markerBHz.Value)}";
    }
}
