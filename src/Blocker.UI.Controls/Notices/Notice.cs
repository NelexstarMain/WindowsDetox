using Blocker.UI.Controls.Services;

namespace Blocker.UI.Controls.Notices;

/// <summary>What a notice says and how long it stays.</summary>
/// <param name="Title">One short line.</param>
/// <param name="Message">One or two sentences; may be empty.</param>
/// <param name="Severity">Quiet by default; errors and warnings change the moon, never the pane's colour.</param>
/// <param name="Lifetime">Time until it leaves on its own.</param>
public sealed record Notice(string Title, string Message, NotificationSeverity Severity, TimeSpan Lifetime)
{
    /// <summary>Gets whether the time left is also written as <c>m:ss</c> (the last minute of an emergency pass).</summary>
    public bool ShowsCountdown { get; init; }

    /// <summary>Gets whether it arrives with the full ceremony (a session ended, a pass is ending); everything else stays quiet.</summary>
    public bool IsMilestone { get; init; }
}
