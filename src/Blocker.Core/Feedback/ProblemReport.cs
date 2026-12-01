namespace Blocker.Core.Feedback;

/// <summary>What the user wants to report, together with the only environment facts that are sent along.</summary>
/// <param name="Title">Short summary.</param>
/// <param name="Description">What went wrong.</param>
/// <param name="Screenshots">Attached images.</param>
/// <param name="AppVersion">Application version text.</param>
/// <param name="OsVersion">Windows version text.</param>
/// <param name="Logs">Redacted diagnostic logs the user agreed to attach, or <see langword="null"/>.</param>
public sealed record ProblemReport(string Title, string Description, IReadOnlyList<ReportScreenshot> Screenshots, string AppVersion, string OsVersion, string? Logs = null);
