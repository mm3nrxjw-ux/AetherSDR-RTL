namespace AetherSdr.Core.Receivers;

public enum TunerFilterBandwidthMode
{
    Auto,
    Narrow,
    Medium,
    Wide,
}

public static class TunerFilterBandwidthPolicy
{
    public const uint AutoHz = 0;
    public const uint NarrowHz = 2_000_000;
    public const uint MediumHz = 4_000_000;
    public const uint WideHz = 8_000_000;

    public const int TunerTypeE4000 = 1;
    public const int TunerTypeR820T = 5;
    public const int TunerTypeR828D = 6;

    public static bool SupportsTunerFilterBandwidth(int tunerType) =>
        tunerType is TunerTypeE4000 or TunerTypeR820T or TunerTypeR828D;

    public static TunerFilterBandwidthMode Normalize(TunerFilterBandwidthMode mode) =>
        Enum.IsDefined(mode) ? mode : TunerFilterBandwidthMode.Auto;

    public static uint ResolveHz(TunerFilterBandwidthMode mode) => Normalize(mode) switch
    {
        TunerFilterBandwidthMode.Narrow => NarrowHz,
        TunerFilterBandwidthMode.Medium => MediumHz,
        TunerFilterBandwidthMode.Wide => WideHz,
        _ => AutoHz,
    };

    public static string Label(TunerFilterBandwidthMode mode) => Normalize(mode) switch
    {
        TunerFilterBandwidthMode.Narrow => "Narrow (2 MHz)",
        TunerFilterBandwidthMode.Medium => "Medium (4 MHz)",
        TunerFilterBandwidthMode.Wide => "Wide (8 MHz)",
        _ => "Auto (sample rate)",
    };

    public static string FormatHz(uint hz)
    {
        if (hz == 0) return "Auto (sample rate)";
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{hz / 1_000_000.0:0.0} MHz");
    }
}
