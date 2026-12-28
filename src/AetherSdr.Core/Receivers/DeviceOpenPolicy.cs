namespace AetherSdr.Core.Receivers;

public static class DeviceOpenPolicy
{
    public const int MinRetries = 0;
    public const int MaxRetries = 10;
    public const int DefaultRetries = 3;
    public const int MinTimeoutMs = 500;
    public const int MaxTimeoutMs = 10_000;
    public const int DefaultTimeoutMs = 2_000;
    public const int RetryDelayMs = 250;

    public static int NormalizeRetries(int retries) => Math.Clamp(retries, MinRetries, MaxRetries);

    public static int NormalizeTimeoutMs(int timeoutMs) => Math.Clamp(timeoutMs, MinTimeoutMs, MaxTimeoutMs);

    public static bool ShouldRetry(int attempts, int retries, long elapsedMs, int timeoutMs) =>
        attempts <= NormalizeRetries(retries) && elapsedMs < NormalizeTimeoutMs(timeoutMs);

    public static int GetRetryDelayMs(long elapsedMs, int timeoutMs)
    {
        var remaining = NormalizeTimeoutMs(timeoutMs) - elapsedMs;
        if (remaining <= 0) return 0;
        return (int)Math.Min(RetryDelayMs, remaining);
    }
}
