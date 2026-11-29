namespace Blocker.Core.Feedback;

/// <summary>Checks an attachment by its size and its leading bytes, never by its file name.</summary>
public static class ScreenshotCheck
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];

    /// <summary>Gets the message for an image above <see cref="ReportLimits.MaxScreenshotBytes"/>.</summary>
    /// <param name="name">Display name of the image.</param>
    /// <returns>A message for the user.</returns>
    public static string TooLargeMessage(string name) =>
        $"{name} is larger than {ReportLimits.MaxScreenshotBytes / (1024 * 1024)} MB.";

    /// <summary>Finds the reason a screenshot cannot be sent.</summary>
    /// <param name="screenshot">The attachment.</param>
    /// <returns>A message for the user, or <see langword="null"/> when the image is acceptable.</returns>
    public static string? Validate(ReportScreenshot screenshot)
    {
        ArgumentNullException.ThrowIfNull(screenshot);
        if (screenshot.Bytes.Length > ReportLimits.MaxScreenshotBytes)
        {
            return TooLargeMessage(screenshot.Name);
        }

        ReadOnlySpan<byte> bytes = screenshot.Bytes;
        return bytes.StartsWith(PngSignature) || bytes.StartsWith(JpegSignature)
            ? null
            : $"{screenshot.Name} is not a PNG or JPEG image.";
    }
}
