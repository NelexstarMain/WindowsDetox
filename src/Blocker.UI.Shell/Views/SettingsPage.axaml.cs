using Avalonia.Controls;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>Settings page; all behaviour lives in <see cref="SettingsViewModel"/>.</summary>
internal sealed partial class SettingsPage : UserControl
{
    /// <summary>Creates the page.</summary>
    /// <param name="viewModel">Its view model.</param>
    /// <param name="updates">View model of the Updates section.</param>
    public SettingsPage(SettingsViewModel viewModel, UpdatesViewModel updates)
    {
        DataContext = viewModel;
        InitializeComponent();
        UpdatesSection.DataContext = updates;
    }
}
