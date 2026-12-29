using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.UI.Behaviors;
using Blocker.UI.Controls;

namespace Blocker.UI.Views;

/// <summary>
/// The single highlight behind the active rail item. It sits behind the rail items, ignores the pointer and flows to the newly active item
/// like a drop of ink (<see cref="InkStretch"/>): it stretches and thins on the way, and the icons and labels it passes turn to its
/// on-colour as it covers them. It snaps when it first appears, when the rail is resized and when Windows has animations switched off.
/// </summary>
internal sealed class NavigationIndicator
{
    private const double MovementTolerance = 0.5;
    private const double MaxThinning = 12;
    private const double Thinning = 0.12;
    private const double LongestInItems = 2.6;
    private const double CornerRadius = 14;

    private readonly NavigationRail _navigation;
    private readonly Control _pill;
    private readonly InkStretch _ink;
    private readonly InkTint _tint = new();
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
        _ink = new InkStretch(Draw);
        navigation.Navigated += (_, _) => Schedule();
        navigation.Loaded += (_, _) => Schedule();
        navigation.SizeChanged += (_, _) => Schedule();
        navigation.LayoutUpdated += (_, _) => Update();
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

    private void Schedule() => Dispatcher.UIThread.Post(Update, DispatcherPriority.Loaded);

    private void Update()
    {
        if (_navigation.SelectedItem is not { IsEffectivelyVisible: true, Bounds: { Width: > 0, Height: > 0 } } item
            || _pill.GetVisualParent() is not Visual parent
            || item.TranslatePoint(default, parent) is not { } target)
        {
            _pill.Opacity = 0;
            _shown = null;
            _tint.Clear();
            return;
        }

        bool itemChanged = _shown is not null && !ReferenceEquals(_shown, item);
        if (ReferenceEquals(_shown, item) && _size == item.Bounds.Size && Math.Abs(_target.X - target.X) <= MovementTolerance && Math.Abs(_target.Y - target.Y) <= MovementTolerance)
        {
            return;
        }

        // A layout pass may report the new item before the posted navigation does, so another item is what makes it a navigation.
        bool slide = Slides(new Point(_target.X, _ink.Start), target, animate: itemChanged, itemChanged, Motion.Enabled);
        _shown = item;
        _target = target;
        _size = item.Bounds.Size;
        _pill.Opacity = 1;
        _ink.Longest = item.Bounds.Height * LongestInItems;
        if (slide)
        {
            _ink.Glide(target.Y, target.Y + item.Bounds.Height);
            Draw();
        }
        else
        {
            _ink.Snap(target.Y, target.Y + item.Bounds.Height);
        }
    }

    private void Draw()
    {
        double stretch = Math.Max((_ink.End - _ink.Start) - _size.Height, 0);
        double thinning = Math.Min(stretch * Thinning, MaxThinning);
        if (_pill is Border drop)
        {
            drop.CornerRadius = new CornerRadius(CornerRadius + thinning);
        }

        _pill.Width = Math.Max(_size.Width - (2 * thinning), 0);
        _pill.Height = Math.Max(_ink.End - _ink.Start, _size.Height * 0.7);
        _pill.RenderTransform = new TranslateTransform(_target.X + thinning, _ink.Start);
        Colour();
    }

    private void Colour()
    {
        if (!_ink.IsMoving || _pill.GetVisualParent() is not Visual parent
            || Brush("Blocker.Nav.Muted") is not { } muted || Brush("Blocker.Nav.Active") is not { } active)
        {
            _tint.Clear();
            return;
        }

        foreach (RailItem item in _navigation.MenuItems.Concat(_navigation.FooterItems).OfType<RailItem>())
        {
            if (item.TranslatePoint(default, parent) is not { } origin)
            {
                continue;
            }

            double coverage = _ink.Coverage(origin.Y, origin.Y + item.Bounds.Height);
            _tint.Set(item, TextElement.ForegroundProperty, InkTint.Mix(muted, active, coverage));
            if (item.Icon is LineIcon icon)
            {
                _tint.Set(icon, LineIcon.FilledProperty, coverage > 0.5);
            }
        }
    }

    private Color? Brush(string key) =>
        _navigation.TryFindResource(key, _navigation.ActualThemeVariant, out object? value) && value is ISolidColorBrush brush ? brush.Color : null;
}
