using AetherSdr.Core.Dsp;

namespace AetherSdr.App.Models;

public sealed record BandPreset(
    string Name,
    string RangeLabel,
    double StartHz,
    double EndHz,
    double DefaultHz,
    double StepHz,
    DemodMode Mode,
    double BandwidthHz);

public static class BandPresets
{
    public static readonly IReadOnlyList<BandPreset> All = new[]
    {
        new BandPreset("FM Broadcast", "87.5 – 108 MHz", 87_500_000, 108_000_000, 99_500_000, 100_000, DemodMode.WFM, 200_000),
        new BandPreset("Airband", "118 – 137 MHz", 118_000_000, 137_000_000, 121_500_000, 25_000, DemodMode.AM, 10_000),
        new BandPreset("Weather", "162.4 – 162.55 MHz", 162_400_000, 162_550_000, 162_550_000, 25_000, DemodMode.NFM, 12_500),
        new BandPreset("Marine VHF", "156 – 162 MHz", 156_000_000, 162_000_000, 156_800_000, 25_000, DemodMode.NFM, 12_500),
        new BandPreset("2m Ham", "144 – 148 MHz", 144_000_000, 148_000_000, 145_500_000, 12_500, DemodMode.NFM, 12_500),
        new BandPreset("70cm Ham", "430 – 440 MHz", 430_000_000, 440_000_000, 433_920_000, 25_000, DemodMode.NFM, 12_500),
        new BandPreset("PMR446", "446.0 – 446.2 MHz", 446_000_000, 446_200_000, 446_006_250, 12_500, DemodMode.NFM, 12_500),
        new BandPreset("ISM 433", "433.05 – 434.79 MHz", 433_050_000, 434_790_000, 433_920_000, 25_000, DemodMode.AM, 10_000),
        new BandPreset("10m Ham", "28.000 – 29.700 MHz", 28_000_000, 29_700_000, 28_400_000, 5_000, DemodMode.USB, 2_400),
        new BandPreset("12m Ham", "24.890 – 24.990 MHz", 24_890_000, 24_990_000, 24_940_000, 5_000, DemodMode.USB, 2_400),
        new BandPreset("11m CB", "25.000 – 28.000 MHz", 25_000_000, 28_000_000, 27_185_000, 10_000, DemodMode.AM, 10_000),
    };
}
