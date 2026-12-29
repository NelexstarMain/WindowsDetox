using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Blocker.UI.Controls;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>
/// Lays children out on a grid like an Android home screen: the column count follows the width, rows have a fixed height, each child
/// spans <see cref="ColumnSpanProperty"/> by <see cref="RowSpanProperty"/> cells and is placed at the first free spot (dense, in order).
/// Children slide (and grow or shrink) to their new place with <see cref="Motion.Normal"/> ease-out whenever the order or a span changes,
/// continuing from where they are drawn if the target changes mid-flight; the first layout and a changing window width never animate.
/// One child can be lifted and dragged around while the rest reflow around its virtual position and settles into its slot on drop;
/// the owner commits the order on drop.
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
    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    static WidgetGridPanel()
    {
        AffectsParentMeasure<WidgetGridPanel>(ColumnSpanProperty, RowSpanProperty);
        AffectsMeasure<WidgetGridPanel>(LeadRowsProperty);
    }

    private readonly Dictionary<Control, Rect> _rects = [];
    private readonly ReflowAnimator<Control> _reflow = new(Motion.Normal, Motion.EaseOut);
    private readonly HashSet<Control> _raised = [];
    private List<Control> _arranged = [];
    private GridSlot[] _slots = [];
    private List<Control>? _order;
    private Control? _dragged;
    private Point _grab;
    private Point _dragTopLeft;
    private double _width;
    private bool _widthChanged;
    private bool _hasArranged;
    private bool _ticking;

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

    /// <summary>Lifts a child (slightly larger, with a shadow) so it can follow the pointer.</summary>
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
        Rect shown = ToRect(_reflow.Current(child, Clock.Elapsed));
        _dragged = child;
        _order = [.. _arranged];
        _grab = new Point(pointer.X - shown.X, pointer.Y - shown.Y);
        _dragTopLeft = shown.TopLeft;
        ApplyDragOffset(TranslateOf(child), slot);

        _raised.Remove(child);
        child.ZIndex = LiftedZ;
        DropShadowEffect shadow = new() { BlurRadius = 24, OffsetX = 0, OffsetY = 6, Opacity = 0.22, Color = Color.Parse("#1B262B") };
        child.Effect = shadow;
        _ = Motion.Animate(shadow, DropShadowEffect.OpacityProperty, 0, shadow.Opacity, Motion.Fast);
        ScaleTransform scale = ScaleOf(child);
        _ = Motion.Animate(scale, ScaleTransform.ScaleXProperty, scale.ScaleX, Motion.LiftScale, Motion.Fast, hold: true);
        _ = Motion.Animate(scale, ScaleTransform.ScaleYProperty, scale.ScaleY, Motion.LiftScale, Motion.Fast, hold: true);
        return true;
    }

    /// <summary>Moves the dragged child with the pointer.</summary>
    /// <param name="pointer">Pointer position in the panel's coordinates.</param>
    public void MoveDrag(Point pointer)
    {
        if (_dragged is null)
        {
            return;
        }

        _dragTopLeft = new Point(pointer.X - _grab.X, pointer.Y - _grab.Y);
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
        }

        _reflow.Prune(natural);

        return new Size(width, WidgetGridLayout.Height(Math.Max(LeadRows, WidgetGridLayout.RowCount(_slots))));
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        TimeSpan now = Clock.Elapsed;
        bool animate = Motion.Enabled && !_widthChanged;
        for (int i = 0; i < _arranged.Count; i++)
        {
            Control child = _arranged[i];
            Rect slot = SlotRect(_slots[i]);
            bool isNew = !_reflow.Contains(child);
            if (child == _dragged)
            {
                // The pointer decides where it is drawn; it stays in its slot for layout and is offset by a transform.
                _reflow.Hold(child, new Box(_dragTopLeft.X, _dragTopLeft.Y, slot.Width, slot.Height), now);
                child.Arrange(slot);
                ApplyDragOffset(TranslateOf(child), slot);
            }
            else
            {
                child.Arrange(ToRect(_reflow.Retarget(child, ToBox(slot), now, animate)));
            }

            _rects[child] = slot;
            if (isNew && !_hasArranged && animate)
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
        _widthChanged = false;
        if (!_reflow.IsAnimating(now))
        {
            LowerSettled();
        }
        else if (!_ticking)
        {
            _ticking = true;
            RequestFrame();
        }

        return finalSize;
    }

    private static Box ToBox(Rect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    private static Rect ToRect(Box box) => new(box.X, box.Y, box.Width, box.Height);

    private static TransformGroup GroupOf(Control child)
    {
        if (child.RenderTransform is TransformGroup { Children.Count: 2 } group && group.Children[0] is ScaleTransform && group.Children[1] is TranslateTransform)
        {
            return group;
        }

        TransformGroup created = new() { Children = { new ScaleTransform(1, 1), new TranslateTransform() } };
        child.RenderTransform = created;
        child.RenderTransformOrigin = RelativePoint.Center;
        return created;
    }

    private static ScaleTransform ScaleOf(Control child) => (ScaleTransform)GroupOf(child).Children[0];

    private static TranslateTransform TranslateOf(Control child) => (TranslateTransform)GroupOf(child).Children[1];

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

    private void RequestFrame()
    {
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            top.RequestAnimationFrame(OnFrame);
        }
        else
        {
            Dispatcher.UIThread.Post(() => OnFrame(Clock.Elapsed), DispatcherPriority.Render);
        }
    }

    /// <summary>Re-arranges every frame while something slides; when it has settled, draws the exact end state once more and lowers the dropped child.</summary>
    private void OnFrame(TimeSpan frameTime)
    {
        if (!_reflow.IsAnimating(Clock.Elapsed))
        {
            _ticking = false;
            LowerSettled();
        }
        else
        {
            RequestFrame();
        }

        InvalidateArrange();
    }

    private void LowerSettled()
    {
        foreach (Control child in _raised.Where(c => c != _dragged))
        {
            child.ZIndex = 0;
        }

        _raised.RemoveWhere(c => c != _dragged);
    }

    private async Task FadeOutShadow(Control child, DropShadowEffect shadow)
    {
        await Motion.Animate(shadow, DropShadowEffect.OpacityProperty, shadow.Opacity, 0, Motion.Fast, leaving: true, hold: true);
        if (child.Effect == shadow && _dragged != child)
        {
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

        // Stay above the others until the child has settled into its slot (the next arrange slides it from where the pointer left it).
        _raised.Add(child);
        child.ZIndex = SettlingZ;
        TranslateTransform translate = TranslateOf(child);
        (translate.X, translate.Y) = (0, 0);

        ScaleTransform scale = ScaleOf(child);
        (double x, double y) = (scale.ScaleX, scale.ScaleY);
        (scale.ScaleX, scale.ScaleY) = (1, 1);
        _ = Motion.Animate(scale, ScaleTransform.ScaleXProperty, x, 1, Motion.Fast);
        _ = Motion.Animate(scale, ScaleTransform.ScaleYProperty, y, 1, Motion.Fast);

        if (child.Effect is DropShadowEffect shadow)
        {
            _ = FadeOutShadow(child, shadow);
        }

        InvalidateMeasure();
    }
}
