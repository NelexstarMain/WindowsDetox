using Blocker.Core.Feedback;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Tests;

public sealed class ReportProblemViewModelTests : IDisposable
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
    private static readonly Uri IssueLink = new("https://github.com/NelexstarMain/WindowsDetox/issues/9");

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "wd-report-" + Guid.NewGuid().ToString("N"));
    private readonly FakeIssueRelay _relay = new();
    private readonly FakeFileDialogs _files = new();
    private readonly FakeWindowCapture _capture = new();
    private readonly FakeDiagnosticLogs _logs = new();

    public ReportProblemViewModelTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private ReportProblemViewModel Create() => new(_relay, _files, _capture, new ReportEnvironment("1.5.5", "Windows 11 (10.0.26100)"), _logs);

    private ReportProblemViewModel CreateFilled()
    {
        ReportProblemViewModel vm = Create();
        vm.Title = "  Flicker  ";
        vm.Description = "  It flickers.  ";
        return vm;
    }

    private string WriteFile(string name, byte[] content)
    {
        string path = Path.Combine(_directory, name);
        File.WriteAllBytes(path, content);
        return path;
    }

    [Fact]
    public void Without_a_configured_relay_sending_is_impossible_and_the_form_explains_why()
    {
        _relay.IsConfigured = false;
        ReportProblemViewModel vm = CreateFilled();

        Assert.False(vm.IsConfigured);
        Assert.False(vm.SendCommand.CanExecute(null));
        Assert.Contains("not configured", vm.NotConfiguredText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_disclosure_names_exactly_what_is_sent_and_says_the_issue_is_public()
    {
        string text = Create().DisclosureText;

        Assert.Contains("1.5.5", text, StringComparison.Ordinal);
        Assert.Contains("Windows 11 (10.0.26100)", text, StringComparison.Ordinal);
        Assert.Contains("public", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("No logs", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", "text", false)]
    [InlineData("title", "", false)]
    [InlineData("  ", "text", false)]
    [InlineData("title", " \n ", false)]
    [InlineData("title", "text", true)]
    public void Send_needs_a_title_and_a_description(string title, string description, bool expected)
    {
        ReportProblemViewModel vm = Create();

        vm.Title = title;
        vm.Description = description;

        Assert.Equal(expected, vm.SendCommand.CanExecute(null));
    }

    [Fact]
    public void A_picked_image_is_listed_by_file_name_only()
    {
        _files.OpenPath = WriteFile("crash.png", PngBytes);
        ReportProblemViewModel vm = Create();

        vm.AddScreenshotCommand.Execute(null);

        AttachmentViewModel attachment = Assert.Single(vm.Attachments);
        Assert.Equal("crash.png", attachment.Name);
        Assert.True(vm.HasAttachments);
        Assert.False(vm.HasError);
    }

    [Fact]
    public void Cancelling_the_picker_changes_nothing()
    {
        _files.OpenPath = null;
        ReportProblemViewModel vm = Create();

        vm.AddScreenshotCommand.Execute(null);

        Assert.Empty(vm.Attachments);
        Assert.False(vm.HasError);
    }

    [Fact]
    public void A_file_that_is_not_an_image_is_refused_with_a_message()
    {
        _files.OpenPath = WriteFile("notes.png", [.. "just text"u8]);
        ReportProblemViewModel vm = Create();

        vm.AddScreenshotCommand.Execute(null);

        Assert.Empty(vm.Attachments);
        Assert.Equal("notes.png is not a PNG or JPEG image.", vm.ErrorMessage);
    }

    [Fact]
    public void A_file_over_2_MB_is_refused_with_a_message()
    {
        byte[] big = new byte[ReportLimits.MaxScreenshotBytes + 1];
        PngBytes.CopyTo(big, 0);
        _files.OpenPath = WriteFile("big.png", big);
        ReportProblemViewModel vm = Create();

        vm.AddScreenshotCommand.Execute(null);

        Assert.Empty(vm.Attachments);
        Assert.Equal("big.png is larger than 2 MB.", vm.ErrorMessage);
    }

    [Fact]
    public void A_missing_file_gives_a_read_error_instead_of_throwing()
    {
        _files.OpenPath = Path.Combine(_directory, "gone.png");
        ReportProblemViewModel vm = Create();

        vm.AddScreenshotCommand.Execute(null);

        Assert.Empty(vm.Attachments);
        Assert.True(vm.HasError);
    }

    [Fact]
    public void Three_attachments_are_the_most_and_removing_one_makes_room()
    {
        _files.OpenPath = WriteFile("a.png", PngBytes);
        ReportProblemViewModel vm = Create();
        for (int i = 0; i < ReportLimits.MaxScreenshots; i++)
        {
            vm.AddScreenshotCommand.Execute(null);
        }

        Assert.Equal(ReportLimits.MaxScreenshots, vm.Attachments.Count);
        Assert.False(vm.AddScreenshotCommand.CanExecute(null));
        Assert.False(vm.CaptureWindowCommand.CanExecute(null));

        vm.RemoveAttachmentCommand.Execute(vm.Attachments[0]);

        Assert.Equal(ReportLimits.MaxScreenshots - 1, vm.Attachments.Count);
        Assert.True(vm.AddScreenshotCommand.CanExecute(null));
    }

    [Fact]
    public void Capturing_the_window_adds_a_numbered_attachment()
    {
        _capture.Png = PngBytes;
        ReportProblemViewModel vm = Create();

        vm.CaptureWindowCommand.Execute(null);
        vm.CaptureWindowCommand.Execute(null);

        Assert.Equal(["Window capture 1.png", "Window capture 2.png"], vm.Attachments.Select(a => a.Name));
    }

    [Fact]
    public void A_failed_capture_says_so()
    {
        _capture.Png = null;
        ReportProblemViewModel vm = Create();

        vm.CaptureWindowCommand.Execute(null);

        Assert.Empty(vm.Attachments);
        Assert.Contains("capture", vm.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_capture_over_2_MB_is_refused()
    {
        _capture.Png = [.. PngBytes, .. new byte[ReportLimits.MaxScreenshotBytes]];
        ReportProblemViewModel vm = Create();

        vm.CaptureWindowCommand.Execute(null);

        Assert.Empty(vm.Attachments);
        Assert.Equal("Window capture 1.png is larger than 2 MB.", vm.ErrorMessage);
    }

    [Fact]
    public async Task Send_posts_the_trimmed_text_the_screenshots_and_only_the_two_version_facts()
    {
        _relay.Result = IssueRelayResult.Success(IssueLink);
        _capture.Png = PngBytes;
        ReportProblemViewModel vm = CreateFilled();
        vm.CaptureWindowCommand.Execute(null);

        await vm.SendCommand.ExecuteAsync(null);

        ProblemReport sent = Assert.Single(_relay.Reports);
        Assert.Equal("Flicker", sent.Title.Trim());
        Assert.Equal("It flickers.", sent.Description.Trim());
        Assert.Equal("1.5.5", sent.AppVersion);
        Assert.Equal("Windows 11 (10.0.26100)", sent.OsVersion);
        Assert.Equal(PngBytes, Assert.Single(sent.Screenshots).Bytes);
    }

    [Fact]
    public async Task A_sent_report_shows_the_issue_link_and_clears_the_form()
    {
        _relay.Result = IssueRelayResult.Success(IssueLink);
        ReportProblemViewModel vm = CreateFilled();
        _capture.Png = PngBytes;
        vm.CaptureWindowCommand.Execute(null);

        await vm.SendCommand.ExecuteAsync(null);

        Assert.True(vm.IsSent);
        Assert.Equal(IssueLink, vm.IssueUrl);
        Assert.Equal(string.Empty, vm.Title);
        Assert.Equal(string.Empty, vm.Description);
        Assert.Empty(vm.Attachments);
        Assert.False(vm.HasError);
        Assert.False(vm.SendCommand.CanExecute(null));
    }

    [Fact]
    public async Task A_failed_send_shows_the_message_and_keeps_everything_for_another_try()
    {
        _relay.Result = IssueRelayResult.Failure("Too many reports. Try again in an hour.");
        _capture.Png = PngBytes;
        ReportProblemViewModel vm = CreateFilled();
        vm.CaptureWindowCommand.Execute(null);

        await vm.SendCommand.ExecuteAsync(null);

        Assert.False(vm.IsSent);
        Assert.Equal("Too many reports. Try again in an hour.", vm.ErrorMessage);
        Assert.Equal("  Flicker  ", vm.Title);
        Assert.Single(vm.Attachments);
        Assert.True(vm.SendCommand.CanExecute(null));
    }

    [Fact]
    public async Task While_sending_the_form_is_locked()
    {
        TaskCompletionSource<IssueRelayResult> gate = new();
        _relay.Gate = gate.Task;
        ReportProblemViewModel vm = CreateFilled();

        Task sending = vm.SendCommand.ExecuteAsync(null);

        Assert.True(vm.IsSending);
        Assert.False(vm.SendCommand.CanExecute(null));
        Assert.False(vm.AddScreenshotCommand.CanExecute(null));

        gate.SetResult(IssueRelayResult.Success(IssueLink));
        await sending;

        Assert.False(vm.IsSending);
    }

    [Fact]
    public async Task Starting_a_new_report_after_a_sent_one_clears_the_link()
    {
        _relay.Result = IssueRelayResult.Success(IssueLink);
        ReportProblemViewModel vm = CreateFilled();
        await vm.SendCommand.ExecuteAsync(null);

        vm.NewReportCommand.Execute(null);

        Assert.False(vm.IsSent);
        Assert.Null(vm.IssueUrl);
    }

    [Fact]
    public async Task The_next_action_clears_an_old_error()
    {
        _relay.Result = IssueRelayResult.Failure("boom");
        ReportProblemViewModel vm = CreateFilled();
        await vm.SendCommand.ExecuteAsync(null);
        Assert.True(vm.HasError);

        _capture.Png = PngBytes;
        vm.CaptureWindowCommand.Execute(null);

        Assert.False(vm.HasError);
    }

    [Fact]
    public void Attaching_logs_is_off_by_default_and_the_disclosure_still_says_no_logs()
    {
        ReportProblemViewModel vm = Create();

        Assert.False(vm.AttachLogs);
        Assert.Contains("No logs", vm.DisclosureText, StringComparison.Ordinal);
    }

    [Fact]
    public void Switching_logs_on_changes_the_disclosure_to_name_the_logs()
    {
        ReportProblemViewModel vm = Create();

        vm.AttachLogs = true;

        Assert.DoesNotContain("No logs", vm.DisclosureText, StringComparison.Ordinal);
        Assert.Contains("logs", vm.DisclosureText, StringComparison.Ordinal);
        Assert.Contains("public", vm.DisclosureText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Without_consent_no_logs_are_read_or_sent()
    {
        _relay.Result = IssueRelayResult.Success(IssueLink);
        _logs.Text = "secret log line";
        ReportProblemViewModel vm = CreateFilled();

        await vm.SendCommand.ExecuteAsync(null);

        Assert.Null(Assert.Single(_relay.Reports).Logs);
        Assert.Equal(0, _logs.Reads);
    }

    [Fact]
    public async Task With_consent_the_collected_logs_are_sent_and_consent_is_reset_afterwards()
    {
        _relay.Result = IssueRelayResult.Success(IssueLink);
        _logs.Text = "service started";
        ReportProblemViewModel vm = CreateFilled();
        vm.AttachLogs = true;

        await vm.SendCommand.ExecuteAsync(null);

        Assert.Equal("service started", Assert.Single(_relay.Reports).Logs);
        Assert.False(vm.AttachLogs);
    }

    [Fact]
    public async Task Consent_stays_after_a_failed_send()
    {
        _relay.Result = IssueRelayResult.Failure("boom");
        _logs.Text = "service started";
        ReportProblemViewModel vm = CreateFilled();
        vm.AttachLogs = true;

        await vm.SendCommand.ExecuteAsync(null);

        Assert.True(vm.AttachLogs);
    }
}

internal sealed class FakeDiagnosticLogs : IDiagnosticLogSource
{
    public string? Text { get; set; }

    public int Reads { get; private set; }

    public string? Collect()
    {
        Reads++;
        return Text;
    }
}

internal sealed class FakeIssueRelay : IIssueRelay
{
    public bool IsConfigured { get; set; } = true;

    public IssueRelayResult Result { get; set; } = IssueRelayResult.Failure("not set");

    public Task<IssueRelayResult>? Gate { get; set; }

    public List<ProblemReport> Reports { get; } = [];

    public async Task<IssueRelayResult> SubmitAsync(ProblemReport report, CancellationToken cancellationToken)
    {
        Reports.Add(report);
        return Gate is null ? Result : await Gate;
    }
}

internal sealed class FakeReportProblemWindow : IReportProblemWindow
{
    public bool IsAvailable { get; set; } = true;

    public int OpenCount { get; private set; }

    public void Open() => OpenCount++;
}

internal sealed class FakeWindowCapture : IWindowCapture
{
    public byte[]? Png { get; set; }

    public byte[]? CapturePng() => Png;
}
