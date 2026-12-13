using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Rendering;

/// <summary>
/// View state a <see cref="UiNodeView"/> keeps across re-renders, because every render builds a new element tree: the scroll position of
/// each grid (so the schedule does not jump back to <see cref="UiTimeGrid.ScrollToMinute"/> after a drag) and which popover already took focus.
/// </summary>
internal sealed class TimeGridViewState
{
    /// <summary>Gets the last vertical scroll offset per grid id.</summary>
    public Dictionary<string, double> ScrollOffsets { get; } = [];

    /// <summary>Gets or sets the anchor id of the popover that already focused its first input.</summary>
    public string? PopoverFocusedFor { get; set; }

    /// <summary>Gets the camera yaw in degrees chosen per <see cref="UiScene"/> id.</summary>
    public Dictionary<string, double> SceneYaws { get; } = [];

    /// <summary>Gets or sets the toggle controls of the latest render per <see cref="UiToggle"/> id, reused by the next render.</summary>
    public Dictionary<string, KeptToggle> Toggles { get; set; } = [];
}

/// <summary>A toggle control kept across re-renders, so a state change animates and hover stays instead of starting over.</summary>
/// <param name="Control">The control.</param>
internal sealed record KeptToggle(ToggleButton Control)
{
    /// <summary>Gets or sets whether the host is writing the plugin's state into the control, which is not the user's flip.</summary>
    public bool Settling { get; set; }
}

/// <summary>
/// Host rendering of a <see cref="UiTimeGrid"/>: a day header row, a fixed-height scrolling body (<see cref="TimeGridSurface"/>) and an
/// in-control overlay that carries the popover card, so the popover is part of the element and shows up in bitmap captures.
/// </summary>
internal sealed class TimeGridElement : Grid
{
    private const string DismissIcon = "M19 6.41L17.59 5 12 10.59 6.41 5 5 6.41 10.59 12 5 17.59 6.41 19 12 13.41 17.59 19 19 17.59 13.41 12z";

    private readonly UiTimeGrid _grid;
    private readonly Action<UiAction> _raise;
    private readonly TimeGridViewState _state;
    private readonly TimeGridSurface _surface;
    private readonly ScrollViewer _scroller;
    private readonly Canvas _overlay = new();
    private readonly Border? _card;
    private bool _scrollInitialised;
    private bool _cardPlaced;

    /// <summary>Initializes a new instance of the <see cref="TimeGridElement"/> class.</summary>
    /// <param name="grid">The node to render.</param>
    /// <param name="raise">Receives the actions for the plugin.</param>
    /// <param name="buildPopover">Renders the popover content with the normal builder.</param>
    /// <param name="state">View state shared across re-renders.</param>
    public TimeGridElement(UiTimeGrid grid, Action<UiAction> raise, Func<UiNode, Control> buildPopover, TimeGridViewState state)
    {
        _grid = grid;
        _raise = raise;
        _state = state;
        KeyShortcuts.SetIsScope(this, true);
        AddHandler(KeyDownEvent, OnPreviewKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(TimeGridMath.HeaderHeight) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        Control header = BuildHeader();
        SetRow(header, 0);
        Children.Add(header);

        _surface = new TimeGridSurface(grid, raise);
        _scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Content = _surface,
        };
        _scroller.ScrollChanged += OnScrollChanged;
        SetRow(_scroller, 1);
        Children.Add(_scroller);

        SetRow(_overlay, 0);
        SetRowSpan(_overlay, 2);
        Children.Add(_overlay);

        if (grid.Popover is { } popover && grid.PopoverAnchorId is not null)
        {
            _card = BuildCard(buildPopover(popover));
            _overlay.Children.Add(_card);
            Loaded += OnLoaded;
        }
        else
        {
            state.PopoverFocusedFor = null;
        }

        SizeChanged += (_, _) => PositionPopover();
        AutomationProperties.SetName(this, "Schedule");
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size constraint)
    {
        double available = double.IsFinite(constraint.Height) ? constraint.Height : HostHeightBelowTop();
        double viewport = TimeGridMath.ViewportHeight(available);
        if (_scroller.Height != viewport)
        {
            _scroller.Height = viewport;
        }

        return base.MeasureOverride(constraint);
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        LayoutUpdated += OnLayoutUpdated;
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LayoutUpdated -= OnLayoutUpdated;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        double available = HostHeightBelowTop();
        if (double.IsFinite(available) && TimeGridMath.ViewportHeight(available) != _scroller.Height)
        {
            InvalidateMeasure();
        }
    }

    // A scrolling page measures its content with infinite height, so the grid fills what the outermost scroller shows below its top edge.
    private double HostHeightBelowTop()
    {
        ScrollViewer? host = this.GetVisualAncestors().OfType<ScrollViewer>().LastOrDefault();
        if (host is null || host.Viewport.Height <= 0 || this.TranslatePoint(default, host) is not { } top)
        {
            return double.PositiveInfinity;
        }

        return host.Viewport.Height - (top.Y + host.Offset.Y);
    }

    private static TextBox? FindFirstInput(Visual root) =>
        root.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(box => box is { IsEnabled: true, Focusable: true, IsEffectivelyVisible: true });

    private static Control? TakeSubmit(ILogical node)
    {
        foreach (ILogical child in node.LogicalChildren)
        {
            if (child is Control { Tag: UiVisualBuilder.FormSubmitTag } pinned && pinned.GetLogicalParent() is Panel parent)
            {
                parent.Children.Remove(pinned);
                return pinned;
            }

            if (TakeSubmit(child) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        if (_surface.CancelDrag())
        {
            e.Handled = true;
        }
        else if (_card is not null && _grid.DismissId is { } dismissId)
        {
            _raise(UiAction.Click(dismissId));
            e.Handled = true;
        }
    }

    private Control BuildHeader()
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(TimeGridMath.GutterWidth) });
        for (int i = 0; i < _grid.Days.Count; i++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Button cell = BuildDayButton(_grid.Days[i]);
            SetColumn(cell, i + 1);
            row.Children.Add(cell);
        }

        var border = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Child = row };
        border.BindResource(Border.BorderBrushProperty, "Blocker.Border.Strong");
        return border;
    }

    private Button BuildDayButton(UiTimeGridDay day)
    {
        var label = new TextBlock { Text = day.Label, HorizontalAlignment = HorizontalAlignment.Center, FontSize = 11, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        label.BindResource(Control.ThemeProperty, "Blocker.Text.Caption");
        label.BindResource(TextBlock.ForegroundProperty, day.IsToday ? "Blocker.Text.Primary" : "Blocker.Text.Secondary");

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(label);
        if (day.Number is { } number)
        {
            var text = new TextBlock
            {
                Text = number.ToString(CultureInfo.InvariantCulture),
                FontSize = 18,
                FontWeight = day.IsToday ? FontWeight.SemiBold : FontWeight.Normal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            text.BindResource(TextBlock.ForegroundProperty, "Blocker.Text.Primary");
            var badge = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(17),
                Margin = new Thickness(0, 2, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = text,
            };
            if (day.IsToday)
            {
                badge.BorderThickness = new Thickness(1);
                badge.BindResource(Border.BorderBrushProperty, "Blocker.Accent.Text");
            }

            stack.Children.Add(badge);
        }

        var button = new Button { Content = stack, MinHeight = 0, Padding = new Thickness(0), Margin = new Thickness(2, 2, 2, 4), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        button.BindResource(Control.ThemeProperty, "Blocker.Button.Subtle");
        string name = day.Number is { } n ? day.Label + " " + n.ToString(CultureInfo.InvariantCulture) : day.Label;
        AutomationProperties.SetName(button, name);
        AutomationProperties.SetAutomationId(button, day.Id);
        string id = day.Id;
        button.Click += (_, _) => _raise(UiAction.Click(id));
        return button;
    }

    private Border BuildCard(Control content)
    {
        var scroller = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = content };
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.Children.Add(BuildCloseButton());
        SetRow(scroller, 1);
        layout.Children.Add(scroller);
        if (TakeSubmit(content) is { } submit)
        {
            submit.Margin = new Thickness(0, 14, 0, 0);
            SetRow(submit, 2);
            layout.Children.Add(submit);
        }

        var face = new Border
        {
            Padding = new Thickness(20, 8, 20, 18),
            CornerRadius = new CornerRadius(12),
            Child = layout,
            ClipToBounds = true,
        };
        face.BindResource(Control.ThemeProperty, "Blocker.CardBorder");
        face.BindResource(Border.BackgroundProperty, "Blocker.Bg.Raised");
        face.BindResource(Border.BorderBrushProperty, "Blocker.Border.Strong");
        face.Resources["Blocker.Text.Title"] = CreateHeadingTheme();

        return new Border
        {
            CornerRadius = new CornerRadius(12),
            Child = face,
            Opacity = 0,
            IsHitTestVisible = false,
            BoxShadow = new BoxShadows(new BoxShadow { OffsetX = 0, OffsetY = 8, Blur = 32, Color = Color.FromArgb(128, 0, 0, 0) }),
        };
    }

    private static ControlTheme CreateHeadingTheme()
    {
        var heading = new ControlTheme(typeof(TextBlock));
        heading.Setters.Add(new Setter(TextBlock.FontFamilyProperty, new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension("Blocker.Font.Display")));
        heading.Setters.Add(new Setter(TextBlock.FontSizeProperty, 20.0));
        heading.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeight.SemiBold));
        heading.Setters.Add(new Setter(TextBlock.ForegroundProperty, new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension("Blocker.Text.Primary")));
        heading.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
        return heading;
    }

    private Button BuildCloseButton()
    {
        var close = new Button
        {
            Content = new PathIcon { Data = Geometry.Parse(DismissIcon), Width = 16, Height = 16 },
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            MinHeight = 0,
            MinWidth = 0,
            Padding = new Thickness(6),
            Margin = new Thickness(0, 0, -8, 4),
        };
        ToolTip.SetTip(close, "Close");
        close.BindResource(Control.ThemeProperty, "Blocker.Button.Subtle");
        AutomationProperties.SetName(close, "Close");
        if (_grid.DismissId is { } dismissId)
        {
            close.Click += (_, _) => _raise(UiAction.Click(dismissId));
        }

        return close;
    }

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (!_scrollInitialised)
        {
            if (_scroller.Extent.Height <= 0 || _scroller.Viewport.Height <= 0)
            {
                return;
            }

            _scrollInitialised = true;
            double target = _state.ScrollOffsets.TryGetValue(_grid.Id, out double saved) ? saved : InitialScrollOffset();
            _scroller.Offset = new Vector(0, target);
        }
        else if (e.OffsetDelta.Y != 0)
        {
            _state.ScrollOffsets[_grid.Id] = _scroller.Offset.Y;
        }

        PositionPopover();
    }

    private double InitialScrollOffset() => Math.Max(0, (_grid.ScrollToMinute * TimeGridMath.HourHeight / 60) - 10);

    private void OnLoaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        Dispatcher.UIThread.Post(
            () =>
            {
                PositionPopover();
                FocusFirstInput();
            },
            DispatcherPriority.Loaded);

    private void PositionPopover()
    {
        if (_card is null || _grid.PopoverAnchorId is not { } anchorId || !_surface.IsLaidOut || _overlay.Bounds.Width <= 0)
        {
            return;
        }

        double boundsWidth = _overlay.Bounds.Width;
        double boundsHeight = _overlay.Bounds.Height;
        double width = Math.Min(TimeGridMath.PopoverMaxWidth, boundsWidth - (2 * TimeGridMath.PopoverMargin));
        if (width <= 0)
        {
            return;
        }

        _card.Width = width;
        _card.MaxHeight = Math.Max(0, boundsHeight - (2 * TimeGridMath.PopoverMargin));
        _card.Measure(new Size(width, _card.MaxHeight));
        Size size = _card.DesiredSize;

        PopoverPosition position = _surface.AnchorRect(anchorId) is { } anchor
            ? TimeGridMath.PlacePopover(anchor with { Y = anchor.Y + TimeGridMath.HeaderHeight - _scroller.Offset.Y }, size.Width, size.Height, boundsWidth, boundsHeight)
            : TimeGridMath.CenterPopover(size.Width, size.Height, boundsWidth, boundsHeight);
        Canvas.SetLeft(_card, position.X);
        Canvas.SetTop(_card, position.Y);
        _card.Opacity = 1;
        _card.IsHitTestVisible = true;
        _cardPlaced = true;
    }

    private void FocusFirstInput()
    {
        if (_card is null || _grid.PopoverAnchorId is not { } anchorId || _state.PopoverFocusedFor == anchorId || !_cardPlaced)
        {
            return;
        }

        _card.UpdateLayout();
        if (FindFirstInput(_card) is { } input)
        {
            _state.PopoverFocusedFor = anchorId;
            input.Focus();
            input.SelectAll();
        }
    }
}

/// <summary>Resource helpers shared by the time grid visuals.</summary>
internal static class TimeGridResources
{
    /// <summary>Keeps <paramref name="property"/> bound to the theme resource <paramref name="key"/>, like a WPF dynamic resource reference.</summary>
    /// <param name="control">The control that owns the property.</param>
    /// <param name="property">The property to bind.</param>
    /// <param name="key">The resource key.</param>
    public static void BindResource(this Control control, AvaloniaProperty property, string key) =>
        control.Bind(property, control.GetResourceObservable(key));

    /// <summary>Finds a brush resource for the control's current theme variant.</summary>
    /// <param name="control">The control to look up from.</param>
    /// <param name="key">The resource key.</param>
    /// <param name="fallback">The brush when the resource is missing.</param>
    /// <returns>The brush.</returns>
    public static IBrush FindBrush(this Control control, string key, IBrush fallback) =>
        control.TryFindResource(key, control.ActualThemeVariant, out object? value) && value is IBrush brush ? brush : fallback;
}
