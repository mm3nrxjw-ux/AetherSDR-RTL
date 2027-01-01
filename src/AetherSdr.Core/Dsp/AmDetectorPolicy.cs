namespace AetherSdr.Core.Dsp;

public enum AmDetectorMode
{
    Envelope,
    SynchronousBoth,
    SynchronousUpper,
    SynchronousLower,
}

public static class AmDetectorPolicy
{
    public static string Label(AmDetectorMode mode) => mode switch
    {
        AmDetectorMode.SynchronousBoth => "Synchronous (both sidebands)",
        AmDetectorMode.SynchronousUpper => "Synchronous upper sideband",
        AmDetectorMode.SynchronousLower => "Synchronous lower sideband",
        _ => "Envelope",
    };

    public static string FormatSummary(AmDetectorMode mode) => Label(mode);
}
