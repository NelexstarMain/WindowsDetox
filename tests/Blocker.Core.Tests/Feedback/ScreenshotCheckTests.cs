using Blocker.Core.Feedback;

namespace Blocker.Core.Tests.Feedback;

public sealed class ScreenshotCheckTests
{
    [Fact]
    public void A_png_and_a_jpeg_pass()
    {
        Assert.Null(ScreenshotCheck.Validate(ReportSamples.Screenshot("a.png")));
        Assert.Null(ScreenshotCheck.Validate(new ReportScreenshot("b.jpg", ReportSamples.Jpeg())));
    }

    [Fact]
    public void An_oversized_image_is_reported_by_name()
    {
        string? error = ScreenshotCheck.Validate(ReportSamples.Screenshot("huge.png", ReportLimits.MaxScreenshotBytes + 1));

        Assert.Equal("huge.png is larger than 2 MB.", error);
    }

    [Fact]
    public void Bytes_that_are_not_an_image_are_reported_by_name()
    {
        string? error = ScreenshotCheck.Validate(new ReportScreenshot("a.txt", [.. "hello"u8]));

        Assert.Equal("a.txt is not a PNG or JPEG image.", error);
    }

    [Fact]
    public void A_truncated_png_signature_is_not_an_image()
    {
        Assert.NotNull(ScreenshotCheck.Validate(new ReportScreenshot("cut.png", [0x89, 0x50, 0x4E, 0x47])));
    }
}
