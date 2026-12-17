using Avalonia;
using Avalonia.Controls;
using Blocker.Core.Feedback;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;

namespace Blocker.UI.Render;

/// <summary>The real report window over fake services, in the states a scenario asks for: <c>dialog:reportProblem:empty|filled|error|sent</c>.</summary>
internal static class ReportProblemShot
{
    private const string Prefix = "dialog:reportProblem:";

    public const string RelayUrl = "https://relay.example.workers.dev/report";

    public static readonly ReportEnvironment SampleEnvironment = new("1.5.5", "Windows 11 (10.0.26100)");

    public static bool TryParse(string target, out string variant)
    {
        variant = target.StartsWith(Prefix, StringComparison.Ordinal) ? target[Prefix.Length..] : string.Empty;
        return variant.Length > 0;
    }

    public static Window Create(IIssueRelay relay, string variant)
    {
        ReportProblemViewModel viewModel = new(relay, new NoFileDialogs(), new NoWindowCapture(), SampleEnvironment, new NoDiagnosticLogs());
        if (variant != "empty")
        {
            viewModel.Title = "Block notice stays on screen";
            viewModel.Description = "After a scheduled block ends the corner card does not close by itself.\nIt goes away only when I click it.";
            viewModel.Attachments.Add(new AttachmentViewModel(new ReportScreenshot("Window capture 1.png", Screenshot(214 * 1024))));
            viewModel.Attachments.Add(new AttachmentViewModel(new ReportScreenshot("notice.png", Screenshot(1_400_000))));
        }

        if (variant == "error")
        {
            viewModel.ErrorMessage = "Too many reports from this network. Try again in an hour.";
        }

        if (variant == "sent")
        {
            viewModel.Title = string.Empty;
            viewModel.Description = string.Empty;
            viewModel.Attachments.Clear();
            viewModel.IssueUrl = new Uri("https://github.com/NelexstarMain/WindowsDetox/issues/123");
        }

        return new ReportProblemWindow(viewModel) { WindowStartupLocation = WindowStartupLocation.Manual, Position = new PixelPoint(0, 0), ShowInTaskbar = false };
    }

    private static byte[] Screenshot(int length)
    {
        byte[] bytes = new byte[length];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(bytes, 0);
        return bytes;
    }
}
