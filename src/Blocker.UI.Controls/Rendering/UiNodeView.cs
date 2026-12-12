using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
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
    /// <summary>Identifies the <see cref="Node"/> dependency property.</summary>
    public static readonly DependencyProperty NodeProperty = DependencyProperty.Register(
        nameof(Node), typeof(UiNode), typeof(UiNodeView), new PropertyMetadata(null, OnNodeChanged));

    /// <summary>Identifies the <see cref="IsFlat"/> dependency property.</summary>
    public static readonly DependencyProperty IsFlatProperty = DependencyProperty.Register(
        nameof(IsFlat), typeof(bool), typeof(UiNodeView), new PropertyMetadata(false, OnNodeChanged));

    /// <summary>Identifies the <see cref="IsGrouped"/> dependency property.</summary>
    public static readonly DependencyProperty IsGroupedProperty = DependencyProperty.Register(
        nameof(IsGrouped), typeof(bool), typeof(UiNodeView), new PropertyMetadata(false, OnNodeChanged));

    /// <summary>Identifies the <see cref="Tone"/> dependency property.</summary>
    public static readonly DependencyProperty ToneProperty = DependencyProperty.Register(
        nameof(Tone), typeof(WidgetTone), typeof(UiNodeView), new PropertyMetadata(WidgetTone.None, OnNodeChanged));

    private readonly TimeGridViewState _timeGridState = new();

    private string? _shownPage;
    private bool _rebuildPending;

    /// <summary>Initializes a new instance of the <see cref="UiNodeView"/> class.</summary>
    public UiNodeView()
    {
        IsTabStop = false;
        BlockerTheme.EnsureApplied();
        AddHandler(MouseLeftButtonUpEvent, new MouseButtonEventHandler((_, _) => FlushPendingRebuild()), handledEventsToo: true);
        AddHandler(MouseRightButtonUpEvent, new MouseButtonEventHandler((_, _) => FlushPendingRebuild()), handledEventsToo: true);
        AddHandler(Mouse.LostMouseCaptureEvent, new MouseEventHandler((_, _) => FlushPendingRebuild()), handledEventsToo: true);
        MouseLeave += (_, _) => FlushPendingRebuild();
    }

    /// <summary>Raised when the user clicks a button, flips a toggle or submits a form. The argument is the action to deliver to the plugin.</summary>
    public event EventHandler<UiAction>? ActionInvoked;

    /// <summary>Gets or sets the tree to render.</summary>
    public UiNode? Node
    {
        get => (UiNode?)GetValue(NodeProperty);
        set => SetValue(NodeProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the tree is drawn flat, for content the host already places on its own surface (dashboard widgets):
    /// <see cref="UiCard"/> renders without border, background, padding and header (its title, subtitle and icon are always dropped)
    /// and <see cref="UiStatTile"/> without its tile, so nothing is boxed inside the host's surface.
    /// </summary>
    public bool IsFlat
    {
        get => (bool)GetValue(IsFlatProperty);
        set => SetValue(IsFlatProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the root's children are drawn as the rows of one iOS grouped list (a settings section): a label with
    /// a control on its right per row, rows 52 high and separated by inset hairlines inside one panel.
    /// </summary>
    public bool IsGrouped
    {
        get => (bool)GetValue(IsGroupedProperty);
        set => SetValue(IsGroupedProperty, value);
    }

    /// <summary>Gets or sets the tone of the widget that hosts the tree: its first stat becomes a hero value in this tone's shape.</summary>
    public WidgetTone Tone
    {
        get => (WidgetTone)GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    private static void OnNodeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((UiNodeView)d).RequestRebuild();

    private bool IsPointerHeld =>
        IsMouseCaptureWithin || (IsMouseOver && (Mouse.LeftButton == MouseButtonState.Pressed || Mouse.RightButton == MouseButtonState.Pressed));

    private void RequestRebuild()
    {
        if (Content is not null && IsPointerHeld)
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
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, RequestRebuild);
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
        var builder = new UiVisualBuilder(action => ActionInvoked?.Invoke(this, action), IsFlat, _timeGridState, arriving, Tone);
        FrameworkElement visual = IsGrouped && node is not UiPage ? builder.BuildGrouped(node) : builder.Build(node);
        string? previousPage = _shownPage;
        _shownPage = (node as UiPage)?.Title;
        if (node is UiPage page && page.Title == previousPage && Content is ScrollViewer kept)
        {
            // A redraw of the same page keeps its scroll viewer, so the reader stays where they scrolled to.
            kept.Content = visual;
            return;
        }

        FrameworkElement content = node is UiPage
            ? new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = visual }
            : visual;
        Content = content;
        if (arriving)
        {
            double rise = IsFlat ? Motion.FlyoutOffset : Motion.ContentOffset;
            if (visual is Panel { Children.Count: > 1 } panel)
            {
                Motion.EnterStaggered(panel.Children.Cast<UIElement>().ToList(), rise);
            }
            else
            {
                Motion.Enter(content, rise);
            }
        }
    }
}
