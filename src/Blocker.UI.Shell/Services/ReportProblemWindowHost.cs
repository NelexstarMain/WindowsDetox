using Avalonia.Controls;
using Blocker.Core.Feedback;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;

namespace Blocker.UI.Services;

/// <summary>Opens the problem report window.</summary>
internal interface IReportProblemWindow
{
    /// <summary>Gets whether reporting is configured in this build.</summary>
    bool IsAvailable { get; }

    /// <summary>Shows the report window, or brings the open one to the front.</summary>
    void Open();
}

/// <summary>
/// Keeps one report window, owned by the main window but not modal: the user can still switch pages and then capture the main window.
/// </summary>
internal sealed class ReportProblemWindowHost(IIssueRelay relay, ReportProblemViewModel viewModel) : IReportProblemWindow
{
    private ReportProblemWindow? _window;

    /// <inheritdoc />
    public bool IsAvailable => relay.IsConfigured;

    /// <inheritdoc />
    public void Open()
    {
        if (_window is not null)
        {
            _window.WindowState = WindowState.Normal;
            _window.Activate();
            return;
        }

        if (viewModel.IsSent)
        {
            viewModel.NewReportCommand.Execute(null);
        }

        ReportProblemWindow window = new(viewModel);
        window.Closed += (_, _) => _window = null;
        _window = window;
        if (MainWindowAccess.Current is { IsLoaded: true } main)
        {
            window.Show(main);
        }
        else
        {
            window.Show();
        }
    }
}
