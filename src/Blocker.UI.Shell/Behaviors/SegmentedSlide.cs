using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Blocker.UI.Controls;
using Avalonia.VisualTree;

namespace Blocker.UI.Behaviors;

/// <summary>
/// Makes the thumb of a segmented list slide from one segment to the next instead of fading: the list template holds a border named
/// <c>PART_SlideThumb</c> (top left aligned, with a translate transform) that follows the selected item with the Expressive spring.
/// Without animations it simply lands.
/// </summary>
internal static class SegmentedSlide
{
    /// <summary>Identifies the <c>SegmentedSlide.IsEnabled</c> attached property.</summary>
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<ListBox, bool>("IsEnabled", typeof(SegmentedSlide));

    private static readonly AttachedProperty<double> ProgressProperty =
        AvaloniaProperty.RegisterAttached<ListBox, double>("Progress", typeof(SegmentedSlide), 1.0);

    private static readonly AttachedProperty<Slide?> SlideProperty =
        AvaloniaProperty.RegisterAttached<ListBox, Slide?>("Slide", typeof(SegmentedSlide));

    static SegmentedSlide()
    {
        IsEnabledProperty.Changed.AddClassHandler<ListBox>(static (list, e) => OnIsEnabledChanged(list, e.GetNewValue<bool>()));
        ProgressProperty.Changed.AddClassHandler<ListBox>(static (list, _) => Follow(list));
    }

    public static bool GetIsEnabled(AvaloniaObject element) => element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(AvaloniaObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(ListBox list, bool enabled)
    {
        if (enabled && list.GetValue(SlideProperty) is null)
        {
            list.SetValue(SlideProperty, new Slide(list));
        }
    }

    private static void Follow(ListBox list)
    {
        if (list.GetValue(SlideProperty) is { } slide)
        {
            slide.Place(list.GetValue(ProgressProperty));
        }
    }

    private sealed class Slide
    {
        private readonly ListBox _list;
        private Rect _from;
        private bool _shown;

        internal Slide(ListBox list)
        {
            _list = list;
            list.SelectionChanged += (_, _) => Begin();
            list.Loaded += (_, _) => Snap();
            list.SizeChanged += (_, _) => Snap();
            list.LayoutUpdated += (_, _) => Retarget();
        }

        private Border? Thumb => _list.GetVisualDescendants().OfType<Border>().FirstOrDefault(border => border.Name == "PART_SlideThumb");

        private double Progress => _list.GetValue(ProgressProperty);

        internal void Place(double progress)
        {
            if (Thumb is not { } thumb)
            {
                return;
            }

            TranslateTransform shift = ShiftOf(thumb);
            if (Target(thumb) is not { } target)
            {
                thumb.Opacity = 0;
                _shown = false;
                return;
            }

            Rect from = _shown && progress < 1 ? _from : target;
            thumb.Opacity = 1;
            thumb.Width = Math.Max(Lerp(from.Width, target.Width, progress), 0);
            thumb.Height = target.Height;
            shift.X = Lerp(from.X, target.X, progress);
            shift.Y = Lerp(from.Y, target.Y, progress);
            _shown = true;
        }

        private static TranslateTransform ShiftOf(Border thumb)
        {
            if (thumb.RenderTransform is TranslateTransform shift)
            {
                return shift;
            }

            TranslateTransform created = new();
            thumb.RenderTransform = created;
            return created;
        }

        private static double Lerp(double from, double to, double progress) => from + ((to - from) * progress);

        private Rect? Target(Border thumb)
        {
            if (thumb.Parent is not Visual host || _list.SelectedIndex < 0
                || _list.ContainerFromIndex(_list.SelectedIndex) is not Control { IsEffectivelyVisible: true, Bounds: { Width: > 0 } } item
                || item.TranslatePoint(default, host) is not { } origin)
            {
                return null;
            }

            return new Rect(origin.X, origin.Y, item.Bounds.Width, item.Bounds.Height);
        }

        private void Begin()
        {
            if (!_shown || !Motion.Enabled || Thumb is not { } thumb)
            {
                Snap();
                return;
            }

            TranslateTransform shift = ShiftOf(thumb);
            _from = new Rect(shift.X, shift.Y, thumb.Width, thumb.Height);
            Motion.Stop(_list, ProgressProperty);
            _list.SetValue(ProgressProperty, 0.0);
            _ = Motion.Sprung(_list, ProgressProperty, 0, 1, Motion.Entrance, hold: true);
        }

        private void Retarget()
        {
            if (!_shown || Progress < 1)
            {
                Place(Progress);
            }
        }

        private void Snap()
        {
            Motion.Stop(_list, ProgressProperty);
            _list.SetValue(ProgressProperty, 1.0);
            Place(1);
        }
    }
}
