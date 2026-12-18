using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Blocker.UI.Controls;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>
/// Lays children out on the board's 16 columns: each child sits at <see cref="ColumnProperty"/>, <see cref="RowProperty"/> and covers
/// <see cref="ColumnSpanProperty"/> by <see cref="RowSpanProperty"/> cells. Children slide (and grow or shrink) to their new place with
/// <see cref="Motion.Normal"/> ease-out whenever a cell value changes, continuing from where they are drawn if the target changes
/// mid-flight; the first layout and a changing window width never animate. One child can be lifted and dragged, or resized by its
/// corner, while a <see cref="BoardGrid"/> preview moves the others out of its way; the child follows the pointer smoothly and settles
/// on the cells on release. The owner commits the result.
/// </summary>
internal sealed class WidgetGridPanel : Panel
{
    /// <summary>Identifies the <c>Column</c> attached property.</summary>
    public static readonly AttachedProperty<int> ColumnProperty =
        AvaloniaProperty.RegisterAttached<WidgetGridPanel, Control, int>("Column");

    /// <summary>Identifies the <c>Row</c> attached property.</summary>
    public static readonly AttachedProperty<int> RowProperty =
        AvaloniaProperty.RegisterAttached<WidgetGridPanel, Control, int>("Row");

    /// <summary>Identifies the <c>ColumnSpan</c> attached property.</summary>
    public static readonly AttachedProperty<int> ColumnSpanProperty =
        AvaloniaProperty.RegisterAttached<WidgetGridPanel, Control, int>("ColumnSpan", WidgetSpans.CellsPerLegacyColumn);

    /// <summary>Identifies the <c>RowSpan</c> attached property.</summary>
    public static readonly AttachedProperty<int> RowSpanProperty =
        AvaloniaProperty.RegisterAttached<WidgetGridPanel, Control, int>("RowSpan", WidgetSpans.CellsPerLegacyRow);

    private const int LiftedZ = 100;
    private const int SettlingZ = 50;
    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    static WidgetGridPanel() => AffectsParentMeasure<WidgetGridPanel>(ColumnProperty, RowProperty, ColumnSpanProperty, RowSpanProperty);

    private readonly Dictionary<Control, Rect> _rects = [];
    private readonly ReflowAnimator<Control> _reflow = new(Motion.Normal, Motion.EaseOut);
    private readonly HashSet<Control> _raised = [];
    private readonly Dictionary<Control, string> _ids = [];
    private List<Control> _arranged = [];
    private GridSlot[] _slots = [];
    private BoardGrid? _gestureStart;
    private BoardGrid? _preview;
    private Control? _dragged;
    private Control? _resizing;
    private Point _grab;
    private Point _dragTopLeft;
    private Point _resizeOrigin;
    private Vector _resizeHandleOffset;
    private Rect _resizeFree;
    private double _width;
    private bool _widthChanged;
    private bool _hasArranged;
    private bool _ticking;

    /// <summary>Gets the width of one column of the last layout.</summary>
    public double CellWidth { get; private set; }

    /// <summary>Gets the first column of a child.</summary>
    /// <param name="element">The child.</param>
    /// <returns>The zero-based column.</returns>
    public static int GetColumn(Control element) => element.GetValue(ColumnProperty);

    /// <summary>Sets the first column of a child.</summary>
    /// <param name="element">The child.</param>
    /// <param name="value">The zero-based column.</param>
    public static void SetColumn(Control element, int value) => element.SetValue(ColumnProperty, value);

    /// <summary>Gets the first row of a child.</summary>
    /// <param name="element">The child.</param>
    /// <returns>The zero-based row.</returns>
    public static int GetRow(Control element) => element.GetValue(RowProperty);

    /// <summary>Sets the first row of a child.</summary>
    /// <param name="element">The child.</param>
    /// <param name="value">The zero-based row.</param>
    public static void SetRow(Control element, int value) => element.SetValue(RowProperty, value);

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

    /// <summary>Gets the layout slot of a child, without any slide, drag or free-resize offset.</summary>
    /// <param name="child">The child.</param>
    /// <returns>The slot in the panel's coordinates, or <see langword="null"/> when the child has not been laid out.</returns>
    public Rect? SlotOf(Control child) => _rects.TryGetValue(child, out Rect rect) ? rect : null;

    /// <summary>Lifts a child (slightly larger, with a shadow) so it can follow the pointer.</summary>
    /// <param name="child">The child.</param>
    /// <param name="pointer">Pointer position in the panel's coordinates.</param>
    /// <returns><see langword="true"/> when the drag started.</returns>
    public bool BeginDrag(Control child, Point pointer)
    {
        if (_dragged is not null || _resizing is not null || !_rects.TryGetValue(child, out Rect slot))
        {
            return false;
        }

        // Grab the child where it is drawn now, which differs from its slot while it is still sliding.
        Rect shown = ToRect(_reflow.Current(child, Clock.Elapsed));
        _dragged = child;
        StartGesture();
        _grab = new Point(pointer.X - shown.X, pointer.Y - shown.Y);
        _dragTopLeft = shown.TopLeft;
        ApplyDragOffset(TranslateOf(child), slot);

        _raised.Remove(child);
        child.ZIndex = LiftedZ;
        DropShadowEffect shadow = new() { BlurRadius = 24, OffsetX = 0, OffsetY = 6, Opacity = 0.45, Color = Colors.Black };
        child.Effect = shadow;
        _ = Motion.Animate(shadow, DropShadowEffect.OpacityProperty, 0, shadow.Opacity, Motion.Fast);
        ScaleTransform scale = ScaleOf(child);
        _ = Motion.Animate(scale, ScaleTransform.ScaleXProperty, scale.ScaleX, Motion.LiftScale, Motion.Fast, hold: true);
        _ = Motion.Animate(scale, ScaleTransform.ScaleYProperty, scale.ScaleY, Motion.LiftScale, Motion.Fast, hold: true);
        return true;
    }

    /// <summary>Moves the dragged child with the pointer; the others move out of the way of the cell it would land on.</summary>
    /// <param name="pointer">Pointer position in the panel's coordinates.</param>
    public void MoveDrag(Point pointer)
    {
        if (_dragged is null || _gestureStart is null)
        {
            return;
        }

        _dragTopLeft = new Point(pointer.X - _grab.X, pointer.Y - _grab.Y);
        int column = (int)Math.Round(_dragTopLeft.X / (CellWidth + WidgetSpans.Gap));
        int row = (int)Math.Round(_dragTopLeft.Y / (WidgetSpans.RowUnit + WidgetSpans.Gap));
        string id = _ids[_dragged];
        BoardGrid next = _gestureStart.Clone();
        next.Move(id, column, row);
        if (!next.Placements.SequenceEqual((_preview ?? _gestureStart).Placements))
        {
            _preview = next;
            InvalidateMeasure();
        }

        if (_rects.TryGetValue(_dragged, out Rect slot))
        {
            ApplyDragOffset(TranslateOf(_dragged), slot);
        }
    }

    /// <summary>Drops the dragged child; it settles into its cells.</summary>
    /// <returns>The slot it was dropped on, or <see langword="null"/> when nothing was dragged.</returns>
    public GridSlot? EndDrag()
    {
        GridSlot? slot = _dragged is { } child && _ids.TryGetValue(child, out string? id) ? (_preview ?? _gestureStart)?.SlotOf(id) : null;
        ReleaseGesture();
        return slot;
    }

    /// <summary>Ends the drag without keeping the preview: every child slides back to where it was.</summary>
    public void CancelDrag() => ReleaseGesture();

    /// <summary>Starts resizing a child by its bottom-right corner.</summary>
    /// <param name="child">The child.</param>
    /// <param name="pointer">Pointer position in the panel's coordinates, on the corner handle.</param>
    /// <returns><see langword="true"/> when the resize started.</returns>
    public bool BeginResize(Control child, Point pointer)
    {
        if (_dragged is not null || _resizing is not null || !_rects.TryGetValue(child, out Rect slot))
        {
            return false;
        }

        _resizing = child;
        StartGesture();
        _resizeOrigin = slot.TopLeft;
        _resizeHandleOffset = new Vector(slot.Right - pointer.X, slot.Bottom - pointer.Y);
        _resizeFree = slot;
        _raised.Remove(child);
        child.ZIndex = LiftedZ;
        return true;
    }

    /// <summary>Resizes the child to follow the pointer exactly (within the size limits); the others move out of the way of the cells it would snap to.</summary>
    /// <param name="pointer">Pointer position in the panel's coordinates.</param>
    public void MoveResize(Point pointer)
    {
        if (_resizing is not { } child || _gestureStart is null)
        {
            return;
        }

        GridSlot start = _gestureStart.SlotOf(_ids[child]);
        double width = Math.Clamp(pointer.X + _resizeHandleOffset.X - _resizeOrigin.X, SpanWidth(BoardGrid.MinCols), SpanWidth(BoardGrid.Columns - start.Column));
        double height = Math.Clamp(pointer.Y + _resizeHandleOffset.Y - _resizeOrigin.Y, WidgetGridLayout.Height(BoardGrid.MinRows), WidgetGridLayout.Height(BoardGrid.MaxRows));
        _resizeFree = new Rect(_resizeOrigin.X, _resizeOrigin.Y, width, height);
        int cols = (int)Math.Round((width + WidgetSpans.Gap) / (CellWidth + WidgetSpans.Gap));
        int rows = (int)Math.Round((height + WidgetSpans.Gap) / (WidgetSpans.RowUnit + WidgetSpans.Gap));
        BoardGrid next = _gestureStart.Clone();
        next.Resize(_ids[child], cols, rows);
        if (!next.Placements.SequenceEqual((_preview ?? _gestureStart).Placements))
        {
            _preview = next;
        }

        InvalidateMeasure();
    }

    /// <summary>Ends the resize; the child settles on the cells it snapped to.</summary>
    /// <returns>The slot it snapped to, or <see langword="null"/> when nothing was resized.</returns>
    public GridSlot? EndResize()
    {
        GridSlot? slot = _resizing is { } child && _ids.TryGetValue(child, out string? id) ? (_preview ?? _gestureStart)?.SlotOf(id) : null;
        ReleaseGesture();
        return slot;
    }

    /// <summary>Ends the resize without keeping the preview: every child slides back to where it was.</summary>
    public void CancelResize() => ReleaseGesture();

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? WidgetSpans.SlotWidth(2) : availableSize.Width;
        _widthChanged |= Math.Abs(width - _width) > 0.5;
        _width = width;
        CellWidth = WidgetGridLayout.CellWidth(width);

        List<Control> natural = [.. Children];
        if ((_dragged is not null && !natural.Contains(_dragged)) || (_resizing is not null && !natural.Contains(_resizing)))
        {
            (_dragged, _resizing) = (null, null);
            ClearGesture();
        }

        _arranged = natural;
        _slots = [.. _arranged.Select(SlotFor)];
        for (int i = 0; i < _arranged.Count; i++)
        {
            Size size = _arranged[i] == _resizing ? _resizeFree.Size : SlotRect(_slots[i]).Size;
            _arranged[i].Measure(size);
        }

        foreach (Control gone in _rects.Keys.Where(k => !natural.Contains(k)).ToList())
        {
            _rects.Remove(gone);
            _raised.Remove(gone);
        }

        _reflow.Prune(natural);

        double height = WidgetGridLayout.Height(WidgetGridLayout.RowCount(_slots));
        return new Size(width, _resizing is null ? height : Math.Max(height, _resizeFree.Bottom));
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
            else if (child == _resizing)
            {
                _reflow.Hold(child, ToBox(_resizeFree), now);
                child.Arrange(_resizeFree);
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

    private double SpanWidth(int cols) => (cols * CellWidth) + ((cols - 1) * WidgetSpans.Gap);

    private Rect SlotRect(GridSlot slot) => new(
        slot.Column * (CellWidth + WidgetSpans.Gap),
        slot.Row * (WidgetSpans.RowUnit + WidgetSpans.Gap),
        SpanWidth(slot.ColumnSpan),
        WidgetGridLayout.Height(slot.RowSpan));

    private GridSlot SlotFor(Control child) =>
        _preview is not null && _ids.TryGetValue(child, out string? id) && _preview.Contains(id)
            ? _preview.SlotOf(id)
            : new GridSlot(GetColumn(child), GetRow(child), GetColumnSpan(child), GetRowSpan(child));

    private void StartGesture()
    {
        _ids.Clear();
        for (int i = 0; i < _arranged.Count; i++)
        {
            _ids[_arranged[i]] = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        _gestureStart = new BoardGrid(_arranged.Select((child, i) => (_ids[child], new GridSlot(GetColumn(child), GetRow(child), GetColumnSpan(child), GetRowSpan(child)))));
        _preview = null;
    }

    private void ClearGesture()
    {
        _ids.Clear();
        (_gestureStart, _preview) = (null, null);
    }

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
        foreach (Control child in _raised.Where(c => c != _dragged && c != _resizing))
        {
            child.ZIndex = 0;
        }

        _raised.RemoveWhere(c => c != _dragged && c != _resizing);
    }

    private async Task FadeOutShadow(Control child, DropShadowEffect shadow)
    {
        await Motion.Animate(shadow, DropShadowEffect.OpacityProperty, shadow.Opacity, 0, Motion.Fast, leaving: true, hold: true);
        if (child.Effect == shadow && _dragged != child)
        {
            child.Effect = null;
        }
    }

    private void ReleaseGesture()
    {
        bool wasResize = _resizing is not null;
        if ((_dragged ?? _resizing) is not { } child)
        {
            return;
        }

        (_dragged, _resizing) = (null, null);
        ClearGesture();

        // Stay above the others until the child has settled into its slot (the next arrange slides it from where the pointer left it).
        _raised.Add(child);
        child.ZIndex = SettlingZ;
        if (!wasResize)
        {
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
        }

        InvalidateMeasure();
    }
}
