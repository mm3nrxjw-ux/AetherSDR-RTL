using System.Globalization;

namespace AetherSdr.Core.Engine;

public enum RecordScheduleAction
{
    None,
    Start,
    Stop,
}

public static class RecordSchedulePolicy
{
    public const string DefaultStartText = "20:00";
    public const string DefaultStopText = "21:00";
    public const int DefaultStartMinutes = 20 * 60;
    public const int DefaultStopMinutes = 21 * 60;

    public static bool TryParseTime(string? text, out int minutes)
    {
        minutes = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var parts = text.Trim().Split(':');
        if (parts.Length != 2) return false;
        if (parts[0].Length < 1 || parts[0].Length > 2 || parts[1].Length != 2) return false;
        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var hour) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minute))
        {
            return false;
        }

        if (hour < 0 || hour > 23 || minute < 0 || minute > 59) return false;
        minutes = hour * 60 + minute;
        return true;
    }

    public static string FormatTime(int minutes)
    {
        var normalized = Math.Clamp(minutes, 0, 1439);
        return string.Create(CultureInfo.InvariantCulture, $"{normalized / 60:00}:{normalized % 60:00}");
    }

    public static bool TryValidateTimes(string? startText, string? stopText, out int startMinutes, out int stopMinutes, out string error)
    {
        startMinutes = 0;
        stopMinutes = 0;
        error = string.Empty;
        if (!TryParseTime(startText, out startMinutes))
        {
            error = "Start time must use 24-hour HH:mm, for example 20:00.";
            return false;
        }

        if (!TryParseTime(stopText, out stopMinutes))
        {
            error = "Stop time must use 24-hour HH:mm, for example 21:00.";
            return false;
        }

        if (startMinutes == stopMinutes)
        {
            error = "Start and stop times must be different.";
            return false;
        }

        return true;
    }

    public static bool NormalizeTimes(string? startText, string? stopText, out int startMinutes, out int stopMinutes)
    {
        if (TryValidateTimes(startText, stopText, out startMinutes, out stopMinutes, out _)) return true;
        startMinutes = DefaultStartMinutes;
        stopMinutes = DefaultStopMinutes;
        return false;
    }

    public static bool IsInWindow(int startMinutes, int stopMinutes, DateTime localTime)
    {
        if (startMinutes == stopMinutes) return false;
        var now = localTime.Hour * 60 + localTime.Minute;
        if (startMinutes < stopMinutes) return now >= startMinutes && now < stopMinutes;
        return now >= startMinutes || now < stopMinutes;
    }

    public static DateTime NextStart(int startMinutes, DateTime localTime)
    {
        var todayStart = localTime.Date.AddMinutes(Math.Clamp(startMinutes, 0, 1439));
        return localTime < todayStart ? todayStart : todayStart.AddDays(1);
    }

    public static RecordScheduleAction NextAction(
        bool enabled,
        bool wasInWindow,
        bool scheduledActive,
        bool recording,
        int startMinutes,
        int stopMinutes,
        DateTime localTime)
    {
        if (!enabled) return scheduledActive ? RecordScheduleAction.Stop : RecordScheduleAction.None;
        var inWindow = IsInWindow(startMinutes, stopMinutes, localTime);
        if (inWindow && !wasInWindow) return recording ? RecordScheduleAction.None : RecordScheduleAction.Start;
        if (!inWindow && (wasInWindow || scheduledActive)) return scheduledActive ? RecordScheduleAction.Stop : RecordScheduleAction.None;
        return RecordScheduleAction.None;
    }

    public static string FormatHint(
        bool enabled,
        int startMinutes,
        int stopMinutes,
        bool scheduledActive,
        bool inWindow,
        bool recording,
        DateTime localTime)
    {
        if (!enabled) return "Schedule off · enter start and stop times in 24-hour HH:mm.";
        var startText = FormatTime(startMinutes);
        var stopText = FormatTime(stopMinutes);
        if (inWindow && scheduledActive) return $"Scheduled recording active · stops at {stopText}.";
        if (inWindow && recording) return $"Schedule active · manual recording in progress · stops at {stopText}.";
        if (inWindow) return $"Schedule active · recording not active · stops at {stopText}.";
        var next = NextStart(startMinutes, localTime);
        var day = next.Date == localTime.Date ? "today" : "tomorrow";
        return $"Daily recording {startText}-{stopText} · next start {day} {startText}.";
    }
}
