using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Blocker.UI.Controls;

namespace Blocker.UI.Behaviors;

/// <summary>
/// Makes the thumb of a segmented list slide from one segment to the next instead of fading: the list template holds a border named
/// <c>PART_SlideThumb</c> (top left aligned, with a translate transform) that follows the selected item with the Expressive spring.
/// Without animations it simply lands.
/// </summary>
internal static class SegmentedSlide
{
    /// <summary>Identifies the <c>SegmentedSlide.IsEnabled</c> attached property.</summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(SegmentedSlide), new PropertyMetadata(false, OnIsEnabledChanged));

    private static readonly DependencyProperty ProgressProperty = DependencyProperty.RegisterAttached(
        "Progress", typeof(double), typeof(SegmentedSlide), new PropertyMetadata(1.0, (d, _) => Follow((ListBox)d)));

    private static readonly DependencyProperty SlideProperty = DependencyProperty.RegisterAttached(
        "Slide", typeof(Slide), typeof(SegmentedSlide));

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ListBox list && e.NewValue is true)
        {
            list.SetValue(SlideProperty, new Slide(list));
        }
    }

    private static void Follow(ListBox list)
    {
        if (list.GetValue(SlideProperty) is Slide slide)
        {
            slide.Place((double)list.GetValue(ProgressProperty));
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

        private Border? Thumb => _list.Template?.FindName("PART_SlideThumb", _list) as Border;

        private double Progress => (double)_list.GetValue(ProgressProperty);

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
            if (thumb.RenderTransform is TranslateTransform { IsFrozen: false } shift)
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
                || _list.ItemContainerGenerator.ContainerFromIndex(_list.SelectedIndex) is not FrameworkElement { IsLoaded: true } item)
            {
                return null;
            }

            Point origin = item.TransformToAncestor(host).Transform(new Point(0, 0));
            return new Rect(origin.X, origin.Y, item.ActualWidth, item.ActualHeight);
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
            _list.BeginAnimation(ProgressProperty, null);
            _list.SetValue(ProgressProperty, 0.0);
            _list.BeginAnimation(ProgressProperty, Motion.Sprung(0, 1, Motion.Entrance, hold: true));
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
            _list.BeginAnimation(ProgressProperty, null);
            _list.SetValue(ProgressProperty, 1.0);
            Place(1);
        }
    }
}
