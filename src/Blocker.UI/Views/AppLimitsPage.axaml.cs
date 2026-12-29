using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Blocker.UI.Controls;
using Blocker.UI.Sdk;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>App limits page: wires the view model to the list group headers, the week grid and a status refresh timer that runs while the page is shown.</summary>
internal sealed partial class AppLimitsPage : UserControl, IPageShortcuts
{
    private static readonly TimeSpan StatusInterval = TimeSpan.FromSeconds(15);

    private readonly AppLimitsViewModel _viewModel;
    private readonly DispatcherTimer _statusTimer;
    private readonly HashSet<AppLimitItemViewModel> _watchedItems = [];

    /// <summary>Creates the page.</summary>
    /// <param name="viewModel">Its view model.</param>
    public AppLimitsPage(AppLimitsViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        AppList.ContainerPrepared += (_, e) => ShowGroupHeader(e.Container, e.Index);
        AppList.ContainerIndexChanged += (_, e) => ShowGroupHeader(e.Container, e.NewIndex);
        viewModel.Items.CollectionChanged += OnItemsChanged;
        WatchItems(viewModel.Items);
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppLimitsViewModel.IsWebsitesMode))
            {
                EditorTabs.SelectedIndex = 0;
            }

            if (e.PropertyName is nameof(AppLimitsViewModel.Editing) or nameof(AppLimitsViewModel.EditingSite) && EditorBody.IsEffectivelyVisible)
            {
                Motion.Enter(EditorBody, Motion.FlyoutOffset, Motion.PageFloor);
            }
        };
        _statusTimer = new DispatcherTimer(StatusInterval, DispatcherPriority.Background, OnStatusTick);
        _statusTimer.Stop();
        Loaded += (_, _) =>
        {
            _ = viewModel.RefreshAsync(CancellationToken.None);
            _statusTimer.Start();
        };
        Unloaded += (_, _) => _statusTimer.Stop();
    }

    /// <summary>Gets the title the navigation shows for the page.</summary>
    public string Title => "App limits";

    /// <inheritdoc />
    public bool Run(AppShortcutKind kind) => kind switch
    {
        AppShortcutKind.Save => AppShortcuts.Execute(_viewModel.SaveCommand),
        AppShortcutKind.Refresh => AppShortcuts.Execute(_viewModel.RefreshCommand),
        _ => false,
    };

    private void OnStatusTick(object? sender, EventArgs e) => _ = _viewModel.PollStatusAsync();

    private void OnGridAction(object? sender, UiAction action) => _viewModel.HandleGridAction(action);

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        WatchItems(_viewModel.Items);
        Dispatcher.UIThread.Post(RefreshGroupHeaders, DispatcherPriority.Loaded);
    }

    private void WatchItems(IEnumerable<AppLimitItemViewModel> items)
    {
        foreach (AppLimitItemViewModel item in items)
        {
            if (_watchedItems.Add(item))
            {
                item.PropertyChanged += OnItemChanged;
            }
        }
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppLimitItemViewModel.GroupName))
        {
            Dispatcher.UIThread.Post(RefreshGroupHeaders, DispatcherPriority.Loaded);
        }
    }

    private void RefreshGroupHeaders()
    {
        foreach (Control container in AppList.GetRealizedContainers())
        {
            ShowGroupHeader(container, AppList.IndexFromContainer(container));
        }
    }

    private void ShowGroupHeader(Control? container, int index)
    {
        if (container is ListBoxItem item)
        {
            item.Tag = GroupHeaderAt(index);
        }
    }

    private string? GroupHeaderAt(int index)
    {
        IList<AppLimitItemViewModel> items = _viewModel.Items;
        if (index < 0 || index >= items.Count)
        {
            return null;
        }

        string group = items[index].GroupName;
        return index == 0 || items[index - 1].GroupName != group ? group : null;
    }
}
