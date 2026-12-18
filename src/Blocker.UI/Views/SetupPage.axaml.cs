using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>
/// Session setup page. Its data context is the <see cref="SetupViewModel"/>; the picker shows the <see cref="AllowlistViewModel"/> and the
/// saved-set row the <see cref="AppSetsViewModel"/>. Code-behind only wires those and handles the tile toggle gestures.
/// </summary>
internal sealed partial class SetupPage : UserControl, IPageShortcuts
{
    /// <summary>Creates the page.</summary>
    /// <param name="viewModel">Session length, passes and summary.</param>
    /// <param name="allowlist">The app picker and domain list.</param>
    /// <param name="sets">The saved app sets.</param>
    public SetupPage(SetupViewModel viewModel, AllowlistViewModel allowlist, AppSetsViewModel sets)
    {
        DataContext = viewModel;
        InitializeComponent();
        PickerHost.DataContext = allowlist;
        SetsHost.DataContext = sets;
        AppTiles.AddHandler(PointerPressedEvent, OnTilePointerPressed, RoutingStrategies.Tunnel);
        AppTiles.AddHandler(KeyDownEvent, OnTileKeyDown, RoutingStrategies.Tunnel);
        AppSearchRow.SizeChanged += (_, e) => StackSelectAllShownBelowSearch(e.NewSize.Width - SelectAllShownButton.DesiredSize.Width < MinSearchBoxWidth);
        SetNameRow.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && e.NewValue is true)
            {
                Dispatcher.UIThread.Post(() => SetNameBox.Focus(), DispatcherPriority.Input);
            }
        };
    }

    private const double MinSearchBoxWidth = 200;

    /// <summary>Gets the title the navigation shows for the page.</summary>
    public string Title => "Session setup";

    /// <inheritdoc />
    public bool Run(AppShortcutKind kind) => kind switch
    {
        AppShortcutKind.StartSession => DataContext is SetupViewModel viewModel && AppShortcuts.Execute(viewModel.StartSessionCommand),
        AppShortcutKind.Refresh => PickerHost.DataContext is AllowlistViewModel allowlist && AppShortcuts.Execute(allowlist.ScanCommand),
        AppShortcutKind.Find => FocusAppSearch(),
        _ => false,
    };

    private void StackSelectAllShownBelowSearch(bool stacked)
    {
        Grid.SetColumnSpan(AppSearchBox, stacked ? 2 : 1);
        Grid.SetRow(SelectAllShownButton, stacked ? 1 : 0);
        Grid.SetColumn(SelectAllShownButton, stacked ? 0 : 1);
        SelectAllShownButton.Margin = stacked ? new Thickness(0, 8, 0, 0) : new Thickness(8, 0, 0, 0);
        SelectAllShownButton.HorizontalAlignment = stacked ? Avalonia.Layout.HorizontalAlignment.Left : Avalonia.Layout.HorizontalAlignment.Stretch;
    }

    private bool FocusAppSearch()
    {
        PickerTabs.SelectedIndex = 0;
        Dispatcher.UIThread.Post(() => AppSearchBox.Focus(), DispatcherPriority.Input);
        return true;
    }

    private static bool Toggle(object? source)
    {
        if (source is Visual visual && visual.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { IsEnabled: true, DataContext: AppEntryViewModel app })
        {
            app.IsSelected = !app.IsSelected;
            return true;
        }

        return false;
    }

    private void OnTilePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(AppTiles).Properties.IsLeftButtonPressed)
        {
            Toggle(e.Source);
        }
    }

    private void OnTileKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Space or Key.Enter && Toggle(e.Source))
        {
            e.Handled = true;
        }
    }
}
