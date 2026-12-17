using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.UI.Controls;

namespace Blocker.UI.Views;

/// <summary>
/// The single highlight behind the active rail item. It sits behind the rail items, ignores the pointer and slides to the newly active item
/// over <see cref="Motion.Normal"/>, starting from where it shows now when a slide is interrupted. It snaps (no slide) when it first
/// appears, when the rail is resized and when Windows has animations switched off. Each move gets a fresh transform, as
/// <see cref="Motion.Enter"/> does, so the renderer always sees a new value.
/// </summary>
internal sealed class NavigationIndicator
{
    private const double MovementTolerance = 0.5;

    private readonly NavigationRail _navigation;
    private readonly Control _pill;
    private RailItem? _shown;
    private Point _target;
    private Size _size;

    /// <summary>Connects the pill to the rail.</summary>
    /// <param name="navigation">The navigation rail.</param>
    /// <param name="pill">The highlight, in the same grid as the rail and drawn below it.</param>
    public NavigationIndicator(NavigationRail navigation, Control pill)
    {
        _navigation = navigation;
        _pill = pill;
        _pill.Opacity = 0;
        navigation.Navigated += (_, _) => Schedule(animate: true);
        navigation.Loaded += (_, _) => Schedule(animate: false);
        navigation.SizeChanged += (_, _) => Schedule(animate: false);
        navigation.LayoutUpdated += (_, _) => Update(animate: false);
    }

    /// <summary>Gets whether the pill slides from <paramref name="shown"/> to <paramref name="target"/> instead of snapping.</summary>
    /// <param name="shown">Where the pill shows now.</param>
    /// <param name="target">Where the active item is.</param>
    /// <param name="animate">Whether the change came from a navigation.</param>
    /// <param name="itemChanged">Whether another item became active.</param>
    /// <param name="motionEnabled">Whether Windows allows animations.</param>
    /// <returns><see langword="true"/> to slide.</returns>
    internal static bool Slides(Point shown, Point target, bool animate, bool itemChanged, bool motionEnabled) =>
        animate && itemChanged && motionEnabled
        && (Math.Abs(shown.X - target.X) > MovementTolerance || Math.Abs(shown.Y - target.Y) > MovementTolerance);

    private void Schedule(bool animate) => Dispatcher.UIThread.Post(() => Update(animate), DispatcherPriority.Loaded);

    private void Update(bool animate)
    {
        if (_navigation.SelectedItem is not { IsEffectivelyVisible: true, Bounds: { Width: > 0, Height: > 0 } } item
            || _pill.GetVisualParent() is not Visual parent
            || item.TranslatePoint(default, parent) is not { } target)
        {
            _pill.Opacity = 0;
            _shown = null;
            return;
        }

        bool itemChanged = _shown is not null && !ReferenceEquals(_shown, item);
        if (ReferenceEquals(_shown, item) && _size == item.Bounds.Size && Math.Abs(_target.X - target.X) <= MovementTolerance && Math.Abs(_target.Y - target.Y) <= MovementTolerance)
        {
            return;
        }

        Point shown = _pill.RenderTransform is TranslateTransform current ? new Point(current.X, current.Y) : target;
        bool slide = Slides(shown, target, animate, itemChanged, Motion.Enabled);
        _shown = item;
        _target = target;
        _size = item.Bounds.Size;
        _pill.Width = item.Bounds.Width;
        _pill.Height = item.Bounds.Height;
        _pill.Opacity = 1;
        if (!slide)
        {
            _pill.RenderTransform = new TranslateTransform(target.X, target.Y);
            return;
        }

        TranslateTransform glide = new(target.X, target.Y);
        _pill.RenderTransform = glide;
        _ = Motion.Sprung(glide, TranslateTransform.XProperty, shown.X, target.X, Motion.Entrance, hold: true);
        _ = Motion.Sprung(glide, TranslateTransform.YProperty, shown.Y, target.Y, Motion.Entrance, hold: true);
    }
}
