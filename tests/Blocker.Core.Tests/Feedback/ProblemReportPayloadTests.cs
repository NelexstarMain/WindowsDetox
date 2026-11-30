using System.Text.Json;
using Blocker.Core.Feedback;

namespace Blocker.Core.Tests.Feedback;

public sealed class ProblemReportPayloadTests
{
    private static JsonElement Parse(PayloadResult result)
    {
        Assert.True(result.IsValid, string.Join(" | ", result.Errors));
        return JsonDocument.Parse(result.Json!).RootElement;
    }

    [Fact]
    public void A_valid_report_becomes_the_relay_json_with_base64_screenshots()
    {
        byte[] png = ReportSamples.Png(200);
        byte[] jpeg = ReportSamples.Jpeg(300);
        ProblemReport report = ReportSamples.Report(screenshots: [new("a.png", png), new("b.jpg", jpeg)]);

        JsonElement json = Parse(ProblemReportPayload.Build(report));

        Assert.Equal("Block screen flickers", json.GetProperty("title").GetString());
        Assert.Equal("It flickers when I switch windows.", json.GetProperty("description").GetString());
        Assert.Equal("1.5.5", json.GetProperty("appVersion").GetString());
        Assert.Equal("Windows 11 (10.0.26100)", json.GetProperty("osVersion").GetString());
        string[] screenshots = [.. json.GetProperty("screenshots").EnumerateArray().Select(e => e.GetString()!)];
        Assert.Equal([Convert.ToBase64String(png), Convert.ToBase64String(jpeg)], screenshots);
    }

    [Fact]
    public void The_payload_has_exactly_the_relay_fields_and_nothing_else()
    {
        JsonElement json = Parse(ProblemReportPayload.Build(ReportSamples.Report()));

        Assert.Equal(
            ["appVersion", "description", "osVersion", "screenshots", "title"],
            json.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Screenshot_file_names_are_not_sent()
    {
        ProblemReport report = ReportSamples.Report(screenshots: [ReportSamples.Screenshot(@"C:\Users\someone\Desktop\secret.png")]);

        PayloadResult result = ProblemReportPayload.Build(report);

        Assert.DoesNotContain("secret", result.Json, StringComparison.Ordinal);
        Assert.DoesNotContain("someone", result.Json, StringComparison.Ordinal);
    }

    [Fact]
    public void Title_and_description_are_trimmed_and_a_multi_line_title_becomes_one_line()
    {
        ProblemReport report = ReportSamples.Report(title: "  Crash on\r\nstart\tup  ", description: "\n  details  \n");

        JsonElement json = Parse(ProblemReportPayload.Build(report));

        Assert.Equal("Crash on start up", json.GetProperty("title").GetString());
        Assert.Equal("details", json.GetProperty("description").GetString());
    }

    [Fact]
    public void Non_ascii_text_survives_the_round_trip()
    {
        ProblemReport report = ReportSamples.Report(title: "Błąd okna 🙂", description: "Zażółć gęślą jaźń");

        JsonElement json = Parse(ProblemReportPayload.Build(report));

        Assert.Equal("Błąd okna 🙂", json.GetProperty("title").GetString());
        Assert.Equal("Zażółć gęślą jaźń", json.GetProperty("description").GetString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n\t")]
    public void A_blank_title_is_rejected(string title)
    {
        PayloadResult result = ProblemReportPayload.Build(ReportSamples.Report(title: title));

        Assert.False(result.IsValid);
        Assert.Contains("Enter a title.", result.Errors);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n ")]
    public void A_blank_description_is_rejected(string description)
    {
        PayloadResult result = ProblemReportPayload.Build(ReportSamples.Report(description: description));

        Assert.False(result.IsValid);
        Assert.Contains("Describe the problem.", result.Errors);
    }

    [Fact]
    public void The_title_may_be_exactly_120_characters_but_not_121()
    {
        Assert.True(ProblemReportPayload.Build(ReportSamples.Report(title: new string('t', 120))).IsValid);

        PayloadResult result = ProblemReportPayload.Build(ReportSamples.Report(title: new string('t', 121)));

        Assert.Contains("The title is longer than 120 characters.", result.Errors);
    }

    [Fact]
    public void The_description_may_be_exactly_8000_characters_but_not_8001()
    {
        Assert.True(ProblemReportPayload.Build(ReportSamples.Report(description: new string('d', 8000))).IsValid);

        PayloadResult result = ProblemReportPayload.Build(ReportSamples.Report(description: new string('d', 8001)));

        Assert.Contains("The description is longer than 8000 characters.", result.Errors);
    }

    [Fact]
    public void Surrounding_whitespace_does_not_count_towards_the_limits()
    {
        ProblemReport report = ReportSamples.Report(title: new string(' ', 50) + new string('t', 120), description: new string('d', 8000) + new string('\n', 100));

        Assert.True(ProblemReportPayload.Build(report).IsValid);
    }

    [Fact]
    public void Three_screenshots_are_accepted_and_four_are_not()
    {
        ReportScreenshot[] three = [.. Enumerable.Range(1, 3).Select(i => ReportSamples.Screenshot($"{i}.png"))];
        Assert.True(ProblemReportPayload.Build(ReportSamples.Report(screenshots: three)).IsValid);

        PayloadResult result = ProblemReportPayload.Build(ReportSamples.Report(screenshots: [.. three, ReportSamples.Screenshot("4.png")]));

        Assert.Contains("At most 3 screenshots can be attached.", result.Errors);
    }

    [Fact]
    public void A_screenshot_may_be_exactly_2_MB_but_not_one_byte_more()
    {
        int limit = 2 * 1024 * 1024;
        Assert.True(ProblemReportPayload.Build(ReportSamples.Report(screenshots: [ReportSamples.Screenshot("ok.png", limit)])).IsValid);

        PayloadResult result = ProblemReportPayload.Build(ReportSamples.Report(screenshots: [ReportSamples.Screenshot("big.png", limit + 1)]));

        Assert.Contains("big.png is larger than 2 MB.", result.Errors);
    }

    [Fact]
    public void Only_png_and_jpeg_are_accepted_whatever_the_file_name_says()
    {
        byte[] gif = [.. "GIF89a"u8, .. new byte[20]];
        byte[] text = [.. "MZ not an image"u8];
        ProblemReport report = ReportSamples.Report(screenshots: [new("anim.png", gif), new("notes.png", text), new("empty.png", [])]);

        PayloadResult result = ProblemReportPayload.Build(report);

        Assert.Contains("anim.png is not a PNG or JPEG image.", result.Errors);
        Assert.Contains("notes.png is not a PNG or JPEG image.", result.Errors);
        Assert.Contains("empty.png is not a PNG or JPEG image.", result.Errors);
    }

    [Fact]
    public void A_jpeg_with_a_png_name_is_still_accepted()
    {
        Assert.True(ProblemReportPayload.Build(ReportSamples.Report(screenshots: [new("photo.png", ReportSamples.Jpeg())])).IsValid);
    }

    [Theory]
    [InlineData("", "Windows 11")]
    [InlineData("1.5.5", " ")]
    public void Missing_version_information_is_rejected(string appVersion, string osVersion)
    {
        PayloadResult result = ProblemReportPayload.Build(ReportSamples.Report(appVersion: appVersion, osVersion: osVersion));

        Assert.False(result.IsValid);
        Assert.Contains("Version information is missing.", result.Errors);
    }

    [Fact]
    public void Every_problem_is_reported_at_once_and_no_json_is_produced()
    {
        ProblemReport report = ReportSamples.Report(title: "", description: "", screenshots: [new("x.png", [1, 2, 3])]);

        PayloadResult result = ProblemReportPayload.Build(report);

        Assert.Null(result.Json);
        Assert.Equal(3, result.Errors.Count);
    }

    [Fact]
    public void Logs_are_sent_as_the_logs_field_when_present()
    {
        JsonElement json = Parse(ProblemReportPayload.Build(ReportSamples.Report(logs: "service started")));

        Assert.Equal("service started", json.GetProperty("logs").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \n ")]
    public void Without_logs_the_field_is_absent(string? logs)
    {
        JsonElement json = Parse(ProblemReportPayload.Build(ReportSamples.Report(logs: logs)));

        Assert.False(json.TryGetProperty("logs", out _));
    }

    [Fact]
    public void Logs_may_be_exactly_32768_characters_but_not_more()
    {
        Assert.True(ProblemReportPayload.Build(ReportSamples.Report(logs: new string('l', 32768))).IsValid);

        PayloadResult result = ProblemReportPayload.Build(ReportSamples.Report(logs: new string('l', 32769)));

        Assert.False(result.IsValid);
        Assert.Contains("The logs are longer than 32768 characters.", result.Errors);
    }
}
