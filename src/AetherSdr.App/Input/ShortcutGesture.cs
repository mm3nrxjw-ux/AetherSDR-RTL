using System.Windows.Input;
using AetherSdr.Core.Settings;

namespace AetherSdr.App.Input;

internal static class ShortcutGesture
{
    public static Key EffectiveKey(KeyEventArgs e) => e.Key == Key.System ? e.SystemKey : e.Key;

    public static bool IsModifierKey(Key key) =>
        key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or
            Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;

    public static bool TryGetShortcut(KeyEventArgs e, out string shortcut) =>
        TryGetShortcut(e, out shortcut, out _);

    public static bool TryGetShortcut(KeyEventArgs e, out string shortcut, out string error)
    {
        shortcut = string.Empty;
        error = string.Empty;

        var key = EffectiveKey(e);
        if (IsModifierKey(key))
        {
            error = "Press a key with optional modifiers.";
            return false;
        }

        if (key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            error = "Escape is reserved for closing dialogs and stopping the scanner.";
            return false;
        }

        var token = KeyToToken(key);
        if (token == null)
        {
            error = "That key cannot be used as a shortcut.";
            return false;
        }

        var modifiers = Keyboard.Modifiers;
        if (modifiers.HasFlag(ModifierKeys.Windows))
        {
            error = "Windows key combinations are reserved.";
            return false;
        }

        if (key is Key.OemPlus or Key.Add && modifiers.HasFlag(ModifierKeys.Shift))
        {
            modifiers &= ~ModifierKeys.Shift;
        }

        var parts = new List<string>(4);
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        parts.Add(token);

        if (!KeyboardShortcuts.TryNormalize(string.Join("+", parts), out var canonical))
        {
            error = "That shortcut is not supported.";
            return false;
        }

        shortcut = canonical;
        return true;
    }

    private static string? KeyToToken(Key key)
    {
        if (key is >= Key.A and <= Key.Z) return key.ToString();
        if (key is >= Key.D0 and <= Key.D9) return ((int)(key - Key.D0)).ToString();
        if (key is >= Key.NumPad0 and <= Key.NumPad9) return ((int)(key - Key.NumPad0)).ToString();
        if (key is >= Key.F1 and <= Key.F24) return key.ToString();
        return key switch
        {
            Key.OemPlus or Key.Add => "+",
            Key.OemMinus or Key.Subtract => "-",
            Key.Up => "Up",
            Key.Down => "Down",
            Key.Left => "Left",
            Key.Right => "Right",
            Key.PageUp => "PageUp",
            Key.PageDown => "PageDown",
            Key.Home => "Home",
            Key.End => "End",
            Key.Insert => "Insert",
            Key.Delete => "Delete",
            Key.OemPeriod => ".",
            Key.OemComma => ",",
            Key.OemQuestion => "/",
            Key.OemSemicolon => ";",
            Key.OemQuotes => "'",
            Key.OemOpenBrackets => "[",
            Key.OemCloseBrackets => "]",
            Key.OemPipe => "\\",
            Key.OemTilde => "`",
            _ => null,
        };
    }
}
