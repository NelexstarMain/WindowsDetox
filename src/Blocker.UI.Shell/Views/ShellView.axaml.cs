using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Services;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>
/// The whole shell (navigation rail, pages, dialogs and snackbars) as one view: the content of <see cref="MainWindow"/> on desktops and
/// the single view on phones (ADR 0007). All behaviour lives in view models and services.
/// </summary>
internal sealed partial class ShellView : UserControl
{
    private readonly NavigationBinder _binder;
    private object? _currentPage;
    private TopLevel? _keyboardRoot;

    /// <summary>Creates the shell view.</summary>
    /// <param name="viewModel">Shell view model.</param>
    /// <param name="updates">Update state, shown as a banner above the pages.</param>
    /// <param name="dialogs">Dialog service; its host becomes this view.</param>
    /// <param name="snackbars">Snackbar service; its presenter becomes this view.</param>
    /// <param name="navigator">Navigation requests from view models.</param>
    /// <param name="pageProvider">Creates pages through DI.</param>
    public ShellView(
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

        dialogs.SetHost(RootContentDialog);
        snackbars.SetPresenter(RootSnackbar);
    }

    /// <summary>Gets the binder that wires the rail; kept alive for the view's lifetime.</summary>
    internal NavigationBinder Binder => _binder;

    /// <summary>Gets the navigation rail, for tools that drive the shell.</summary>
    internal NavigationRail Navigation => RootNavigation;

    /// <summary>Gets the strip above the pages that moves the desktop window.</summary>
    internal Border WindowDragArea => DragArea;

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _keyboardRoot = TopLevel.GetTopLevel(this);
        _keyboardRoot?.AddHandler(KeyDownEvent, OnKeyDown);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _keyboardRoot?.RemoveHandler(KeyDownEvent, OnKeyDown);
        _keyboardRoot = null;
        base.OnDetachedFromVisualTree(e);
    }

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
}
