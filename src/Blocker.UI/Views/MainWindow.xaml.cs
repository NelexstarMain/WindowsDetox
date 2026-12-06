using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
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
    private object? _currentPage;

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
        _ = new NavigationIndicator(RootNavigation, NavIndicator);
        RootNavigation.Navigated += (_, e) =>
        {
            _currentPage = e.Page;
            if (e.Page is System.Windows.UIElement page)
            {
                Blocker.UI.Controls.Motion.EnterPage(page);
            }
        };
        KeyDown += OnKeyDown;

        dialogs.SetHost(RootContentDialog);
        snackbars.SetPresenter(RootSnackbar);
        _binder = new NavigationBinder(RootNavigation, viewModel, navigator, pageProvider);
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled || InsideDialog(e.OriginalSource as DependencyObject) || AppShortcuts.Resolve(e.Key, Keyboard.Modifiers) is not { } shortcut)
        {
            return;
        }

        e.Handled = shortcut.Kind switch
        {
            AppShortcutKind.OpenMenuItem => _binder.OpenMenuItem(shortcut.MenuIndex),
            AppShortcutKind.OpenSettings => _binder.OpenSettings(),
            _ => _currentPage is IPageShortcuts page && page.Run(shortcut.Kind),
        };
    }

    private static bool InsideDialog(DependencyObject? element)
    {
        for (DependencyObject? current = element; current is not null; current = current is Visual ? VisualTreeHelper.GetParent(current) : null)
        {
            if (current is ContentDialog)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the binder that wires the rail; kept alive for the window's lifetime.</summary>
    internal NavigationBinder Binder => _binder;
}
