using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.VisualTree;
using Blocker.UI.Controls;

namespace Blocker.UI.Behaviors;

/// <summary>
/// Makes the thumb of a segmented list flow from one segment to the next instead of fading: the list template holds a border named
/// <c>PART_SlideThumb</c> (top left aligned, with a translate transform) that follows the selected item like a drop of ink
/// (<see cref="InkStretch"/>), and the labels it passes turn to its on-colour. Without animations it simply lands.
/// </summary>
internal static class SegmentedSlide
{
    /// <summary>Identifies the <c>SegmentedSlide.IsEnabled</c> attached property.</summary>
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<ListBox, bool>("IsEnabled", typeof(SegmentedSlide));

    private static readonly AttachedProperty<Slide?> SlideProperty =
        AvaloniaProperty.RegisterAttached<ListBox, Slide?>("Slide", typeof(SegmentedSlide));

    static SegmentedSlide() =>
        IsEnabledProperty.Changed.AddClassHandler<ListBox>(static (list, e) => OnIsEnabledChanged(list, e.GetNewValue<bool>()));

    public static bool GetIsEnabled(AvaloniaObject element) => element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(AvaloniaObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(ListBox list, bool enabled)
    {
        if (enabled && list.GetValue(SlideProperty) is null)
        {
            list.SetValue(SlideProperty, new Slide(list));
        }
    }

    private sealed class Slide
    {
        private readonly ListBox _list;
        private readonly InkStretch _ink;
        private readonly InkTint _tint = new();
        private Border? _thumb;
        private bool _shown;

        internal Slide(ListBox list)
        {
            _list = list;
            _ink = new InkStretch(Draw);
            list.SelectionChanged += (_, _) => Move(glide: true);
            list.Loaded += (_, _) => Move(glide: false);
            list.SizeChanged += (_, _) => Move(glide: false);
            list.LayoutUpdated += (_, _) => Retarget();
        }

        private Border? Thumb => _thumb is { } thumb && thumb.IsAttachedToVisualTree()
            ? thumb
            : _thumb = _list.GetVisualDescendants().OfType<Border>().FirstOrDefault(border => border.Name == "PART_SlideThumb");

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

        private void Move(bool glide)
        {
            if (Thumb is not { } thumb)
            {
                return;
            }

            // The colours follow the thumb, so the template's own fade must not run ahead of it.
            foreach (ContentPresenter label in Labels().Select(pair => pair.Label))
            {
                label.Transitions = null;
            }

            if (Target(thumb) is not { } target)
            {
                thumb.Opacity = 0;
                _shown = false;
                _tint.Clear();
                return;
            }

            thumb.Opacity = 1;
            thumb.Height = target.Height;
            ShiftOf(thumb).Y = target.Y;
            if (glide && _shown && Motion.Enabled)
            {
                _ink.Glide(target.Left, target.Right);
                Draw();
            }
            else
            {
                _ink.Snap(target.Left, target.Right);
            }

            _shown = true;
        }

        private void Retarget()
        {
            if (Thumb is { } thumb && Target(thumb) is { } target && (!_shown || !_ink.AimsAt(target.Left, target.Right)))
            {
                Move(_ink.IsMoving);
            }
        }

        private void Draw()
        {
            if (Thumb is not { } thumb)
            {
                return;
            }

            thumb.Width = Math.Max(_ink.End - _ink.Start, 0);
            ShiftOf(thumb).X = _ink.Start;
            Colour(thumb);
        }

        private void Colour(Border thumb)
        {
            if (!_ink.IsMoving || thumb.Parent is not Visual host
                || Brush("Blocker.Text.Secondary") is not { } under || Brush("Blocker.On.Primary.Container") is not { } over)
            {
                _tint.Clear();
                return;
            }

            foreach ((Control item, ContentPresenter label) in Labels())
            {
                if (item.TranslatePoint(default, host) is { } origin)
                {
                    _tint.Set(label, ContentPresenter.ForegroundProperty, InkTint.Mix(under, over, _ink.Coverage(origin.X, origin.X + item.Bounds.Width)));
                }
            }
        }

        private IEnumerable<(Control Item, ContentPresenter Label)> Labels()
        {
            foreach (Control item in _list.GetRealizedContainers())
            {
                if (item.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault(p => p.Name == "PART_ContentPresenter") is { } label)
                {
                    yield return (item, label);
                }
            }
        }

        private Color? Brush(string key) =>
            _list.TryFindResource(key, _list.ActualThemeVariant, out object? value) && value is ISolidColorBrush brush ? brush.Color : null;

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
    }
}
