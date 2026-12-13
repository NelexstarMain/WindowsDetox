using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Media;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>
/// View-only glue between the navigation rail and the view models: serves pages from DI, maps <see cref="INavigator"/> requests
/// to pages, and mirrors the plugin pages of <see cref="ShellViewModel"/> as extra navigation items. Holds no business logic.
/// </summary>
internal sealed class NavigationBinder
{
    private const string PuzzleOutline = "M5.5 7.5 H8.25 A2.5 2.5 0 1 1 12.25 7.5 H14.5 A2 2 0 0 1 16.5 9.5 V12 A2.5 2.5 0 1 1 16.5 16 V18.5 A2 2 0 0 1 14.5 20.5 H5.5 A2 2 0 0 1 3.5 18.5 V9.5 A2 2 0 0 1 5.5 7.5 Z";

    private readonly NavigationRail _navigation;
    private readonly ShellViewModel _shell;
    private readonly List<Control> _pluginItems = [];

    /// <summary>Creates the binder and connects it to the rail.</summary>
    /// <param name="navigation">The navigation rail.</param>
    /// <param name="shell">Shell view model that owns the plugin pages.</param>
    /// <param name="navigator">Source of programmatic navigation requests.</param>
    /// <param name="pageProvider">Creates pages through DI.</param>
    public NavigationBinder(NavigationRail navigation, ShellViewModel shell, INavigator navigator, DiPageProvider pageProvider)
    {
        _navigation = navigation;
        _shell = shell;
        navigation.PageProvider = pageProvider.GetPage;
        navigator.NavigationRequested += OnNavigationRequested;
        navigator.PluginPageRequested += OnPluginPageRequested;
        shell.PluginPages.CollectionChanged += OnPluginPagesChanged;
        navigation.Navigated += OnNavigated;
        navigation.Loaded += (_, _) =>
        {
            RebuildPluginItems();
            _navigation.Navigate(typeof(DashboardPage));
        };
    }

    private static Type ToType(AppPage page) => page switch
    {
        AppPage.Allowlist or AppPage.Setup => typeof(SetupPage),
        AppPage.AppLimits => typeof(AppLimitsPage),
        AppPage.Plugins => typeof(PluginsPage),
        AppPage.Settings => typeof(SettingsPage),
        _ => typeof(DashboardPage),
    };

    /// <summary>Opens the menu item at <paramref name="index"/>, counted from the top and skipping separators.</summary>
    /// <param name="index">Zero-based index.</param>
    /// <returns><see langword="true"/> when the item exists.</returns>
    public bool OpenMenuItem(int index)
    {
        List<RailItem> items = [.. _navigation.MenuItems.OfType<RailItem>()];
        return index < items.Count && _navigation.Select(items[index]);
    }

    /// <summary>Opens the settings page.</summary>
    /// <returns><see langword="true"/> when it opened.</returns>
    public bool OpenSettings() => _navigation.Navigate(typeof(SettingsPage));

    private void OnNavigated(object? sender, object page) => _shell.CurrentPluginPage = _navigation.SelectedItem?.Contribution;

    private void OnNavigationRequested(object? sender, AppPage page) => _navigation.Navigate(ToType(page));

    // Shows the plugin's first page and selects its rail item; a plugin without a page opens the Plugins page instead.
    private void OnPluginPageRequested(object? sender, string pluginId)
    {
        if (_shell.FindPluginPage(pluginId) is not { } page)
        {
            _navigation.Navigate(typeof(PluginsPage));
            return;
        }

        if (_navigation.MenuItems.OfType<RailItem>().FirstOrDefault(i => i.Contribution?.Key == page.Key) is not { } item || !_navigation.Select(item))
        {
            _navigation.Navigate(typeof(PluginPage));
        }

        _shell.CurrentPluginPage = page;
    }

    private void OnPluginPagesChanged(object? sender, NotifyCollectionChangedEventArgs e) => RebuildPluginItems();

    private void RebuildPluginItems()
    {
        string? openKey = _navigation.SelectedItem?.Contribution?.Key;
        foreach (Control old in _pluginItems)
        {
            _ = _navigation.MenuItems.Remove(old);
        }

        _pluginItems.Clear();
        if (_shell.PluginPages.Count == 0)
        {
            return;
        }

        int index = _navigation.MenuItems.ToList().FindIndex(i => i is RailItem { PageType: { } t } && t == typeof(PluginsPage));
        if (index < 0)
        {
            index = _navigation.MenuItems.Count;
        }

        List<Control> group = [new RailSeparator()];
        foreach (ContributionViewModel page in _shell.PluginPages)
        {
            group.Add(new RailItem
            {
                Label = page.Title,
                Icon = (Control?)PluginPathIcon.TryCreate(page.Icon) ?? new LineIcon { Data = Geometry.Parse(PuzzleOutline) },
                PageType = typeof(PluginPage),
                Contribution = page,
            });
        }

        group.Add(new RailSeparator());
        foreach (Control item in group)
        {
            _pluginItems.Add(item);
            _navigation.MenuItems.Insert(index++, item);
        }

        if (openKey is not null && _pluginItems.OfType<RailItem>().FirstOrDefault(i => i.Contribution?.Key == openKey) is { } reopened)
        {
            _navigation.Restore(reopened);
        }
    }
}

/// <summary>Creates navigation pages from the service provider so they receive their view models by injection.</summary>
/// <param name="services">The application's services.</param>
internal sealed class DiPageProvider(IServiceProvider services)
{
    /// <summary>Gets the page registered for <paramref name="pageType"/>.</summary>
    /// <param name="pageType">The page's type.</param>
    /// <returns>The page, or <see langword="null"/> when none is registered.</returns>
    public object? GetPage(Type pageType) => services.GetService(pageType);
}
