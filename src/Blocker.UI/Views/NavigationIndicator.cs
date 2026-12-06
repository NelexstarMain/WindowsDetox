using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Blocker.UI.Controls;
using Wpf.Ui.Controls;

namespace Blocker.UI.Views;

/// <summary>
/// The single highlight behind the selected rail item: it sits above the rail, ignores the pointer and slides to the new item with a
/// translate transform over <see cref="Motion.Normal"/>. It snaps (no slide) when it first appears, when layout moves the item, and when
/// Windows has animations switched off.
/// </summary>
internal sealed class NavigationIndicator
{
    private const double MovementTolerance = 0.5;

    private readonly NavigationView _navigation;
    private readonly FrameworkElement _pill;
    private readonly TranslateTransform _shift = new();
    private Point _target;
    private Size _size;
    private bool _placed;

    /// <summary>Connects the pill to the rail.</summary>
    /// <param name="navigation">The navigation rail.</param>
    /// <param name="pill">The highlight element, a child of the same grid as the rail and drawn above it.</param>
    public NavigationIndicator(NavigationView navigation, FrameworkElement pill)
    {
        _navigation = navigation;
        _pill = pill;
        _pill.RenderTransform = _shift;
        _pill.Visibility = Visibility.Collapsed;
        navigation.SelectionChanged += (_, _) => _pill.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Update(animate: true));
        navigation.LayoutUpdated += (_, _) => Update(animate: false);
    }

    /// <summary>Gets whether the pill must travel to reach an item at <paramref name="target"/>.</summary>
    /// <param name="current">Where the pill is heading now.</param>
    /// <param name="target">Where the selected item is.</param>
    /// <returns><see langword="true"/> when the two differ by more than layout rounding.</returns>
    internal static bool NeedsMove(Point current, Point target) =>
        Math.Abs(current.X - target.X) > MovementTolerance || Math.Abs(current.Y - target.Y) > MovementTolerance;

    private void Update(bool animate)
    {
        if (_navigation.SelectedItem is not NavigationViewItem { IsLoaded: true, ActualWidth: > 0, ActualHeight: > 0 } item || !_pill.IsLoaded)
        {
            _pill.Visibility = Visibility.Collapsed;
            _placed = false;
            return;
        }

        Point target = item.TransformToVisual(_pill.Parent as Visual ?? _navigation).Transform(default);
        Size size = new(item.ActualWidth, item.ActualHeight);
        if (_placed && !NeedsMove(_target, target) && size == _size)
        {
            return;
        }

        _pill.Width = size.Width;
        _pill.Height = size.Height;
        bool slide = animate && _placed && Motion.Enabled;
        double fromX = _shift.X;
        double fromY = _shift.Y;
        _target = target;
        _size = size;
        _placed = true;
        _pill.Visibility = Visibility.Visible;
        if (slide)
        {
            _shift.BeginAnimation(TranslateTransform.XProperty, Motion.Animate(fromX, target.X, Motion.Normal, hold: true));
            _shift.BeginAnimation(TranslateTransform.YProperty, Motion.Animate(fromY, target.Y, Motion.Normal, hold: true));
            return;
        }

        _shift.BeginAnimation(TranslateTransform.XProperty, null);
        _shift.BeginAnimation(TranslateTransform.YProperty, null);
        _shift.X = target.X;
        _shift.Y = target.Y;
    }
}
