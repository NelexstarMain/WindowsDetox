using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Blocker.UI.Controls;
using Wpf.Ui.Controls;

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

    private readonly NavigationView _navigation;
    private readonly FrameworkElement _pill;
    private NavigationViewItem? _shown;

    /// <summary>Connects the pill to the rail.</summary>
    /// <param name="navigation">The navigation rail.</param>
    /// <param name="pill">The highlight, in the same grid as the rail and drawn below it.</param>
    public NavigationIndicator(NavigationView navigation, FrameworkElement pill)
    {
        _navigation = navigation;
        _pill = pill;
        _pill.Opacity = 0;
        navigation.Navigated += (_, _) => Schedule(animate: true);
        navigation.Loaded += (_, _) => Schedule(animate: false);
        navigation.SizeChanged += (_, _) => Schedule(animate: false);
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

    private void Schedule(bool animate) => _pill.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Update(animate));

    private NavigationViewItem? ActiveItem() =>
        _navigation.MenuItems.Cast<object>().Concat(_navigation.FooterMenuItems.Cast<object>())
            .OfType<NavigationViewItem>()
            .FirstOrDefault(static i => i.IsActive);

    private void Update(bool animate)
    {
        if (ActiveItem() is not { IsLoaded: true, ActualWidth: > 0, ActualHeight: > 0 } item || _pill.Parent is not Visual parent)
        {
            _pill.Opacity = 0;
            _shown = null;
            return;
        }

        Point target = item.TransformToVisual(parent).Transform(default);
        Point shown = _pill.RenderTransform is TranslateTransform current ? new Point(current.X, current.Y) : target;
        bool slide = Slides(shown, target, animate, _shown is not null && !ReferenceEquals(_shown, item), Motion.Enabled);
        _shown = item;
        _pill.Width = item.ActualWidth;
        _pill.Height = item.ActualHeight;
        _pill.Opacity = 1;
        if (!slide)
        {
            _pill.RenderTransform = new TranslateTransform(target.X, target.Y);
            return;
        }

        var glide = new TranslateTransform(target.X, target.Y);
        _pill.RenderTransform = glide;
        glide.BeginAnimation(TranslateTransform.XProperty, Motion.Sprung(shown.X, target.X, Motion.Entrance, hold: true));
        glide.BeginAnimation(TranslateTransform.YProperty, Motion.Sprung(shown.Y, target.Y, Motion.Entrance, hold: true));
    }
}
