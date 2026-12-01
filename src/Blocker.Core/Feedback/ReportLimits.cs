namespace Blocker.Core.Feedback;

/// <summary>Size limits of a problem report; the relay enforces the same numbers.</summary>
public static class ReportLimits
{
    /// <summary>Longest title in characters.</summary>
    public const int TitleMaxLength = 120;

    /// <summary>Longest description in characters.</summary>
    public const int DescriptionMaxLength = 8000;

    /// <summary>Most screenshots in one report.</summary>
    public const int MaxScreenshots = 3;

    /// <summary>Largest screenshot in bytes.</summary>
    public const int MaxScreenshotBytes = 2 * 1024 * 1024;

    /// <summary>Longest diagnostic log text in characters.</summary>
    public const int LogsMaxLength = 32 * 1024;

    /// <summary>Largest diagnostic log text in UTF-8 bytes.</summary>
    public const int LogsMaxBytes = 32 * 1024;
}
