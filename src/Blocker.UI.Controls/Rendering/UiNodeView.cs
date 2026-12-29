using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Rendering;

/// <summary>
/// Renders a plugin-supplied <see cref="UiNode"/> tree with the Blocker theme. The tree is validated first; an invalid
/// tree produces a small error card instead of the plugin content. Interactions are reported through <see cref="ActionInvoked"/>.
/// A new tree that arrives while a mouse button is held over the view is drawn once the button is released, so a redraw never
/// replaces the control under a press and swallows its click (live pages such as the forest redraw every second).
/// </summary>
public sealed class UiNodeView : ContentControl
{
    private const double ShadowRoom = 24;

    /// <summary>Identifies the <see cref="Node"/> styled property.</summary>
    public static readonly StyledProperty<UiNode?> NodeProperty = AvaloniaProperty.Register<UiNodeView, UiNode?>(nameof(Node));

    /// <summary>Identifies the <see cref="IsFlat"/> styled property.</summary>
    public static readonly StyledProperty<bool> IsFlatProperty = AvaloniaProperty.Register<UiNodeView, bool>(nameof(IsFlat));

    /// <summary>Identifies the <see cref="HostTitle"/> styled property.</summary>
    public static readonly StyledProperty<string?> HostTitleProperty = AvaloniaProperty.Register<UiNodeView, string?>(nameof(HostTitle));

    /// <summary>Identifies the <see cref="IsGrouped"/> styled property.</summary>
    public static readonly StyledProperty<bool> IsGroupedProperty = AvaloniaProperty.Register<UiNodeView, bool>(nameof(IsGrouped));

    private readonly TimeGridViewState _timeGridState = new();

    private string? _shownPage;
    private CalendarTurn? _calendar;
    private string? _lastAction;
    private bool _rebuildPending;
    private bool _pointerHeld;

    static UiNodeView()
    {
        NodeProperty.Changed.AddClassHandler<UiNodeView>((view, _) => view.RequestRebuild());
        IsFlatProperty.Changed.AddClassHandler<UiNodeView>((view, _) => view.RequestRebuild());
        HostTitleProperty.Changed.AddClassHandler<UiNodeView>((view, _) => view.RequestRebuild());
        IsGroupedProperty.Changed.AddClassHandler<UiNodeView>((view, _) => view.RequestRebuild());
    }

    /// <summary>Initializes a new instance of the <see cref="UiNodeView"/> class.</summary>
    public UiNodeView()
    {
        Focusable = false;
        ClipToBounds = false;
        BlockerTheme.EnsureApplied();
        StrikeSweep.EnsureApplied();
        AddHandler(PointerPressedEvent, (_, _) => _pointerHeld = true, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, (_, _) => ReleasePointer(), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerCaptureLostEvent, (_, _) => ReleasePointer(), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>Raised when the user clicks a button, flips a toggle or submits a form. The argument is the action to deliver to the plugin.</summary>
    public event EventHandler<UiAction>? ActionInvoked;

    /// <summary>Gets or sets the tree to render.</summary>
    public UiNode? Node
    {
        get => GetValue(NodeProperty);
        set => SetValue(NodeProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the tree is drawn flat, for content the host already places on its own surface (dashboard widgets):
    /// <see cref="UiCard"/> renders without border, background and padding, with the header described at <see cref="HostTitle"/>,
    /// and <see cref="UiStatTile"/> without its tile, so nothing is boxed inside the host's surface.
    /// </summary>
    public bool IsFlat
    {
        get => (bool)GetValue(IsFlatProperty);
        set => SetValue(IsFlatProperty, value);
    }

    /// <summary>
    /// Gets or sets the name the host gives a flat <see cref="UiCard"/>. With it the card gets one header row: its own title or that of
    /// its first child, else this name; a leading unlabelled progress bar becomes a ring there and a leading month grid puts its arrows there.
    /// </summary>
    public string? HostTitle
    {
        get => GetValue(HostTitleProperty);
        set => SetValue(HostTitleProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the root's children are drawn as the rows of one iOS grouped list (a settings section): a label with
    /// a control on its right per row, separated by inset hairlines. The host draws the panel around them.
    /// </summary>
    public bool IsGrouped
    {
        get => GetValue(IsGroupedProperty);
        set => SetValue(IsGroupedProperty, value);
    }

    private void ReleasePointer()
    {
        _pointerHeld = false;
        FlushPendingRebuild();
    }

    private void RequestRebuild()
    {
        if (Content is not null && _pointerHeld)
        {
            _rebuildPending = true;
            return;
        }

        _rebuildPending = false;
        Rebuild();
    }

    // Runs after the release has been handled, so the click of the control under the pointer is delivered first.
    private void FlushPendingRebuild()
    {
        if (_rebuildPending)
        {
            Dispatcher.UIThread.Post(RequestRebuild, DispatcherPriority.Background);
        }
    }

    private void Rebuild()
    {
        UiNode? node = Node;
        if (node is null)
        {
            Content = null;
            return;
        }

        UiValidationResult validation = UiTreeValidator.Validate(node);
        if (!validation.IsValid)
        {
            Content = UiVisualBuilder.BuildErrorCard(validation.Errors);
            return;
        }

        bool arriving = Content is null;
        RenderMemory memory = RenderMemory.Of(Content);
        CalendarTurn? previousCalendar = _calendar;
        _calendar = CalendarTurn.Of(node);
        var builder = new UiVisualBuilder(
            action =>
            {
                _lastAction = action.ElementId;
                ActionInvoked?.Invoke(this, action);
            },
            IsFlat,
            HostTitle,
            _timeGridState,
            arriving);
        Control visual = IsGrouped && node is not UiPage ? builder.BuildGrouped(node) : builder.Build(node);
        string? previousPage = _shownPage;
        _shownPage = (node as UiPage)?.Title;
        if (node is UiPage page && page.Title == previousPage && Content is ScrollViewer kept)
        {
            Vector offset = kept.Offset;
            kept.Content = visual;
            kept.UpdateLayout();
            kept.Offset = offset;
            Carry(memory, visual, previousCalendar);
            return;
        }

        Control content = node is UiPage
            ? new ScrollViewer
            {
                Margin = new Thickness(-ShadowRoom),
                Padding = new Thickness(ShadowRoom),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = visual,
            }
            : visual;
        Content = content;
        if (!arriving && (node is not UiPage || (node as UiPage)?.Title == previousPage))
        {
            Carry(memory, visual, previousCalendar);
        }

        if (arriving)
        {
            double rise = IsFlat ? Motion.FlyoutOffset : Motion.ContentOffset;
            if (visual is Panel { Children.Count: > 1 } panel)
            {
                Motion.EnterStaggered(panel.Children.ToList(), rise);
            }
            else
            {
                Motion.Enter(content, rise);
            }
        }
    }

    private void Carry(RenderMemory memory, Control visual, CalendarTurn? previousCalendar)
    {
        memory.CarryInto(visual);
        if (_calendar is not null && previousCalendar is not null)
        {
            _calendar.Play(visual, _calendar.Direction(previousCalendar, _lastAction));
        }
    }
}
