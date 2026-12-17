using Blocker.UI.Controls.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views.Dialogs;

namespace Blocker.UI.Services;

/// <summary>Application dialogs hosted by the main window through the shared <see cref="IDialogService"/>.</summary>
/// <param name="dialogs">Dialog service whose host is the main window.</param>
internal sealed class AppDialogs(IDialogService dialogs) : IAppDialogs
{
    /// <inheritdoc />
    public async Task ShowBreakGlassCodeAsync(string code, CancellationToken cancellationToken)
    {
        DialogResult result;
        do
        {
            // No close button: the dialog returns only when the user confirms, and reopens if it was dismissed another way.
            result = await dialogs.ShowAsync(
                new BreakGlassCodeContent { DataContext = new BreakGlassCodeDialogViewModel(code) },
                "Save your break-glass code",
                "I have saved it",
                string.Empty,
                cancellationToken);
        }
        while (result != DialogResult.Primary);
    }

    /// <inheritdoc />
    public async Task<string?> PromptBreakGlassCodeAsync(CancellationToken cancellationToken)
    {
        BreakGlassPromptDialogViewModel model = new();
        DialogResult result = await dialogs.ShowAsync(
            new BreakGlassPromptContent { DataContext = model },
            "Enter break-glass code",
            "End session",
            "Cancel",
            cancellationToken);
        return result == DialogResult.Primary ? model.Code : null;
    }

    /// <inheritdoc />
    public async Task ShowInstallReportAsync(PluginInstallReport report, CancellationToken cancellationToken)
    {
        _ = await dialogs.ShowAsync(
            new InstallReportContent { DataContext = report },
            report.Succeeded ? "Plugin installed" : "Plugin not installed",
            string.Empty,
            "Close",
            cancellationToken);
    }
}
