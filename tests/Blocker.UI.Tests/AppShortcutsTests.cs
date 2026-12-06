using System.Windows.Input;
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
        Assert.Equal(new AppShortcut(AppShortcutKind.OpenMenuItem, index), AppShortcuts.Resolve(key, ModifierKeys.Control));
    }

    [Theory]
    [InlineData(Key.S, ModifierKeys.Control, nameof(AppShortcutKind.Save))]
    [InlineData(Key.Enter, ModifierKeys.Control, nameof(AppShortcutKind.StartSession))]
    [InlineData(Key.F5, ModifierKeys.None, nameof(AppShortcutKind.Refresh))]
    [InlineData(Key.F, ModifierKeys.Control, nameof(AppShortcutKind.Find))]
    [InlineData(Key.OemComma, ModifierKeys.Control, nameof(AppShortcutKind.OpenSettings))]
    public void Each_command_has_its_usual_key(Key key, ModifierKeys modifiers, string kind)
    {
        Assert.Equal(new AppShortcut(Enum.Parse<AppShortcutKind>(kind)), AppShortcuts.Resolve(key, modifiers));
    }

    [Theory]
    [InlineData(Key.D1, ModifierKeys.None)]
    [InlineData(Key.D0, ModifierKeys.Control)]
    [InlineData(Key.S, ModifierKeys.Control | ModifierKeys.Shift)]
    [InlineData(Key.Enter, ModifierKeys.None)]
    [InlineData(Key.Delete, ModifierKeys.None)]
    public void Other_keys_stay_with_the_focused_control(Key key, ModifierKeys modifiers)
    {
        Assert.Null(AppShortcuts.Resolve(key, modifiers));
    }
}
