using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Threading;
using Blocker.UI.Controls;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>
/// Lays children out on a grid like an Android home screen: the column count follows the width, rows have a fixed height, each child
/// spans <see cref="ColumnSpanProperty"/> by <see cref="RowSpanProperty"/> cells and is placed at the first free spot (dense, in order).
/// Children slide (and grow or shrink) to their new place on springs whenever the order or a span changes, keeping their speed if the
/// target changes mid-flight; the first layout and a changing window width never animate.
/// One child can be lifted and dragged around while the rest make way around its virtual position; on drop it settles into its slot
/// like glass put down on water. The owner commits the order on drop.
/// </summary>
internal sealed class WidgetGridPanel : Panel
{
    /// <summary>Identifies the <c>ColumnSpan</c> attached property.</summary>
    public static readonly AttachedProperty<int> ColumnSpanProperty =
        AvaloniaProperty.RegisterAttached<WidgetGridPanel, Control, int>("ColumnSpan", 1);

    /// <summary>Identifies the <c>RowSpan</c> attached property.</summary>
    public static readonly AttachedProperty<int> RowSpanProperty =
        AvaloniaProperty.RegisterAttached<WidgetGridPanel, Control, int>("RowSpan", 1);

    /// <summary>Rows kept free at the top left for the session card.</summary>
    public static readonly StyledProperty<int> LeadRowsProperty = AvaloniaProperty.Register<WidgetGridPanel, int>(nameof(LeadRows));

    private const int LiftedZ = 100;
    private const int SettlingZ = 50;
    private const double RestingTilt = 0.8;
    private const double MaxLean = 2.2;
    private const double LiftedShadowBlur = 36;
    private const double LiftedShadowDrop = 16;
    private const double WaveHeight = 7;

    private static readonly TimeSpan WaveDuration = TimeSpan.FromMilliseconds(380);
    private static readonly TimeSpan WaveStep = TimeSpan.FromMilliseconds(55);

    static WidgetGridPanel()
    {
        AffectsParentMeasure<WidgetGridPanel>(ColumnSpanProperty, RowSpanProperty);
        AffectsMeasure<WidgetGridPanel>(LeadRowsProperty);
    }

    private readonly Dictionary<Control, Rect> _rects = [];
    private readonly Dictionary<Control, Glide> _glides = [];
    private readonly HashSet<Control> _raised = [];
    private List<Control> _arranged = [];
    private GridSlot[] _slots = [];
    private List<Control>? _order;
    private Control? _dragged;
    private Point _grab;
    private Point _dragTopLeft;
    private (object Key, Rect From)? _landing;
    private double _width;
    private bool _widthChanged;
    private bool _hasArranged;

    /// <summary>Gets the number of columns of the last layout.</summary>
    public int Columns { get; private set; } = 1;

    /// <summary>Gets or sets the rows kept free at the top left for the session card.</summary>
    public int LeadRows
    {
        get => GetValue(LeadRowsProperty);
        set => SetValue(LeadRowsProperty, value);
    }

    /// <summary>Gets the width of one column of the last layout.</summary>
    public double CellWidth { get; private set; }

    /// <summary>Gets the child that is being dragged, if any.</summary>
    public Control? DraggedChild => _dragged;

    /// <summary>Gets the position the dragged child would take if dropped now, or -1 when nothing is dragged.</summary>
    public int DragIndex => _order is null || _dragged is null ? -1 : _order.IndexOf(_dragged);

    /// <summary>Gets the columns a child spans.</summary>
    /// <param name="element">The child.</param>
    /// <returns>The column span.</returns>
    public static int GetColumnSpan(Control element) => element.GetValue(ColumnSpanProperty);

    /// <summary>Sets the columns a child spans.</summary>
    /// <param name="element">The child.</param>
    /// <param name="value">The column span.</param>
    public static void SetColumnSpan(Control element, int value) => element.SetValue(ColumnSpanProperty, value);

    /// <summary>Gets the rows a child spans.</summary>
    /// <param name="element">The child.</param>
    /// <returns>The row span.</returns>
    public static int GetRowSpan(Control element) => element.GetValue(RowSpanProperty);

    /// <summary>Sets the rows a child spans.</summary>
    /// <param name="element">The child.</param>
    /// <param name="value">The row span.</param>
    public static void SetRowSpan(Control element, int value) => element.SetValue(RowSpanProperty, value);

    /// <summary>Gets the layout slot of a child, without any slide or drag offset.</summary>
    /// <param name="child">The child.</param>
    /// <returns>The slot in the panel's coordinates, or <see langword="null"/> when the child has not been laid out.</returns>
    public Rect? SlotOf(Control child) => _rects.TryGetValue(child, out Rect rect) ? rect : null;

    /// <summary>Gets the child whose slot contains a point (in the current, possibly virtual, order).</summary>
    /// <param name="point">Point in the panel's coordinates.</param>
    /// <returns>The child, or <see langword="null"/> for the gaps and empty space.</returns>
    public Control? ChildAt(Point point)
    {
        for (int i = 0; i < _arranged.Count; i++)
        {
            if (SlotRect(_slots[i]).Contains(point))
            {
                return _arranged[i];
            }
        }

        return null;
    }

    /// <summary>Gets the position of a child in the current, possibly virtual, order.</summary>
    /// <param name="child">The child.</param>
    /// <returns>The index, or -1.</returns>
    public int IndexOfChild(Control child) => _arranged.IndexOf(child);

    /// <summary>Runs one calm wave over the board, from the top left: the sign that the widgets can now be moved.</summary>
    public void Wave()
    {
        if (!Motion.Enabled)
        {
            return;
        }

        foreach (Control child in _arranged.Where(c => c != _dragged))
        {
            Rect slot = _rects.GetValueOrDefault(child);
            int diagonal = (int)Math.Round((slot.X / Math.Max(1, CellWidth + WidgetSpans.Gap)) + (slot.Y / (WidgetSpans.CellHeight + WidgetSpans.Gap)));
            _ = Motion.Tween(TranslateOf(child), TranslateTransform.YProperty, 0, -WaveHeight, WaveDuration, t => Math.Sin(Math.PI * t), delay: WaveStep * diagonal);
        }
    }

    /// <summary>Lifts a child (slightly larger and tilted, with a growing shadow) so it can follow the pointer.</summary>
    /// <param name="child">The child.</param>
    /// <param name="pointer">Pointer position in the panel's coordinates.</param>
    /// <returns><see langword="true"/> when the drag started.</returns>
    public bool BeginDrag(Control child, Point pointer)
    {
        if (_dragged is not null || !_rects.TryGetValue(child, out Rect slot))
        {
            return false;
        }

        // Grab the child where it is drawn now, which differs from its slot while it is still sliding.
        Glide glide = _glides[child];
        TranslateTransform translate = TranslateOf(child);
        Motion.Stop(translate, TranslateTransform.XProperty);
        Motion.Stop(translate, TranslateTransform.YProperty);
        Point shown = new(glide.X + translate.X, glide.Y + translate.Y);
        _dragged = child;
        _order = [.. _arranged];
        _grab = new Point(pointer.X - shown.X, pointer.Y - shown.Y);
        _dragTopLeft = shown;
        ApplyDragOffset(translate, slot);

        _raised.Remove(child);
        child.ZIndex = LiftedZ;
        Lift(child);
        Scale(child, Motion.LiftScale, MotionSpring.Snappy);
        Tilt(child, RestingTilt, MotionSpring.Fluid);
        return true;
    }

    /// <summary>Moves the dragged child with the pointer; it leans into the direction it is carried.</summary>
    /// <param name="pointer">Pointer position in the panel's coordinates.</param>
    public void MoveDrag(Point pointer)
    {
        if (_dragged is null)
        {
            return;
        }

        Point next = new(pointer.X - _grab.X, pointer.Y - _grab.Y);
        Tilt(_dragged, RestingTilt + Math.Clamp((next.X - _dragTopLeft.X) * 0.12, -MaxLean, MaxLean), MotionSpring.Snappy);
        _dragTopLeft = next;
        if (_rects.TryGetValue(_dragged, out Rect slot))
        {
            ApplyDragOffset(TranslateOf(_dragged), slot);
        }
    }

    /// <summary>Moves the dragged child to another position of the virtual order; the other children slide out of the way.</summary>
    /// <param name="index">The new position.</param>
    /// <returns><see langword="true"/> when the order changed.</returns>
    public bool MoveDragTo(int index)
    {
        if (_order is null || _dragged is null)
        {
            return false;
        }

        int from = _order.IndexOf(_dragged);
        index = Math.Clamp(index, 0, _order.Count - 1);
        if (from < 0 || from == index)
        {
            return false;
        }

        _order.RemoveAt(from);
        _order.Insert(index, _dragged);
        InvalidateMeasure();
        return true;
    }

    /// <summary>Drops the dragged child; the child settles into its slot.</summary>
    /// <returns>The position it was dropped at, or -1 when nothing was dragged.</returns>
    public int EndDrag()
    {
        int index = DragIndex;
        ReleaseDrag();
        return index;
    }

    /// <summary>Ends the drag without keeping the virtual order: every child slides back to where it was.</summary>
    public void CancelDrag() => ReleaseDrag();

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? WidgetSpans.SlotWidth(2) : availableSize.Width;
        _widthChanged |= Math.Abs(width - _width) > 0.5;
        _width = width;
        Columns = WidgetGridLayout.ColumnCount(width);
        CellWidth = WidgetGridLayout.CellWidth(width, Columns);

        List<Control> natural = [.. Children];
        if (_dragged is not null && !natural.Contains(_dragged))
        {
            _dragged = null;
            _order = null;
        }

        _arranged = _order is null ? natural : [.. _order.Where(natural.Contains), .. natural.Where(c => !_order.Contains(c))];
        _slots = WidgetGridLayout.PackAround([.. _arranged.Select(c => (GetColumnSpan(c), GetRowSpan(c)))], Columns, LeadRows);
        for (int i = 0; i < _arranged.Count; i++)
        {
            Rect slot = SlotRect(_slots[i]);
            _arranged[i].Measure(slot.Size);
        }

        foreach (Control gone in _rects.Keys.Where(k => !natural.Contains(k)).ToList())
        {
            _rects.Remove(gone);
            _raised.Remove(gone);
            _glides.Remove(gone);
        }

        return new Size(width, WidgetGridLayout.Height(Math.Max(LeadRows, WidgetGridLayout.RowCount(_slots))));
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        bool animate = Motion.Enabled && !_widthChanged;
        for (int i = 0; i < _arranged.Count; i++)
        {
            Control child = _arranged[i];
            Rect slot = SlotRect(_slots[i]);
            bool isNew = !_glides.TryGetValue(child, out Glide? glide);
            bool dropped = isNew && _landing is { } landing && landing.Key == KeyOf(child);
            if (glide is null)
            {
                _glides[child] = glide = new Glide(this);
                glide.JumpTo(dropped ? _landing!.Value.From : slot);
            }

            if (dropped && animate)
            {
                Scale(child, Motion.LiftScale, MotionSpring.Snappy);
                Lift(child);
                Land(child, glide, slot);
                child.Arrange(glide.Shown);
            }
            else if (child == _dragged)
            {
                // The pointer decides where it is drawn; it stays in its slot for layout and is offset by a transform.
                glide.JumpTo(slot);
                child.Arrange(slot);
                ApplyDragOffset(TranslateOf(child), slot);
            }
            else
            {
                if (!animate)
                {
                    glide.JumpTo(slot);
                }
                else if (glide.Goal != slot)
                {
                    _ = glide.Follow(slot, MotionSpring.Fluid);
                }

                child.Arrange(glide.Shown);
            }

            _rects[child] = slot;
            if (dropped)
            {
                _landing = null;
            }
            else if (isNew && !_hasArranged && animate)
            {
                Motion.Rise(child, TranslateOf(child), Motion.FlyoutOffset, Motion.PageFloor, Motion.EntranceDelay(i));
            }
            else if (isNew && _hasArranged && animate)
            {
                _ = Motion.Animate(child, OpacityProperty, 0, 1, Motion.Normal);
                Dispatcher.UIThread.Post(child.BringIntoView, DispatcherPriority.Loaded);
            }
        }

        _hasArranged |= _arranged.Count > 0;
        _landing = null;
        _widthChanged = false;
        return finalSize;
    }

    private static TransformGroup GroupOf(Control child)
    {
        if (child.RenderTransform is TransformGroup { Children.Count: 3 } group && group.Children[0] is ScaleTransform && group.Children[1] is RotateTransform && group.Children[2] is TranslateTransform)
        {
            return group;
        }

        TransformGroup created = new() { Children = { new ScaleTransform(1, 1), new RotateTransform(), new TranslateTransform() } };
        child.RenderTransform = created;
        child.RenderTransformOrigin = RelativePoint.Center;
        return created;
    }

    private static ScaleTransform ScaleOf(Control child) => (ScaleTransform)GroupOf(child).Children[0];

    private static RotateTransform TiltOf(Control child) => (RotateTransform)GroupOf(child).Children[1];

    private static TranslateTransform TranslateOf(Control child) => (TranslateTransform)GroupOf(child).Children[2];

    private Rect SlotRect(GridSlot slot) => new(
        slot.Column * (CellWidth + WidgetSpans.Gap),
        slot.Row * (WidgetSpans.CellHeight + WidgetSpans.Gap),
        (slot.ColumnSpan * CellWidth) + ((slot.ColumnSpan - 1) * WidgetSpans.Gap),
        WidgetSpans.SlotHeight(slot.RowSpan));

    private void ApplyDragOffset(TranslateTransform translate, Rect slot)
    {
        translate.X = _dragTopLeft.X - slot.X;
        translate.Y = _dragTopLeft.Y - slot.Y;
    }

    private static object KeyOf(Control child) => (child as ContentPresenter)?.Content ?? child;

    private static void Lift(Control child)
    {
        if (child.Effect is not DropShadowEffect shadow)
        {
            shadow = new DropShadowEffect { BlurRadius = 8, OffsetX = 0, OffsetY = 2, Opacity = 0, Color = Color.Parse("#1B262B") };
            child.Effect = shadow;
        }

        _ = Motion.Follow(shadow, DropShadowEffect.OpacityProperty, 0.28, MotionSpring.Snappy);
        _ = Motion.Follow(shadow, DropShadowEffect.BlurRadiusProperty, LiftedShadowBlur, MotionSpring.Fluid);
        _ = Motion.Follow(shadow, DropShadowEffect.OffsetYProperty, LiftedShadowDrop, MotionSpring.Fluid);
    }

    private void Land(Control child, Glide glide, Rect slot)
    {
        _raised.Add(child);
        child.ZIndex = SettlingZ;
        Scale(child, 1, MotionSpring.Water);
        Tilt(child, 0, MotionSpring.Water);
        if (child.Effect is DropShadowEffect shadow)
        {
            _ = Motion.Follow(shadow, DropShadowEffect.OpacityProperty, 0, MotionSpring.Water);
            _ = Motion.Follow(shadow, DropShadowEffect.BlurRadiusProperty, 8, MotionSpring.Fluid);
            _ = Motion.Follow(shadow, DropShadowEffect.OffsetYProperty, 2, MotionSpring.Water);
        }

        _ = LandAsync(child, glide.Follow(slot, MotionSpring.Water));
    }

    private static void Scale(Control child, double to, MotionSpring spring)
    {
        ScaleTransform scale = ScaleOf(child);
        _ = Motion.Follow(scale, ScaleTransform.ScaleXProperty, to, spring);
        _ = Motion.Follow(scale, ScaleTransform.ScaleYProperty, to, spring);
    }

    private static void Tilt(Control child, double degrees, MotionSpring spring) =>
        _ = Motion.Follow(TiltOf(child), RotateTransform.AngleProperty, Motion.Enabled ? degrees : 0, spring);

    private async Task LandAsync(Control child, Task settled)
    {
        await settled;
        if (_dragged != child && _raised.Remove(child))
        {
            child.ZIndex = 0;
            child.Effect = null;
        }
    }

    private void ReleaseDrag()
    {
        if (_dragged is not { } child)
        {
            return;
        }

        _dragged = null;
        _order = null;

        TranslateTransform translate = TranslateOf(child);
        Glide glide = _glides[child];
        Rect from = new(_dragTopLeft, glide.Shown.Size);
        glide.JumpTo(from);
        (translate.X, translate.Y) = (0, 0);
        _landing = (KeyOf(child), from);

        InvalidateMeasure();
        Land(child, glide, _rects.GetValueOrDefault(child, from));
    }

    /// <summary>Where a child is drawn: four numbers that follow its slot on springs.</summary>
    private sealed class Glide(WidgetGridPanel owner) : AvaloniaObject
    {
        public static readonly StyledProperty<double> XProperty = AvaloniaProperty.Register<Glide, double>(nameof(X));
        public static readonly StyledProperty<double> YProperty = AvaloniaProperty.Register<Glide, double>(nameof(Y));
        public static readonly StyledProperty<double> WidthProperty = AvaloniaProperty.Register<Glide, double>(nameof(Width));
        public static readonly StyledProperty<double> HeightProperty = AvaloniaProperty.Register<Glide, double>(nameof(Height));

        public double X => GetValue(XProperty);

        public double Y => GetValue(YProperty);

        public double Width => GetValue(WidthProperty);

        public double Height => GetValue(HeightProperty);

        public Rect Goal { get; private set; }

        public Rect Shown => new(X, Y, Math.Max(0, Width), Math.Max(0, Height));

        public void JumpTo(Rect box)
        {
            Goal = box;
            Set(XProperty, box.X);
            Set(YProperty, box.Y);
            Set(WidthProperty, box.Width);
            Set(HeightProperty, box.Height);
        }

        public async Task Follow(Rect box, MotionSpring spring)
        {
            Goal = box;
            Task across = Motion.Follow(this, XProperty, box.X, spring);
            Task down = Motion.Follow(this, YProperty, box.Y, spring);
            Task wide = Motion.Follow(this, WidthProperty, box.Width, MotionSpring.Fluid);
            Task tall = Motion.Follow(this, HeightProperty, box.Height, MotionSpring.Fluid);
            await across;
            await down;
            await wide;
            await tall;
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            owner.InvalidateArrange();
        }

        private void Set(StyledProperty<double> property, double value)
        {
            Motion.Stop(this, property);
            SetValue(property, value);
        }
    }
}
