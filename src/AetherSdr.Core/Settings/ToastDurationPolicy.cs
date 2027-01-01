namespace AetherSdr.Core.Settings;

public static class ToastDurationPolicy
{
    public const int DefaultMs = 3000;
    public const int MinMs = 1000;
    public const int MaxMs = 15000;

    public static int Normalize(int milliseconds) => Math.Clamp(milliseconds, MinMs, MaxMs);

    public static string FormatSummary(int milliseconds) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Normalize(milliseconds) / 1000.0:0.#} s");
}
