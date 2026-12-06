using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Controls.Services;
using Wpf.Ui.Abstractions;
using Wpf.Ui.Controls;

namespace Blocker.UI.Views;

/// <summary>Main window: hosts the navigation rail, dialogs and snackbars. All behaviour lives in view models and services.</summary>
internal sealed partial class MainWindow : FluentWindow
{
    private readonly NavigationBinder _binder;
    private readonly PageGhost _ghost;
    private System.Windows.FrameworkElement? _currentPage;
    private bool _outgoingFading;

    /// <summary>Creates the window.</summary>
    /// <param name="viewModel">Shell view model.</param>
    /// <param name="updates">Update state, shown as a banner above the pages.</param>
    /// <param name="dialogs">Dialog service; its host becomes this window.</param>
    /// <param name="snackbars">Snackbar service; its presenter becomes this window.</param>
    /// <param name="navigator">Navigation requests from view models.</param>
    /// <param name="pageProvider">Creates pages through DI.</param>
    public MainWindow(
        ShellViewModel viewModel,
        UpdatesViewModel updates,
        IDialogService dialogs,
        Blocker.UI.Controls.Services.ISnackbarService snackbars,
        INavigator navigator,
        INavigationViewPageProvider pageProvider)
    {
        DataContext = viewModel;
        InitializeComponent();
        UpdateBanner.DataContext = updates;
        _ghost = new PageGhost(PageGhostLayer);
        _ = new NavigationIndicator(RootNavigation, NavIndicator);
        RootNavigation.Navigating += (_, _) => _outgoingFading = _ghost.Show(_currentPage);
        RootNavigation.Navigated += (_, e) =>
        {
            if (e.Page is System.Windows.UIElement page)
            {
                _currentPage = page as System.Windows.FrameworkElement;
                Blocker.UI.Controls.Motion.EnterPage(page, _outgoingFading);
            }

            _outgoingFading = false;
        };

        dialogs.SetHost(RootContentDialog);
        snackbars.SetPresenter(RootSnackbar);
        _binder = new NavigationBinder(RootNavigation, viewModel, navigator, pageProvider);
    }

    /// <summary>Gets the binder that wires the rail; kept alive for the window's lifetime.</summary>
    internal NavigationBinder Binder => _binder;
}
