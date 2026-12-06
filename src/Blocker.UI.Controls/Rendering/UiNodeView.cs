using System.Windows;
using System.Windows.Controls;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Rendering;

/// <summary>
/// Renders a plugin-supplied <see cref="UiNode"/> tree with the Blocker theme. The tree is validated first; an invalid
/// tree produces a small error card instead of the plugin content. Interactions are reported through <see cref="ActionInvoked"/>.
/// </summary>
public sealed class UiNodeView : ContentControl
{
    /// <summary>Identifies the <see cref="Node"/> dependency property.</summary>
    public static readonly DependencyProperty NodeProperty = DependencyProperty.Register(
        nameof(Node), typeof(UiNode), typeof(UiNodeView), new PropertyMetadata(null, OnNodeChanged));

    /// <summary>Identifies the <see cref="IsFlat"/> dependency property.</summary>
    public static readonly DependencyProperty IsFlatProperty = DependencyProperty.Register(
        nameof(IsFlat), typeof(bool), typeof(UiNodeView), new PropertyMetadata(false, OnNodeChanged));

    private readonly TimeGridViewState _timeGridState = new();

    private string? _shownPage;

    /// <summary>Initializes a new instance of the <see cref="UiNodeView"/> class.</summary>
    public UiNodeView()
    {
        IsTabStop = false;
        BlockerTheme.EnsureApplied();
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

    private static void OnNodeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((UiNodeView)d).Rebuild();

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
        FrameworkElement visual = new UiVisualBuilder(action => ActionInvoked?.Invoke(this, action), IsFlat, _timeGridState, arriving).Build(node);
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
