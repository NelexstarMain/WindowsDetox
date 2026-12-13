using Avalonia.Controls;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>The problem report window; all behaviour lives in <see cref="ReportProblemViewModel"/>.</summary>
internal sealed partial class ReportProblemWindow : Window
{
    /// <summary>Creates the window.</summary>
    /// <param name="viewModel">The report form.</param>
    public ReportProblemWindow(ReportProblemViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
