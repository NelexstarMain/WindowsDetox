using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace Blocker.UI.Services;

/// <summary>Finds the application's main window for services that need an owner or a top level.</summary>
internal static class MainWindowAccess
{
    /// <summary>Gets the main window, or <see langword="null"/> when none is open (agent mode, or before it is created).</summary>
    public static Window? Current =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
}
