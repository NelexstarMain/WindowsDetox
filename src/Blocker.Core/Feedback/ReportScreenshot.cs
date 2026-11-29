namespace Blocker.Core.Feedback;

/// <summary>An attached image. The name is for display only and never leaves the machine.</summary>
/// <param name="Name">Display name.</param>
/// <param name="Bytes">Encoded PNG or JPEG bytes.</param>
public sealed record ReportScreenshot(string Name, byte[] Bytes);
