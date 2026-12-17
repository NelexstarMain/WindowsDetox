using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Services;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>Main window: hosts the navigation rail, dialogs and snackbars. All behaviour lives in view models and services.</summary>
internal sealed partial class MainWindow : Window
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
        ISnackbarService snackbars,
        INavigator navigator,
        DiPageProvider pageProvider)
    {
        DataContext = viewModel;
        InitializeComponent();
        UpdateBanner.DataContext = updates;
        _binder = new NavigationBinder(RootNavigation, viewModel, navigator, pageProvider);
        _ = new NavigationIndicator(RootNavigation, NavIndicator);
        RootNavigation.Navigated += (_, page) =>
        {
            _currentPage = page;
            if (page is Control control)
            {
                Blocker.UI.Controls.Motion.EnterPage(control);
            }
        };
        AddHandler(KeyDownEvent, OnKeyDown);
        DragArea.PointerPressed += OnDragAreaPressed;
        DragArea.DoubleTapped += OnDragAreaDoubleTapped;

        dialogs.SetHost(RootContentDialog);
        snackbars.SetPresenter(RootSnackbar);
    }

    /// <summary>Gets the binder that wires the rail; kept alive for the window's lifetime.</summary>
    internal NavigationBinder Binder => _binder;

    /// <summary>Takes the shell out of this window for a single-view lifetime (Android, iOS); the window is never shown afterwards.</summary>
    /// <returns>The shell content, with the keyboard shortcuts attached to it.</returns>
    internal Control DetachContent()
    {
        Control content = (Control)Content!;
        Content = null;
        content.DataContext = DataContext;
        RemoveHandler(KeyDownEvent, OnKeyDown);
        DragArea.PointerPressed -= OnDragAreaPressed;
        DragArea.DoubleTapped -= OnDragAreaDoubleTapped;
        content.AddHandler(KeyDownEvent, OnKeyDown);
        return content;
    }

    /// <summary>Gets the navigation rail, for tools that drive the shell.</summary>
    internal NavigationRail Navigation => RootNavigation;

    private static bool InsideDialog(object? element)
    {
        for (Visual? current = element as Visual; current is not null; current = current.GetVisualParent())
        {
            if (current is DialogHost)
            {
                return true;
            }
        }

        return false;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || InsideDialog(e.Source) || AppShortcuts.Resolve(e.Key, e.KeyModifiers) is not { } shortcut)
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

    private void OnDragAreaPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private void OnDragAreaDoubleTapped(object? sender, TappedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
}
