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

public sealed record ScheduledAction(string Time, ScheduledActionType Type, string Parameter);

public static class ScheduledActionPolicy
{
    public const int MaxActions = 32;

    public static string TypeLabel(ScheduledActionType type) => type switch
    {
        ScheduledActionType.StartReceiver => "Start receiver",
        ScheduledActionType.StopReceiver => "Stop receiver",
        ScheduledActionType.StartRecording => "Start recording",
        ScheduledActionType.StopRecording => "Stop recording",
        ScheduledActionType.TuneFrequency => "Tune frequency",
        _ => "Unknown",
    };

    public static bool TryValidate(
        string? timeText,
        ScheduledActionType type,
        string? parameter,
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

        action = new ScheduledAction(RecordSchedulePolicy.FormatTime(minutes), type, normalizedParameter);
        return true;
    }

    public static string FormatAction(ScheduledAction action) =>
        string.Join('|', action.Time, action.Type.ToString(), action.Parameter ?? string.Empty);

    public static string Serialize(IEnumerable<ScheduledAction>? actions)
    {
        if (actions == null) return string.Empty;
        var valid = new List<ScheduledAction>();
        foreach (var action in actions)
        {
            if (action == null) continue;
            if (!TryValidate(action.Time, action.Type, action.Parameter, out var normalized, out _)) continue;
            if (valid.Any(existing => existing.Time == normalized.Time && existing.Type == normalized.Type &&
                                      string.Equals(existing.Parameter, normalized.Parameter, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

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
            if (!TryValidate(fields[0], type, parameter, out var action, out _)) continue;
            if (actions.Any(existing => existing.Time == action.Time && existing.Type == action.Type &&
                                        string.Equals(existing.Parameter, action.Parameter, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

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

        return $"{action.Time} · {label}";
    }

    public static bool IsDue(ScheduledAction action, DateTime localTime)
    {
        if (!RecordSchedulePolicy.TryParseTime(action.Time, out var minutes)) return false;
        return localTime.Hour * 60 + localTime.Minute == minutes;
    }

    public static string DueKey(ScheduledAction action, DateTime localTime) =>
        $"{localTime:yyyyMMdd}|{action.Time}|{action.Type}|{action.Parameter}";
}
