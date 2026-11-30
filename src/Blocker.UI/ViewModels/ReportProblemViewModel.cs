using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Blocker.Core.Feedback;
using Blocker.UI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Blocker.UI.ViewModels;

/// <summary>An attachment of the report as the list shows it.</summary>
/// <param name="screenshot">The checked image.</param>
internal sealed class AttachmentViewModel(ReportScreenshot screenshot)
{
    /// <summary>Gets the image that is sent.</summary>
    public ReportScreenshot Screenshot { get; } = screenshot;

    /// <summary>Gets the file name or capture name.</summary>
    public string Name => Screenshot.Name;

    /// <summary>Gets the size as text.</summary>
    public string SizeText => Screenshot.Bytes.Length >= 1024 * 1024
        ? string.Create(CultureInfo.CurrentCulture, $"{Screenshot.Bytes.Length / (1024.0 * 1024.0):0.0} MB")
        : string.Create(CultureInfo.CurrentCulture, $"{Math.Max(1, Screenshot.Bytes.Length / 1024)} KB");
}

/// <summary>The problem report form: title, description, screenshots and sending through the relay.</summary>
internal sealed partial class ReportProblemViewModel : ObservableObject
{
    private const string ImageFilter = "Images|*.png;*.jpg;*.jpeg";

    private readonly IIssueRelay _relay;
    private readonly IFileDialogs _files;
    private readonly IWindowCapture _capture;
    private readonly ReportEnvironment _environment;
    private readonly IDiagnosticLogSource _logs;
    private int _captureCount;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private string _title = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private string _description = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyCanExecuteChangedFor(nameof(SendCommand), nameof(AddScreenshotCommand), nameof(CaptureWindowCommand))]
    private bool _isSending;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisclosureText))]
    private bool _attachLogs;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSent), nameof(ShowForm))]
    [NotifyCanExecuteChangedFor(nameof(SendCommand), nameof(AddScreenshotCommand), nameof(CaptureWindowCommand))]
    private Uri? _issueUrl;

    /// <summary>Creates the view model.</summary>
    /// <param name="relay">Where the report is sent.</param>
    /// <param name="files">File picker.</param>
    /// <param name="capture">Main window capture.</param>
    /// <param name="environment">Version facts that are sent along.</param>
    /// <param name="logs">Diagnostic logs, read only when the user opts in.</param>
    public ReportProblemViewModel(IIssueRelay relay, IFileDialogs files, IWindowCapture capture, ReportEnvironment environment, IDiagnosticLogSource logs)
    {
        (_relay, _files, _capture, _environment, _logs) = (relay, files, capture, environment, logs);
        Attachments.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasAttachments));
            AddScreenshotCommand.NotifyCanExecuteChanged();
            CaptureWindowCommand.NotifyCanExecuteChanged();
        };
    }

    /// <summary>Gets the attached screenshots.</summary>
    public ObservableCollection<AttachmentViewModel> Attachments { get; } = [];

    /// <summary>Gets whether anything is attached.</summary>
    public bool HasAttachments => Attachments.Count > 0;

    /// <summary>Gets the longest title the box accepts.</summary>
    public int TitleMaxLength => ReportLimits.TitleMaxLength;

    /// <summary>Gets the longest description the box accepts.</summary>
    public int DescriptionMaxLength => ReportLimits.DescriptionMaxLength;

    /// <summary>Gets the note about the attachment limits.</summary>
    public string AttachmentHint { get; } = $"PNG or JPEG, up to {ReportLimits.MaxScreenshots} images of {ReportLimits.MaxScreenshotBytes / (1024 * 1024)} MB each.";

    /// <summary>Gets whether a relay address is configured.</summary>
    public bool IsConfigured => _relay.IsConfigured;

    /// <summary>Gets the explanation shown when no relay address is configured.</summary>
    public string NotConfiguredText { get; } = "Problem reports are not configured in this build.";

    /// <summary>Gets whether the form is shown: reporting is configured and the last report is not showing its result.</summary>
    public bool ShowForm => IsConfigured && !IsSent;

    /// <summary>Gets whether the last report was sent and its link is shown.</summary>
    public bool IsSent => IssueUrl is not null;

    /// <summary>Gets whether the text boxes accept input: not while a report is being sent.</summary>
    public bool CanEdit => !IsSending;

    /// <summary>Gets whether an error message is shown.</summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    /// <summary>Gets the label of the diagnostic logs option.</summary>
    public string AttachLogsLabel { get; } = "Attach diagnostic logs (setup and service logs)";

    /// <summary>Gets the note under the diagnostic logs option.</summary>
    public string AttachLogsHint { get; } = "User names and profile paths are removed before sending.";

    /// <summary>Gets what is sent with a report.</summary>
    public string DisclosureText =>
        $"Sent with your report: the title, the description, the screenshots listed above, the WindowsDetox version ({_environment.AppVersion}) and your Windows version ({_environment.OsVersion}). " +
        (AttachLogs
            ? "Also the last lines of the setup and service logs, with user names and profile paths removed. No account or computer name. "
            : "No logs, no file paths, no account or computer name. ") +
        "The report becomes a public GitHub issue.";

    private bool CanAttach => !IsSending && !IsSent && Attachments.Count < ReportLimits.MaxScreenshots;

    private bool CanSend => IsConfigured && !IsSending && !IsSent && !string.IsNullOrWhiteSpace(Title) && !string.IsNullOrWhiteSpace(Description);

    [RelayCommand(CanExecute = nameof(CanAttach))]
    private void AddScreenshot()
    {
        ErrorMessage = null;
        if (_files.PickOpenPath(ImageFilter) is not { } path)
        {
            return;
        }

        string name = Path.GetFileName(path);
        try
        {
            if (new FileInfo(path).Length > ReportLimits.MaxScreenshotBytes)
            {
                ErrorMessage = ScreenshotCheck.TooLargeMessage(name);
                return;
            }

            _ = Attach(new ReportScreenshot(name, File.ReadAllBytes(path)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = $"Could not read {name}: {ex.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(CanAttach))]
    private void CaptureWindow()
    {
        ErrorMessage = null;
        if (_capture.CapturePng() is not { } png)
        {
            ErrorMessage = "Could not capture the window. Restore the main window and try again.";
            return;
        }

        if (Attach(new ReportScreenshot($"Window capture {_captureCount + 1}.png", png)))
        {
            _captureCount++;
        }
    }

    [RelayCommand]
    private void RemoveAttachment(AttachmentViewModel? attachment)
    {
        if (attachment is not null)
        {
            _ = Attachments.Remove(attachment);
        }
    }

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync(CancellationToken cancellationToken)
    {
        ErrorMessage = null;
        IsSending = true;
        IssueRelayResult result;
        try
        {
            string? logs = AttachLogs ? _logs.Collect() : null;
            ProblemReport report = new(Title, Description, [.. Attachments.Select(a => a.Screenshot)], _environment.AppVersion, _environment.OsVersion, logs);
            result = await _relay.SubmitAsync(report, cancellationToken);
        }
        finally
        {
            IsSending = false;
        }

        if (result.IssueUrl is { } url)
        {
            Title = string.Empty;
            Description = string.Empty;
            Attachments.Clear();
            AttachLogs = false;
            IssueUrl = url;
        }
        else
        {
            ErrorMessage = result.Error;
        }
    }

    [RelayCommand]
    private void OpenIssue()
    {
        if (IssueUrl is null)
        {
            return;
        }

        try
        {
            using Process? started = Process.Start(new ProcessStartInfo(IssueUrl.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            ErrorMessage = "Could not open the browser.";
        }
    }

    [RelayCommand]
    private void NewReport()
    {
        IssueUrl = null;
        ErrorMessage = null;
    }

    private bool Attach(ReportScreenshot screenshot)
    {
        if (ScreenshotCheck.Validate(screenshot) is { } problem)
        {
            ErrorMessage = problem;
            return false;
        }

        Attachments.Add(new AttachmentViewModel(screenshot));
        return true;
    }
}
