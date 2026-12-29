using Avalonia;
using Avalonia.Automation;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Blocker.UI.Controls;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>An item of the navigation rail: a label with an icon that opens a page (or, for plugins, one contribution of <see cref="PluginPage"/>).</summary>
internal sealed class RailItem : ListBoxItem
{
    private const double IconSlot = 20;
    private const double IconGap = 12;

    /// <summary>Identifies the <see cref="Label"/> property.</summary>
    public static readonly StyledProperty<string?> LabelProperty = AvaloniaProperty.Register<RailItem, string?>(nameof(Label));

    /// <summary>Identifies the <see cref="Icon"/> property.</summary>
    public static readonly StyledProperty<Control?> IconProperty = AvaloniaProperty.Register<RailItem, Control?>(nameof(Icon));

    static RailItem()
    {
        LabelProperty.Changed.AddClassHandler<RailItem>(static (item, _) => item.Rebuild());
        IconProperty.Changed.AddClassHandler<RailItem>(static (item, _) => item.Rebuild());
    }

    /// <summary>Initializes a new instance of the <see cref="RailItem"/> class.</summary>
    public RailItem() => Theme = RailTheme.Find("Blocker.NavItem");

    /// <summary>Gets or sets the text of the item.</summary>
    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    /// <summary>Gets or sets the icon in front of the label.</summary>
    public Control? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <summary>Gets or sets the page type the item opens.</summary>
    public Type? PageType { get; set; }

    /// <summary>Gets or sets the plugin contribution the item shows, or <see langword="null"/> for a built-in page.</summary>
    public ContributionViewModel? Contribution { get; set; }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(ListBoxItem);

    private void Rebuild()
    {
        AutomationProperties.SetName(this, Label);
        StackPanel content = new() { Orientation = Orientation.Horizontal, Spacing = IconGap };
        if (Icon is { } icon)
        {
            content.Children.Add(new Panel { Width = IconSlot, VerticalAlignment = VerticalAlignment.Center, Children = { icon } });
        }

        content.Children.Add(new TextBlock { Text = Label, VerticalAlignment = VerticalAlignment.Center });
        Content = content;
    }
}

/// <summary>A divider between rail items; it can neither be focused nor selected.</summary>
internal sealed class RailSeparator : ListBoxItem
{
    /// <summary>Initializes a new instance of the <see cref="RailSeparator"/> class.</summary>
    public RailSeparator() => Theme = RailTheme.Find("App.RailSeparator");

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(ListBoxItem);
}

internal static class RailTheme
{
    internal static Avalonia.Styling.ControlTheme? Find(string key) =>
        Application.Current is { } app && app.TryGetResource(key, app.ActualThemeVariant, out object? theme) ? theme as Avalonia.Styling.ControlTheme : null;
}

/// <summary>
/// Own navigation rail: a left pane with two lists (the menu items and a footer, only one item of both selected at a time) and the host
/// of the current page. Selecting an item shows its page, created by <see cref="PageProvider"/>, and raises <see cref="Navigated"/>.
/// </summary>
internal sealed class NavigationRail : Grid
{
    /// <summary>Width of the left pane.</summary>
    public const double PaneWidth = 224;

    private readonly ListBox _menu;
    private readonly ListBox _footer;
    private readonly ContentControl _host = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly ContentControl _banner = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly TranslateTransform _underBanner = new();
    private bool _syncing;

    /// <summary>Initializes a new instance of the <see cref="NavigationRail"/> class.</summary>
    public NavigationRail()
    {
        ColumnDefinitions = new ColumnDefinitions($"{PaneWidth},*");
        _menu = CreateList(MenuItems);
        _footer = CreateList(FooterItems);
        _footer.VerticalAlignment = VerticalAlignment.Bottom;
        DockPanel pane = new() { LastChildFill = true, Margin = new Thickness(26, 80, 10, 22), Children = { _footer, _menu } };
        DockPanel.SetDock(_footer, Avalonia.Controls.Dock.Bottom);
        Children.Add(pane);
        ScrollViewer scroller = new() { Content = _host, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        DockPanel.SetDock(_banner, Avalonia.Controls.Dock.Top);
        scroller.RenderTransform = _underBanner;
        _banner.SizeChanged += (_, e) => GlidePage(e.NewSize.Height - e.PreviousSize.Height);
        DockPanel content = new() { LastChildFill = true, Children = { _banner, scroller } };
        SetColumn(content, 1);
        Children.Add(content);
        _menu.SelectionChanged += (_, e) => OnSelectionChanged(e, _menu);
        _footer.SelectionChanged += (_, e) => OnSelectionChanged(e, _footer);
    }

    /// <summary>Gets the items of the upper list (built-in pages, then plugin pages).</summary>
    public AvaloniaList<Control> MenuItems { get; } = [];

    /// <summary>Gets the items of the lower list.</summary>
    public AvaloniaList<Control> FooterItems { get; } = [];

    /// <summary>Gets or sets what is shown above the page, such as the update notice.</summary>
    public object? Banner
    {
        get => _banner.Content;
        set => _banner.Content = value;
    }

    /// <summary>Gets or sets the factory of pages.</summary>
    public Func<Type, object?>? PageProvider { get; set; }

    /// <summary>Gets the selected item, or <see langword="null"/> when none is.</summary>
    public RailItem? SelectedItem => (_menu.SelectedItem ?? _footer.SelectedItem) as RailItem;

    /// <summary>Raised after a page was shown; the argument is the page.</summary>
    public event EventHandler<object>? Navigated;

    /// <summary>Selects the first item that opens <paramref name="pageType"/> and shows its page; without such an item the page is shown with no selection.</summary>
    /// <param name="pageType">Type of the page.</param>
    /// <returns><see langword="true"/> when a page was shown.</returns>
    public bool Navigate(Type pageType)
    {
        RailItem? item = MenuItems.Concat(FooterItems).OfType<RailItem>().FirstOrDefault(i => i.PageType == pageType);
        if (item is not null)
        {
            return Select(item);
        }

        ClearSelection(null);
        return Show(pageType);
    }

    /// <summary>Selects <paramref name="item"/> and shows its page.</summary>
    /// <param name="item">An item of this rail.</param>
    /// <returns><see langword="true"/> when a page was shown.</returns>
    public bool Select(RailItem item)
    {
        ListBox list = MenuItems.Contains(item) ? _menu : _footer;
        if (ReferenceEquals(list.SelectedItem, item))
        {
            return true;
        }

        list.SelectedItem = item;
        return ReferenceEquals(list.SelectedItem, item);
    }

    /// <summary>Marks <paramref name="item"/> as the selected one without showing its page again (the rail was rebuilt around the page that is open).</summary>
    /// <param name="item">An item of this rail.</param>
    public void Restore(RailItem item)
    {
        _syncing = true;
        try
        {
            (MenuItems.Contains(item) ? _menu : _footer).SelectedItem = item;
        }
        finally
        {
            _syncing = false;
        }
    }

    private static ListBox CreateList(IEnumerable<Control> items) => new()
    {
        ItemsSource = items,
        Background = Avalonia.Media.Brushes.Transparent,
        BorderThickness = default,
        Padding = default,
        SelectionMode = SelectionMode.Single,
    };

    private void ClearSelection(ListBox? except)
    {
        _syncing = true;
        try
        {
            foreach (ListBox list in new[] { _menu, _footer }.Where(l => !ReferenceEquals(l, except)))
            {
                list.SelectedItem = null;
            }
        }
        finally
        {
            _syncing = false;
        }
    }

    // The page under the banner was moved by layout at once; it starts where it was and glides there.
    private void GlidePage(double moved)
    {
        if (!IsLoaded || !Motion.Enabled || moved == 0)
        {
            return;
        }

        Motion.Stop(_underBanner, TranslateTransform.YProperty);
        _underBanner.Y -= moved;
        _ = Motion.Follow(_underBanner, TranslateTransform.YProperty, 0, MotionSpring.Fluid);
    }

    private void OnSelectionChanged(SelectionChangedEventArgs e, ListBox changed)
    {
        if (_syncing || e.AddedItems.OfType<RailItem>().FirstOrDefault() is not { PageType: { } type })
        {
            return;
        }

        ClearSelection(changed);
        _ = Show(type);
    }

    private bool Show(Type pageType)
    {
        if (PageProvider?.Invoke(pageType) is not { } page)
        {
            return false;
        }

        _host.Content = page;
        Navigated?.Invoke(this, page);
        return true;
    }
}
