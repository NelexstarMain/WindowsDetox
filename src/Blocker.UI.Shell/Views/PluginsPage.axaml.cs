using Avalonia.Controls;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>Plugins page; all behaviour lives in <see cref="PluginsViewModel"/>.</summary>
internal sealed partial class PluginsPage : UserControl, IPageShortcuts
{
    /// <summary>Creates the page.</summary>
    /// <param name="viewModel">Its view model.</param>
    public PluginsPage(PluginsViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }

    /// <inheritdoc />
    public bool Run(AppShortcutKind kind) =>
        kind == AppShortcutKind.Refresh && DataContext is PluginsViewModel viewModel && AppShortcuts.Execute(viewModel.RefreshCommand);
}
