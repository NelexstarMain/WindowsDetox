namespace Blocker.Core.Updates;

/// <summary>A failure of the update flow with a message meant for the user.</summary>
/// <param name="message">What went wrong, in plain words.</param>
internal sealed class UpdateException(string message) : Exception(message);
