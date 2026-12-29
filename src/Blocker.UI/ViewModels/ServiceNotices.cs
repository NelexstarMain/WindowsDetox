using Blocker.Contracts;
using Blocker.Sdk.Session;
using Blocker.UI.Controls.Notices;
using Blocker.UI.Controls.Services;
using Blocker.UI.Native;

namespace Blocker.UI.ViewModels;

/// <summary>
/// What the service's notifications become, and who shows them. The service sends each one to the agent and to the window: the window
/// shows it while it is in front, the agent otherwise.
/// </summary>
internal static class ServiceNotices
{
    private static readonly TimeSpan EmergencyWarning = TimeSpan.FromSeconds(65);

    /// <summary>Turns a notification into a notice; the last minute of an emergency pass counts down.</summary>
    /// <param name="notification">Content received from the service.</param>
    /// <param name="session">Current session state.</param>
    /// <param name="lifetime">How long a notice without a countdown stays.</param>
    /// <returns>The notice.</returns>
    public static Notice From(NotificationDto notification, SessionSnapshot session, TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(notification);
        NotificationSeverity severity = notification.Level switch
        {
            NotificationLevel.Warning => NotificationSeverity.Warning,
            NotificationLevel.Error => NotificationSeverity.Error,
            _ when notification.Topic == NotificationTopic.SessionEnded => NotificationSeverity.Success,
            _ => NotificationSeverity.Info,
        };

        // The warning carries no number on the wire; the live countdown comes from the pushed session state.
        TimeSpan? countdown = notification.Level == NotificationLevel.Warning
            && notification.Topic is NotificationTopic.PassEnding or NotificationTopic.General
            && session.Phase == SessionPhase.EmergencyPass
            && session.EmergencyPassRemaining is { } left
            && left <= EmergencyWarning
                ? left
                : null;

        return new Notice(notification.Title, notification.Message, severity, countdown ?? lifetime)
        {
            ShowsCountdown = countdown is not null,
            IsMilestone = countdown is not null || notification.Topic is NotificationTopic.PassEnding or NotificationTopic.SessionEnded,
        };
    }

    /// <summary>Whether the agent shows a notification; the window gets every topic but <see cref="NotificationTopic.General"/> too.</summary>
    /// <param name="topic">What happened.</param>
    /// <param name="appWindowIsForeground">Whether the app's window is in front.</param>
    /// <returns><see langword="false"/> when the window shows it.</returns>
    public static bool AgentShows(NotificationTopic topic, bool appWindowIsForeground) =>
        topic == NotificationTopic.General || !appWindowIsForeground;

    /// <summary>Whether the foreground process is another instance of this program, that is the app's window seen from the agent.</summary>
    /// <param name="foregroundId">Process of the foreground window.</param>
    /// <param name="foregroundPath">Its executable.</param>
    /// <param name="ownId">This process.</param>
    /// <param name="ownPath">This executable.</param>
    /// <returns>The answer.</returns>
    public static bool IsAppWindow(uint foregroundId, string? foregroundPath, int ownId, string? ownPath) =>
        foregroundId != ownId && ownPath is not null && string.Equals(foregroundPath, ownPath, StringComparison.OrdinalIgnoreCase);

    /// <summary>Asks Windows whether the app's window is in front, from the agent.</summary>
    /// <returns>The answer.</returns>
    public static bool AppWindowIsForeground() =>
        ForegroundProcess() is var id && id != 0
        && Win32Interop.TryGetProcessInfo(id, out _, out string? path)
        && IsAppWindow(id, path, Environment.ProcessId, Environment.ProcessPath);

    /// <summary>Asks Windows whether a window of this process is in front.</summary>
    /// <returns>The answer.</returns>
    public static bool OwnWindowIsForeground() => ForegroundProcess() == (uint)Environment.ProcessId;

    private static uint ForegroundProcess()
    {
        nint window = OperatingSystem.IsWindows() ? Win32Interop.GetForegroundWindowHandle() : 0;
        return window == 0 ? 0 : Win32Interop.GetWindowProcessId(window);
    }
}
