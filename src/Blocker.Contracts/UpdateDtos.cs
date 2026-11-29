namespace Blocker.Contracts;

/// <summary>Where the update of the application stands.</summary>
public enum UpdateState
{
    /// <summary>No update is pending (up to date, or no check found one).</summary>
    Idle,

    /// <summary>A newer release was found; its download is about to start.</summary>
    UpdateAvailable,

    /// <summary>The installer is being downloaded and verified.</summary>
    Downloading,

    /// <summary>The installer is downloaded and verified; it runs when the user confirms.</summary>
    Ready,

    /// <summary>The installer runs; the service restarts when it finishes.</summary>
    Installing,

    /// <summary>The update could not be downloaded, verified or installed (see <see cref="UpdateStatusDto.Error"/>).</summary>
    Failed,
}

/// <summary>State of the update checker (<see cref="IpcMethods.UpdatesGetStatus"/>, <see cref="IpcMethods.EventUpdateChanged"/>).</summary>
/// <param name="State">Where the update stands.</param>
/// <param name="CurrentVersion">Version of the running service, for example <c>1.5.5</c>.</param>
/// <param name="Version">Version of the pending update; absent while <see cref="State"/> is <see cref="UpdateState.Idle"/>.</param>
/// <param name="Notes">Release notes of the pending update as plain text, control characters removed and length capped; never markup to render.</param>
/// <param name="Error">Why the update failed, or why the last check did not complete (then <see cref="State"/> is <see cref="UpdateState.Idle"/>).</param>
/// <param name="LastCheckedUtc">When a check last completed; absent until one did.</param>
public sealed record UpdateStatusDto(
    UpdateState State,
    string CurrentVersion,
    string? Version = null,
    string? Notes = null,
    string? Error = null,
    DateTimeOffset? LastCheckedUtc = null);
