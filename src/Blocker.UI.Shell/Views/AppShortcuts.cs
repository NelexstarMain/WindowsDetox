using System.Windows.Input;
using Avalonia.Input;

namespace Blocker.UI.Views;

/// <summary>What a key shortcut of the main window does.</summary>
internal enum AppShortcutKind
{
    OpenMenuItem,
    OpenSettings,
    Save,
    StartSession,
    Refresh,
    Find,
}

/// <summary>A resolved shortcut; <paramref name="MenuIndex"/> is the zero-based menu item for <see cref="AppShortcutKind.OpenMenuItem"/>.</summary>
internal readonly record struct AppShortcut(AppShortcutKind Kind, int MenuIndex = 0);

/// <summary>A page that answers the page shortcuts (save, start, refresh, find) of the main window.</summary>
internal interface IPageShortcuts
{
    /// <summary>Runs <paramref name="kind"/> on this page.</summary>
    /// <param name="kind">The shortcut.</param>
    /// <returns><see langword="true"/> when the page did something.</returns>
    bool Run(AppShortcutKind kind);
}

/// <summary>The key shortcuts of the main window.</summary>
internal static class AppShortcuts
{
    /// <summary>Maps a key press to its shortcut, or <see langword="null"/> when the key belongs to the focused control.</summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The modifier keys held.</param>
    /// <returns>The shortcut.</returns>
    public static AppShortcut? Resolve(Key key, KeyModifiers modifiers) => (key, modifiers) switch
    {
        (>= Key.D1 and <= Key.D9, KeyModifiers.Control) => new AppShortcut(AppShortcutKind.OpenMenuItem, key - Key.D1),
        (>= Key.NumPad1 and <= Key.NumPad9, KeyModifiers.Control) => new AppShortcut(AppShortcutKind.OpenMenuItem, key - Key.NumPad1),
        (Key.OemComma, KeyModifiers.Control) => new AppShortcut(AppShortcutKind.OpenSettings),
        (Key.S, KeyModifiers.Control) => new AppShortcut(AppShortcutKind.Save),
        (Key.Enter, KeyModifiers.Control) => new AppShortcut(AppShortcutKind.StartSession),
        (Key.F5, KeyModifiers.None) => new AppShortcut(AppShortcutKind.Refresh),
        (Key.F, KeyModifiers.Control) => new AppShortcut(AppShortcutKind.Find),
        _ => null,
    };

    /// <summary>Executes <paramref name="command"/> when it can run.</summary>
    /// <param name="command">The command.</param>
    /// <returns><see langword="true"/> when it ran.</returns>
    public static bool Execute(ICommand command)
    {
        if (!command.CanExecute(null))
        {
            return false;
        }

        command.Execute(null);
        return true;
    }
}
