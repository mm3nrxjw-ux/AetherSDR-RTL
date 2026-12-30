using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class KeyboardShortcutsTests
{
    [Fact]
    public void Defaults_AreValidAndUnique()
    {
        var defaults = KeyboardShortcuts.Defaults();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        Assert.Equal(KeyboardShortcuts.All.Count, defaults.Count);
        foreach (var definition in KeyboardShortcuts.All)
        {
            Assert.True(KeyboardShortcuts.TryNormalize(defaults[definition.Action], out var canonical), definition.DefaultShortcut);
            Assert.Equal(definition.DefaultShortcut, canonical);
            Assert.True(seen.Add(canonical), $"Duplicate default shortcut: {canonical}");
        }
    }

    [Theory]
    [InlineData("ctrl+shift+m", "Ctrl+Shift+M")]
    [InlineData("Ctrl+OemPlus", "Ctrl++")]
    [InlineData("Ctrl++", "Ctrl++")]
    [InlineData("Ctrl+Add", "Ctrl++")]
    [InlineData("Ctrl+-", "Ctrl+-")]
    [InlineData("Ctrl+NumPad0", "Ctrl+0")]
    [InlineData("Ctrl+Shift+Up", "Ctrl+Shift+Up")]
    [InlineData("F5", "F5")]
    [InlineData("k", "K")]
    public void TryNormalize_CanonicalizesValidShortcuts(string input, string expected)
    {
        Assert.True(KeyboardShortcuts.TryNormalize(input, out var canonical));
        Assert.Equal(expected, canonical);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ctrl")]
    [InlineData("Ctrl+")]
    [InlineData("Escape")]
    [InlineData("Tab")]
    [InlineData("Enter")]
    [InlineData("Space")]
    [InlineData("Win+M")]
    [InlineData("Ctrl+Foo")]
    [InlineData("Ctrl+Alt+F4")]
    [InlineData("F25")]
    public void TryNormalize_RejectsInvalidOrReservedShortcuts(string input)
    {
        Assert.False(KeyboardShortcuts.TryNormalize(input, out _));
    }

    [Fact]
    public void Normalize_FallsBackOnInvalidAndConflictingValues()
    {
        var stored = new Dictionary<ShortcutAction, string?>
        {
            [ShortcutAction.StepUp] = "NotAKey",
            [ShortcutAction.ToggleRecord] = "Ctrl+Shift+R",
            [ShortcutAction.ToggleMute] = "Ctrl+Shift+R",
        };

        var normalized = KeyboardShortcuts.Normalize(stored);

        Assert.Equal("Up", normalized[ShortcutAction.StepUp]);
        Assert.Equal("Ctrl+Shift+R", normalized[ShortcutAction.ToggleRecord]);
        Assert.Equal("Ctrl+M", normalized[ShortcutAction.ToggleMute]);
        Assert.Equal("F5", normalized[ShortcutAction.RefreshDevices]);
    }

    [Fact]
    public void FindConflict_ReturnsAssignedAction()
    {
        var shortcuts = KeyboardShortcuts.Defaults();
        var conflict = KeyboardShortcuts.FindConflict(shortcuts, ShortcutAction.StepUp, "ctrl+m");

        Assert.NotNull(conflict);
        Assert.Equal(ShortcutAction.ToggleMute, conflict!.Action);
        Assert.Null(KeyboardShortcuts.FindConflict(shortcuts, ShortcutAction.StepUp, "Ctrl+Shift+U"));
        Assert.Null(KeyboardShortcuts.FindConflict(shortcuts, ShortcutAction.ToggleMute, "Ctrl+M"));
    }

    [Fact]
    public void IsSafeWhileEditing_AllowsModifiersAndFunctionKeysOnly()
    {
        Assert.True(KeyboardShortcuts.IsSafeWhileEditing("Ctrl+R"));
        Assert.True(KeyboardShortcuts.IsSafeWhileEditing("Alt+M"));
        Assert.True(KeyboardShortcuts.IsSafeWhileEditing("F5"));
        Assert.True(KeyboardShortcuts.IsSafeWhileEditing("F11"));
        Assert.False(KeyboardShortcuts.IsSafeWhileEditing("Up"));
        Assert.False(KeyboardShortcuts.IsSafeWhileEditing("PageDown"));
        Assert.False(KeyboardShortcuts.IsSafeWhileEditing("M"));
        Assert.False(KeyboardShortcuts.IsSafeWhileEditing(""));
    }

    [Fact]
    public void ReadWrite_RoundTripsCustomShortcuts()
    {
        var settings = new AppSettings();
        var custom = KeyboardShortcuts.Defaults();
        custom[ShortcutAction.StepUp] = "K";
        custom[ShortcutAction.ToggleRecord] = "Ctrl+Shift+R";
        custom[ShortcutAction.ZoomIn] = "Ctrl+Alt+P";

        KeyboardShortcuts.Write(settings, custom);
        var read = KeyboardShortcuts.Read(settings);

        Assert.Equal("K", settings.ShortcutStepUp);
        Assert.Equal("Ctrl+Shift+R", settings.ShortcutToggleRecord);
        Assert.Equal("Ctrl+Alt+P", settings.ShortcutZoomIn);
        Assert.Equal(custom, read);
    }
}
