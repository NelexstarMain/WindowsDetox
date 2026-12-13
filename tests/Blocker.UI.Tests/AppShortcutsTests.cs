using Avalonia.Input;
using Blocker.UI.Views;

namespace Blocker.UI.Tests;

public sealed class AppShortcutsTests
{
    [Theory]
    [InlineData(Key.D1, 0)]
    [InlineData(Key.D5, 4)]
    [InlineData(Key.NumPad9, 8)]
    public void Ctrl_and_a_digit_opens_that_menu_item(Key key, int index)
    {
        Assert.Equal(new AppShortcut(AppShortcutKind.OpenMenuItem, index), AppShortcuts.Resolve(key, KeyModifiers.Control));
    }

    [Theory]
    [InlineData(Key.S, KeyModifiers.Control, nameof(AppShortcutKind.Save))]
    [InlineData(Key.Enter, KeyModifiers.Control, nameof(AppShortcutKind.StartSession))]
    [InlineData(Key.F5, KeyModifiers.None, nameof(AppShortcutKind.Refresh))]
    [InlineData(Key.F, KeyModifiers.Control, nameof(AppShortcutKind.Find))]
    [InlineData(Key.OemComma, KeyModifiers.Control, nameof(AppShortcutKind.OpenSettings))]
    public void Each_command_has_its_usual_key(Key key, KeyModifiers modifiers, string kind)
    {
        Assert.Equal(new AppShortcut(Enum.Parse<AppShortcutKind>(kind)), AppShortcuts.Resolve(key, modifiers));
    }

    [Theory]
    [InlineData(Key.D1, KeyModifiers.None)]
    [InlineData(Key.D0, KeyModifiers.Control)]
    [InlineData(Key.S, KeyModifiers.Control | KeyModifiers.Shift)]
    [InlineData(Key.Enter, KeyModifiers.None)]
    [InlineData(Key.Delete, KeyModifiers.None)]
    public void Other_keys_stay_with_the_focused_control(Key key, KeyModifiers modifiers)
    {
        Assert.Null(AppShortcuts.Resolve(key, modifiers));
    }
}
