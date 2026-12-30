namespace AetherSdr.Core.Engine;

public static class ScanResumePolicy
{
    public const int MinResumeDelayMs = 0;
    public const int MaxResumeDelayMs = 10_000;
    public const int DefaultResumeDelayMs = 1500;

    public static int Normalize(int delayMs) => Math.Clamp(delayMs, MinResumeDelayMs, MaxResumeDelayMs);
}
