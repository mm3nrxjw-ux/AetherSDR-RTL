using System.Globalization;
using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Settings;

public enum ScheduledActionType
{
    StartReceiver,
    StopReceiver,
    StartRecording,
    StopRecording,
    TuneFrequency,
}

public enum ScheduledDayMode
{
    EveryDay,
    Weekdays,
    Weekends,
}

public sealed record ScheduledAction(
    string Time,
    ScheduledActionType Type,
    string Parameter,
    bool Enabled = true,
    ScheduledDayMode DayMode = ScheduledDayMode.EveryDay,
    int CatchUpMinutes = ScheduledActionPolicy.DefaultCatchUpMinutes);

public static class ScheduledActionPolicy
{
    public const int MaxActions = 32;
    public const int DefaultCatchUpMinutes = 5;
    public const int MaxCatchUpMinutes = 60;

    public static string TypeLabel(ScheduledActionType type) => type switch
    {
        ScheduledActionType.StartReceiver => "Start receiver",
        ScheduledActionType.StopReceiver => "Stop receiver",
        ScheduledActionType.StartRecording => "Start recording",
        ScheduledActionType.StopRecording => "Stop recording",
        ScheduledActionType.TuneFrequency => "Tune frequency",
        _ => "Unknown",
    };

    public static string DayModeLabel(ScheduledDayMode mode) => mode switch
    {
        ScheduledDayMode.Weekdays => "Weekdays",
        ScheduledDayMode.Weekends => "Weekends",
        _ => "Every day",
    };

    public static bool TryValidate(
        string? timeText,
        ScheduledActionType type,
        string? parameter,
        out ScheduledAction action,
        out string error) =>
        TryValidate(timeText, type, parameter, enabled: true, ScheduledDayMode.EveryDay, DefaultCatchUpMinutes, out action, out error);

    public static bool TryValidate(
        string? timeText,
        ScheduledActionType type,
        string? parameter,
        bool enabled,
        ScheduledDayMode dayMode,
        int catchUpMinutes,
        out ScheduledAction action,
        out string error)
    {
        action = new ScheduledAction("00:00", ScheduledActionType.StartReceiver, string.Empty);
        error = string.Empty;
        if (!RecordSchedulePolicy.TryParseTime(timeText, out var minutes))
        {
            error = "Time must use 24-hour HH:mm, for example 07:30.";
            return false;
        }

        if (!Enum.IsDefined(typeof(ScheduledActionType), type))
        {
            error = "Choose a valid scheduled action.";
            return false;
        }

        if (!Enum.IsDefined(typeof(ScheduledDayMode), dayMode))
        {
            error = "Choose a valid day schedule.";
            return false;
        }

        var normalizedParameter = (parameter ?? string.Empty).Trim();
        if (type == ScheduledActionType.TuneFrequency)
        {
            if (!FrequencyParser.TryParseHz(normalizedParameter, out var hz))
            {
                error = "Frequency must be in MHz (for example 27.78125) or include kHz/Hz.";
                return false;
            }

            normalizedParameter = FrequencyParser.FormatMHz(hz);
        }
        else
        {
            normalizedParameter = string.Empty;
        }

        action = new ScheduledAction(
            RecordSchedulePolicy.FormatTime(minutes),
            type,
            normalizedParameter,
            enabled,
            dayMode,
            Math.Clamp(catchUpMinutes, 0, MaxCatchUpMinutes));
        return true;
    }

    public static string FormatAction(ScheduledAction action)
    {
        var baseText = string.Join('|', action.Time, action.Type.ToString(), action.Parameter ?? string.Empty);
        if (action.Enabled && action.DayMode == ScheduledDayMode.EveryDay && action.CatchUpMinutes == DefaultCatchUpMinutes)
        {
            return baseText;
        }

        return string.Join('|',
            baseText,
            action.Enabled ? "1" : "0",
            action.DayMode.ToString(),
            Math.Clamp(action.CatchUpMinutes, 0, MaxCatchUpMinutes).ToString(CultureInfo.InvariantCulture));
    }

    public static string Serialize(IEnumerable<ScheduledAction>? actions)
    {
        if (actions == null) return string.Empty;
        var valid = new List<ScheduledAction>();
        foreach (var action in actions)
        {
            if (action == null) continue;
            if (!TryValidate(action.Time, action.Type, action.Parameter, action.Enabled, action.DayMode, action.CatchUpMinutes, out var normalized, out _)) continue;
            if (valid.Any(existing => IsSameAction(existing, normalized))) continue;
            valid.Add(normalized);
            if (valid.Count >= MaxActions) break;
        }

        return string.Join(';', valid.Select(FormatAction));
    }

    public static List<ScheduledAction> Parse(string? text)
    {
        var actions = new List<ScheduledAction>();
        if (string.IsNullOrWhiteSpace(text)) return actions;
        foreach (var part in text.Split(new[] { ';', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var fields = part.Split('|');
            if (fields.Length < 2) continue;
            if (!Enum.TryParse<ScheduledActionType>(fields[1].Trim(), ignoreCase: true, out var type)) continue;
            if (!Enum.IsDefined(typeof(ScheduledActionType), type)) continue;
            var parameter = fields.Length >= 3 ? fields[2] : string.Empty;
            var enabled = true;
            if (fields.Length >= 4 && !string.IsNullOrWhiteSpace(fields[3]))
            {
                var rawEnabled = fields[3].Trim();
                enabled = rawEnabled != "0" && !rawEnabled.Equals("false", StringComparison.OrdinalIgnoreCase);
            }

            var dayMode = ScheduledDayMode.EveryDay;
            if (fields.Length >= 5 && Enum.TryParse<ScheduledDayMode>(fields[4].Trim(), ignoreCase: true, out var parsedDayMode) &&
                Enum.IsDefined(typeof(ScheduledDayMode), parsedDayMode))
            {
                dayMode = parsedDayMode;
            }

            var catchUp = DefaultCatchUpMinutes;
            if (fields.Length >= 6 && int.TryParse(fields[5].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedCatchUp))
            {
                catchUp = Math.Clamp(parsedCatchUp, 0, MaxCatchUpMinutes);
            }

            if (!TryValidate(fields[0], type, parameter, enabled, dayMode, catchUp, out var action, out _)) continue;
            if (actions.Any(existing => IsSameAction(existing, action))) continue;
            actions.Add(action);
            if (actions.Count >= MaxActions) break;
        }

        return actions;
    }

    public static string FormatDescription(ScheduledAction action)
    {
        var label = TypeLabel(action.Type);
        if (action.Type == ScheduledActionType.TuneFrequency)
        {
            if (FrequencyParser.TryParseHz(action.Parameter, out var hz))
            {
                label = string.Create(CultureInfo.InvariantCulture, $"Tune to {hz / 1e6:F6} MHz");
            }
        }

        var description = $"{action.Time} · {label}";
        if (action.DayMode != ScheduledDayMode.EveryDay) description += $" · {DayModeLabel(action.DayMode)}";
        if (!action.Enabled) description += " · Disabled";
        return description;
    }

    public static bool IsDayAllowed(ScheduledAction action, DateTime localTime)
    {
        if (!Enum.IsDefined(typeof(ScheduledDayMode), action.DayMode)) return false;
        return action.DayMode switch
        {
            ScheduledDayMode.Weekdays => localTime.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday),
            ScheduledDayMode.Weekends => localTime.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday,
            _ => true,
        };
    }

    public static bool IsDue(ScheduledAction action, DateTime localTime)
    {
        if (!action.Enabled || !IsDayAllowed(action, localTime)) return false;
        if (!RecordSchedulePolicy.TryParseTime(action.Time, out var minutes)) return false;
        return localTime.Hour * 60 + localTime.Minute == minutes;
    }

    public static bool TryGetDueOccurrence(ScheduledAction action, DateTime localTime, out DateTime occurrence)
    {
        occurrence = default;
        if (!action.Enabled) return false;
        if (!RecordSchedulePolicy.TryParseTime(action.Time, out var minutes)) return false;
        var catchUp = Math.Clamp(action.CatchUpMinutes, 0, MaxCatchUpMinutes);
        var window = TimeSpan.FromMinutes(catchUp + 1);
        for (var dayOffset = 0; dayOffset <= 1; dayOffset++)
        {
            var candidateDate = localTime.Date.AddDays(-dayOffset);
            if (!IsDayAllowed(action, candidateDate)) continue;
            var candidate = candidateDate.AddMinutes(minutes);
            if (localTime < candidate) continue;
            if (localTime - candidate >= window) continue;
            occurrence = candidate;
            return true;
        }

        return false;
    }

    public static DateTime? NextOccurrence(ScheduledAction action, DateTime localTime)
    {
        if (!action.Enabled || !RecordSchedulePolicy.TryParseTime(action.Time, out var minutes)) return null;
        for (var dayOffset = 0; dayOffset <= 8; dayOffset++)
        {
            var candidateDate = localTime.Date.AddDays(dayOffset);
            if (!IsDayAllowed(action, candidateDate)) continue;
            var candidate = candidateDate.AddMinutes(minutes);
            if (candidate > localTime) return candidate;
        }

        return null;
    }

    public static string DueKey(ScheduledAction action, DateTime localTime) =>
        $"{localTime:yyyyMMdd}|{action.Time}|{action.Type}|{action.Parameter}";

    private static bool IsSameAction(ScheduledAction left, ScheduledAction right) =>
        left.Time == right.Time && left.Type == right.Type && left.DayMode == right.DayMode &&
        string.Equals(left.Parameter, right.Parameter, StringComparison.OrdinalIgnoreCase);
}
