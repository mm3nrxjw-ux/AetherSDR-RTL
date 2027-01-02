using System.Globalization;

namespace AetherSdr.Core.Settings;

public enum ShortcutAction
{
    StepUp,
    StepDown,
    StepPageUp,
    StepPageDown,
    ToggleRecord,
    ToggleMute,
    ZoomIn,
    ZoomOut,
    ResetZoom,
    RefreshDevices,
    ToggleFullScreen,
    ToggleMiniMode,
    ToggleAlwaysOnTop,
    MinimizeToTray,
    ShowAbout,
    ShowProfiles,
    ShowScheduledActions,
    ScanTones,
    CycleSquelchMode,
    SetMarkerA,
    SetMarkerB,
    ClearMarkers,
}

public sealed record ShortcutDefinition(
    ShortcutAction Action,
    string Key,
    string Label,
    string DefaultShortcut);

public static class KeyboardShortcuts
{
    public static IReadOnlyList<ShortcutDefinition> All { get; } = new[]
    {
        new ShortcutDefinition(ShortcutAction.StepUp, "StepUp", "Step frequency up", "Up"),
        new ShortcutDefinition(ShortcutAction.StepDown, "StepDown", "Step frequency down", "Down"),
        new ShortcutDefinition(ShortcutAction.StepPageUp, "StepPageUp", "Step frequency up 10x", "PageUp"),
        new ShortcutDefinition(ShortcutAction.StepPageDown, "StepPageDown", "Step frequency down 10x", "PageDown"),
        new ShortcutDefinition(ShortcutAction.ToggleRecord, "ToggleRecord", "Start / stop recording", "Ctrl+R"),
        new ShortcutDefinition(ShortcutAction.ToggleMute, "ToggleMute", "Mute / unmute audio", "Ctrl+M"),
        new ShortcutDefinition(ShortcutAction.ZoomIn, "ZoomIn", "Zoom in", "Ctrl++"),
        new ShortcutDefinition(ShortcutAction.ZoomOut, "ZoomOut", "Zoom out", "Ctrl+-"),
        new ShortcutDefinition(ShortcutAction.ResetZoom, "ResetZoom", "Reset zoom", "Ctrl+0"),
        new ShortcutDefinition(ShortcutAction.RefreshDevices, "RefreshDevices", "Refresh device list", "F5"),
        new ShortcutDefinition(ShortcutAction.ToggleFullScreen, "ToggleFullScreen", "Toggle full screen", "F11"),
        new ShortcutDefinition(ShortcutAction.ToggleMiniMode, "ToggleMiniMode", "Toggle mini mode", "Ctrl+Shift+M"),
        new ShortcutDefinition(ShortcutAction.ToggleAlwaysOnTop, "ToggleAlwaysOnTop", "Toggle always on top", "Ctrl+Shift+T"),
        new ShortcutDefinition(ShortcutAction.MinimizeToTray, "MinimizeToTray", "Minimize to tray", "Ctrl+Shift+W"),
        new ShortcutDefinition(ShortcutAction.ShowAbout, "ShowAbout", "Open About window", "Ctrl+F1"),
        new ShortcutDefinition(ShortcutAction.ShowProfiles, "ShowProfiles", "Open device profiles", "Ctrl+P"),
        new ShortcutDefinition(ShortcutAction.ShowScheduledActions, "ShowScheduledActions", "Open scheduled actions", "Ctrl+Shift+A"),
        new ShortcutDefinition(ShortcutAction.ScanTones, "ScanTones", "Start / stop tone scan", "Ctrl+T"),
        new ShortcutDefinition(ShortcutAction.CycleSquelchMode, "CycleSquelchMode", "Cycle squelch mode", "Ctrl+Q"),
        new ShortcutDefinition(ShortcutAction.SetMarkerA, "SetMarkerA", "Set marker A at VFO", "Ctrl+Shift+1"),
        new ShortcutDefinition(ShortcutAction.SetMarkerB, "SetMarkerB", "Set marker B at VFO", "Ctrl+Shift+2"),
        new ShortcutDefinition(ShortcutAction.ClearMarkers, "ClearMarkers", "Clear spectrum markers", "Ctrl+Shift+3"),
    };

    private static readonly Dictionary<ShortcutAction, ShortcutDefinition> ByAction =
        All.ToDictionary(definition => definition.Action);

    public static ShortcutDefinition Get(ShortcutAction action) => ByAction[action];

    public static Dictionary<ShortcutAction, string> Defaults() =>
        All.ToDictionary(definition => definition.Action, definition => definition.DefaultShortcut);

    public static bool TryNormalize(string? input, out string canonical)
    {
        canonical = string.Empty;
        if (string.IsNullOrWhiteSpace(input)) return false;

        var text = input.Trim();
        string keyToken;
        string modifiersPart;
        if (text == "+")
        {
            keyToken = "+";
            modifiersPart = string.Empty;
        }
        else if (text.EndsWith("++", StringComparison.Ordinal))
        {
            keyToken = "+";
            modifiersPart = text[..^2].TrimEnd('+');
        }
        else
        {
            var separator = text.LastIndexOf('+');
            if (separator < 0)
            {
                keyToken = text;
                modifiersPart = string.Empty;
            }
            else
            {
                keyToken = text[(separator + 1)..].Trim();
                modifiersPart = text[..separator];
            }
        }

        if (keyToken.Length == 0) return false;

        var ctrl = false;
        var alt = false;
        var shift = false;
        if (modifiersPart.Length > 0)
        {
            foreach (var rawModifier in modifiersPart.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                switch (rawModifier.ToLowerInvariant())
                {
                    case "ctrl":
                    case "control":
                    case "ctl":
                        ctrl = true;
                        break;
                    case "alt":
                        alt = true;
                        break;
                    case "shift":
                        shift = true;
                        break;
                    case "win":
                    case "windows":
                    case "meta":
                    case "super":
                        return false;
                    default:
                        return false;
                }
            }
        }

        var key = NormalizeKey(keyToken);
        if (key == null) return false;
        if (alt && key == "F4") return false;

        var parts = new List<string>(4);
        if (ctrl) parts.Add("Ctrl");
        if (alt) parts.Add("Alt");
        if (shift) parts.Add("Shift");
        parts.Add(key);
        canonical = string.Join("+", parts);
        return true;
    }

    public static Dictionary<ShortcutAction, string> Normalize(IReadOnlyDictionary<ShortcutAction, string?> stored)
    {
        var result = new Dictionary<ShortcutAction, string>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var definition in All)
        {
            var candidate = string.Empty;
            if (stored.TryGetValue(definition.Action, out var raw) &&
                TryNormalize(raw, out var normalized) &&
                !used.Contains(normalized))
            {
                candidate = normalized;
            }
            else if (TryNormalize(definition.DefaultShortcut, out var defaultNormalized) &&
                     !used.Contains(defaultNormalized))
            {
                candidate = defaultNormalized;
            }

            result[definition.Action] = candidate;
            if (candidate.Length > 0) used.Add(candidate);
        }

        return result;
    }

    public static ShortcutDefinition? FindConflict(
        IReadOnlyDictionary<ShortcutAction, string> shortcuts,
        ShortcutAction action,
        string shortcut)
    {
        if (!TryNormalize(shortcut, out var canonical)) return null;
        foreach (var definition in All)
        {
            if (definition.Action == action) continue;
            if (shortcuts.TryGetValue(definition.Action, out var existing) &&
                string.Equals(existing, canonical, StringComparison.OrdinalIgnoreCase))
            {
                return definition;
            }
        }

        return null;
    }

    public static bool IsSafeWhileEditing(string? shortcut)
    {
        if (!TryNormalize(shortcut, out var canonical)) return false;
        if (canonical.StartsWith("Ctrl+", StringComparison.Ordinal) ||
            canonical.StartsWith("Alt+", StringComparison.Ordinal) ||
            canonical.StartsWith("Shift+", StringComparison.Ordinal))
        {
            return true;
        }

        return canonical.Length >= 2 &&
               canonical[0] == 'F' &&
               int.TryParse(canonical[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var functionKey) &&
               functionKey is >= 1 and <= 24;
    }

    public static Dictionary<ShortcutAction, string> Read(AppSettings settings)
    {
        var stored = new Dictionary<ShortcutAction, string?>
        {
            [ShortcutAction.StepUp] = settings.ShortcutStepUp,
            [ShortcutAction.StepDown] = settings.ShortcutStepDown,
            [ShortcutAction.StepPageUp] = settings.ShortcutStepPageUp,
            [ShortcutAction.StepPageDown] = settings.ShortcutStepPageDown,
            [ShortcutAction.ToggleRecord] = settings.ShortcutToggleRecord,
            [ShortcutAction.ToggleMute] = settings.ShortcutToggleMute,
            [ShortcutAction.ZoomIn] = settings.ShortcutZoomIn,
            [ShortcutAction.ZoomOut] = settings.ShortcutZoomOut,
            [ShortcutAction.ResetZoom] = settings.ShortcutResetZoom,
            [ShortcutAction.RefreshDevices] = settings.ShortcutRefreshDevices,
            [ShortcutAction.ToggleFullScreen] = settings.ShortcutToggleFullScreen,
            [ShortcutAction.ToggleMiniMode] = settings.ShortcutToggleMiniMode,
            [ShortcutAction.ToggleAlwaysOnTop] = settings.ShortcutToggleAlwaysOnTop,
            [ShortcutAction.MinimizeToTray] = settings.ShortcutMinimizeToTray,
            [ShortcutAction.ShowAbout] = settings.ShortcutShowAbout,
            [ShortcutAction.ShowProfiles] = settings.ShortcutShowProfiles,
            [ShortcutAction.ShowScheduledActions] = settings.ShortcutShowScheduledActions,
            [ShortcutAction.ScanTones] = settings.ShortcutScanTones,
            [ShortcutAction.CycleSquelchMode] = settings.ShortcutCycleSquelchMode,
            [ShortcutAction.SetMarkerA] = settings.ShortcutSetMarkerA,
            [ShortcutAction.SetMarkerB] = settings.ShortcutSetMarkerB,
            [ShortcutAction.ClearMarkers] = settings.ShortcutClearMarkers,
        };
        return Normalize(stored);
    }

    public static void Write(AppSettings settings, IReadOnlyDictionary<ShortcutAction, string> shortcuts)
    {
        var normalized = Normalize(shortcuts.ToDictionary(pair => pair.Key, pair => (string?)pair.Value));
        settings.ShortcutStepUp = normalized[ShortcutAction.StepUp];
        settings.ShortcutStepDown = normalized[ShortcutAction.StepDown];
        settings.ShortcutStepPageUp = normalized[ShortcutAction.StepPageUp];
        settings.ShortcutStepPageDown = normalized[ShortcutAction.StepPageDown];
        settings.ShortcutToggleRecord = normalized[ShortcutAction.ToggleRecord];
        settings.ShortcutToggleMute = normalized[ShortcutAction.ToggleMute];
        settings.ShortcutZoomIn = normalized[ShortcutAction.ZoomIn];
        settings.ShortcutZoomOut = normalized[ShortcutAction.ZoomOut];
        settings.ShortcutResetZoom = normalized[ShortcutAction.ResetZoom];
        settings.ShortcutRefreshDevices = normalized[ShortcutAction.RefreshDevices];
        settings.ShortcutToggleFullScreen = normalized[ShortcutAction.ToggleFullScreen];
        settings.ShortcutToggleMiniMode = normalized[ShortcutAction.ToggleMiniMode];
        settings.ShortcutToggleAlwaysOnTop = normalized[ShortcutAction.ToggleAlwaysOnTop];
        settings.ShortcutMinimizeToTray = normalized[ShortcutAction.MinimizeToTray];
        settings.ShortcutShowAbout = normalized[ShortcutAction.ShowAbout];
        settings.ShortcutShowProfiles = normalized[ShortcutAction.ShowProfiles];
        settings.ShortcutShowScheduledActions = normalized[ShortcutAction.ShowScheduledActions];
        settings.ShortcutScanTones = normalized[ShortcutAction.ScanTones];
        settings.ShortcutCycleSquelchMode = normalized[ShortcutAction.CycleSquelchMode];
        settings.ShortcutSetMarkerA = normalized[ShortcutAction.SetMarkerA];
        settings.ShortcutSetMarkerB = normalized[ShortcutAction.SetMarkerB];
        settings.ShortcutClearMarkers = normalized[ShortcutAction.ClearMarkers];
    }

    private static string? NormalizeKey(string token)
    {
        var trimmed = token.Trim();
        if (trimmed.Length == 0) return null;
        var upper = trimmed.ToUpperInvariant();
        if (upper is "CTRL" or "CONTROL" or "CTL" or "SHIFT" or "ALT" or "WIN" or "WINDOWS" or "META" or "SUPER")
        {
            return null;
        }

        if (upper is "PLUS" or "ADD" or "OEMPLUS" or "+") return "+";
        if (upper is "MINUS" or "SUBTRACT" or "OEMMINUS" or "-") return "-";
        if (upper is "OEMPERIOD" or "PERIOD" or ".") return ".";
        if (upper is "OEMCOMMA" or "COMMA" or ",") return ",";
        if (upper is "OEMQUESTION" or "SLASH" or "/") return "/";
        if (upper is "OEMSEMICOLON" or "SEMICOLON" or ";") return ";";
        if (upper is "OEMQUOTES" or "QUOTE" or "'") return "'";
        if (upper is "OEMOPENBRACKETS" or "OPENBRACKETS" or "[") return "[";
        if (upper is "OEMCLOSEBRACKETS" or "CLOSEBRACKETS" or "]") return "]";
        if (upper is "OEMPIPE" or "OEMBACKSLASH" or "BACKSLASH" or "\\") return "\\";
        if (upper is "OEMTILDE" or "TILDE" or "`") return "`";

        if (upper is "ESCAPE" or "ESC" or "TAB" or "ENTER" or "RETURN" or "SPACE" or "BACK" or "BACKSPACE")
        {
            return null;
        }

        if (upper is "UP" or "DOWN" or "LEFT" or "RIGHT" or "PAGEUP" or "PAGEDOWN" or "HOME" or "END" or "INSERT" or "DELETE")
        {
            return upper switch
            {
                "PAGEUP" => "PageUp",
                "PAGEDOWN" => "PageDown",
                _ => char.ToUpperInvariant(upper[0]) + upper[1..].ToLowerInvariant(),
            };
        }

        if (upper.Length == 1 && ((upper[0] >= 'A' && upper[0] <= 'Z') || (upper[0] >= '0' && upper[0] <= '9')))
        {
            return upper;
        }

        if (upper.Length == 2 && upper[0] == 'D' && upper[1] >= '0' && upper[1] <= '9')
        {
            return upper[1].ToString();
        }

        if (upper.StartsWith("NUMPAD", StringComparison.Ordinal) &&
            upper.Length == 7 &&
            upper[6] >= '0' &&
            upper[6] <= '9')
        {
            return upper[6].ToString();
        }

        if (upper.Length >= 2 &&
            upper[0] == 'F' &&
            int.TryParse(upper[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var functionKey) &&
            functionKey is >= 1 and <= 24)
        {
            return "F" + functionKey.ToString(CultureInfo.InvariantCulture);
        }

        return null;
    }
}
