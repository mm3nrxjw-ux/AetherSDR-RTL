namespace AetherSdr.Core.Engine;

public static class StreamWatchdogPolicy
{
    public const bool DefaultEnabled = true;
    public const int DefaultStallSeconds = 5;
    public const int MinStallSeconds = 2;
    public const int MaxStallSeconds = 60;

    public static int NormalizeStallSeconds(int seconds) =>
        Math.Clamp(seconds, MinStallSeconds, MaxStallSeconds);

    public static double GetAgeSeconds(long lastTickMs, long nowMs)
    {
        if (lastTickMs <= 0) return 0;
        return Math.Max(0.0, (nowMs - lastTickMs) / 1000.0);
    }

    public static bool IsStalled(long lastDataTickMs, long lastDspTickMs, long nowMs, double thresholdSeconds)
    {
        if (thresholdSeconds <= 0 || !double.IsFinite(thresholdSeconds)) return false;
        if (lastDataTickMs <= 0 || lastDspTickMs <= 0) return false;
        var dataAge = GetAgeSeconds(lastDataTickMs, nowMs);
        var dspAge = GetAgeSeconds(lastDspTickMs, nowMs);
        return dataAge >= thresholdSeconds || dspAge >= thresholdSeconds;
    }

    public static bool IsRestartCooldownActive(long lastRestartTickMs, long nowMs, double thresholdSeconds)
    {
        if (lastRestartTickMs <= 0) return false;
        var cooldown = Math.Max(thresholdSeconds, 5.0);
        return GetAgeSeconds(lastRestartTickMs, nowMs) < cooldown;
    }

    public static bool ShouldRestart(
        bool enabled,
        bool running,
        bool playback,
        long lastRestartTickMs,
        long nowMs,
        long lastDataTickMs,
        long lastDspTickMs,
        double thresholdSeconds)
    {
        if (!enabled || !running || playback) return false;
        if (IsRestartCooldownActive(lastRestartTickMs, nowMs, thresholdSeconds)) return false;
        return IsStalled(lastDataTickMs, lastDspTickMs, nowMs, thresholdSeconds);
    }

    public static string FormatSummary(bool enabled, int stallSeconds, int restartCount)
    {
        var restarts = restartCount == 1 ? "1 restart" : $"{restartCount} restarts";
        return enabled
            ? $"Watchdog: on · restart after {NormalizeStallSeconds(stallSeconds)} s stall · {restarts}"
            : $"Watchdog: off · {restarts}";
    }
}
