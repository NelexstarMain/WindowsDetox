using Blocker.Core.Feedback;

namespace Blocker.Core.Tests.Feedback;

internal static class ReportSamples
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF, 0xE0];

    public static byte[] Png(int length = 64) => WithSignature(PngSignature, length);

    public static byte[] Jpeg(int length = 64) => WithSignature(JpegSignature, length);

    public static ReportScreenshot Screenshot(string name = "shot.png", int length = 64) => new(name, Png(length));

    public static ProblemReport Report(
        string title = "Block screen flickers",
        string description = "It flickers when I switch windows.",
        IReadOnlyList<ReportScreenshot>? screenshots = null,
        string appVersion = "1.5.5",
        string osVersion = "Windows 11 (10.0.26100)",
        string? logs = null) =>
        new(title, description, screenshots ?? [], appVersion, osVersion, logs);

    private static byte[] WithSignature(byte[] signature, int length)
    {
        byte[] bytes = new byte[length];
        signature.CopyTo(bytes, 0);
        return bytes;
    }
}
