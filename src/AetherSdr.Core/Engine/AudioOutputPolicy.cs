using System.Globalization;

namespace AetherSdr.Core.Engine;

public static class AudioOutputPolicy
{
    public const int SharedLatencyMs = 100;
    public const int SharedBufferMs = 250;
    public const int ExclusiveLatencyMs = 40;
    public const int ExclusiveBufferMs = 120;
    public const int MinLatencyMs = 10;
    public const int MaxLatencyMs = 500;
    public const int MinJitterBufferMs = 50;
    public const int MaxJitterBufferMs = 2000;
    public const int DefaultSampleRateHz = 48_000;

    public static readonly int[] SupportedSampleRates = { 44_100, 48_000, 96_000 };

    public static bool IsValidSampleRate(int sampleRate) =>
        sampleRate is 44_100 or 48_000 or 96_000;

    public static int NormalizeSampleRate(int sampleRate) =>
        IsValidSampleRate(sampleRate) ? sampleRate : DefaultSampleRateHz;

    public static int NormalizeLatencyMs(int latencyMs) =>
        Math.Clamp(latencyMs, MinLatencyMs, MaxLatencyMs);

    public static int NormalizeJitterBufferMs(int jitterBufferMs) =>
        Math.Clamp(jitterBufferMs, MinJitterBufferMs, MaxJitterBufferMs);

    public static bool TryParseLatencyMs(string? text, out int value, out string error)
    {
        value = 0;
        error = string.Empty;
        if (!int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            error = "WASAPI latency must be a whole number of milliseconds from 10 to 500.";
            return false;
        }

        if (parsed < MinLatencyMs || parsed > MaxLatencyMs)
        {
            error = "WASAPI latency must be between 10 and 500 ms.";
            return false;
        }

        value = parsed;
        return true;
    }

    public static bool TryParseJitterBufferMs(string? text, out int value, out string error)
    {
        value = 0;
        error = string.Empty;
        if (!int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            error = "Jitter buffer must be a whole number of milliseconds from 50 to 2000.";
            return false;
        }

        if (parsed < MinJitterBufferMs || parsed > MaxJitterBufferMs)
        {
            error = "Jitter buffer must be between 50 and 2000 ms.";
            return false;
        }

        value = parsed;
        return true;
    }

    public static string FormatSummary(bool exclusive, int latencyMs, int jitterMs, int sampleRate)
    {
        var rate = NormalizeSampleRate(sampleRate);
        var share = exclusive ? "Exclusive" : "Shared";
        return string.Create(CultureInfo.InvariantCulture,
            $"{share} mode · {rate / 1000.0:0.#} kHz · {NormalizeLatencyMs(latencyMs)} ms WASAPI latency · {NormalizeJitterBufferMs(jitterMs)} ms jitter buffer");
    }

    public static string FormatSampleRateHint(int sampleRate)
    {
        var rate = NormalizeSampleRate(sampleRate);
        return rate == DefaultSampleRateHz
            ? "Output 48 kHz · DSP rate (no resampling)"
            : string.Create(CultureInfo.InvariantCulture, $"Output {rate / 1000.0:0.#} kHz · resampled from 48 kHz DSP");
    }

    public static string FormatExclusiveStatus(
        bool requested,
        bool running,
        bool active,
        bool fallback,
        bool available,
        string? error,
        string? fallbackReason)
    {
        if (!running)
        {
            return requested
                ? "Exclusive mode requested · start the receiver to apply."
                : "Shared mode.";
        }

        if (!available)
        {
            return string.IsNullOrWhiteSpace(error) ? "Audio output unavailable." : $"Audio output unavailable: {error}";
        }

        if (requested && active)
        {
            return "Exclusive mode active · lower latency output.";
        }

        if (requested && fallback)
        {
            var reason = fallbackReason?.Trim().TrimEnd('.');
            return string.IsNullOrWhiteSpace(reason)
                ? "Exclusive mode unavailable · using shared output."
                : $"Exclusive mode unavailable · using shared output ({reason}).";
        }

        return "Shared mode.";
    }

    public static bool IsError(bool requested, bool running, bool fallback, bool available) =>
        running && (!available || (requested && fallback));
}
