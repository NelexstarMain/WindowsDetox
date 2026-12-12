using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Rendering;

/// <summary>
/// The 24-hour body of a <see cref="UiTimeGrid"/>: draws the hour ruler and day separators itself, hosts one lightweight element per
/// block and runs the pointer gestures (create, move, resize, click). The blocks never take hit-testing: all pointer logic is geometric
/// and lives in <see cref="TimeGridGesture"/>, so dragging allocates nothing per mouse move.
/// </summary>
internal sealed class TimeGridSurface : Panel
{
    private static readonly TimeSpan RevertDelay = TimeSpan.FromMilliseconds(500);
    private static readonly Effect RaisedShadow = CreateShadow();

    private readonly UiTimeGrid _grid;
    private readonly Action<UiAction> _raise;
    private readonly ColumnSlot[] _slots;
    private readonly BlockVisual[] _blocks;
    private readonly RectD[] _rects;
    private readonly GhostVisual _pendingGhost = new();
    private readonly GhostVisual _dragGhost = new();
    private readonly NowLineVisual _nowLine = new();
    private readonly int _todayColumn;
    private readonly TimeSlot? _pendingSlot;
    private bool _focusingFromPointer;

    private TimeGridGeometry _geometry;
    private TimeGridGesture? _gesture;
    private int _gestureBlock = -1;
    private int _previewBlock = -1;
    private RectD _previewRect;
    private RectD _dragGhostRect;
    private bool _dragGhostVisible;
    private DispatcherTimer? _revertTimer;
    private FormattedText[]? _hourLabels;

    /// <summary>Initializes a new instance of the <see cref="TimeGridSurface"/> class.</summary>
    /// <param name="grid">The node to draw.</param>
    /// <param name="raise">Receives the actions for the plugin.</param>
    public TimeGridSurface(UiTimeGrid grid, Action<UiAction> raise)
    {
        _grid = grid;
        _raise = raise;
        _slots = TimeGridMath.PackColumns(grid.Events);
        _blocks = new BlockVisual[grid.Events.Count];
        _rects = new RectD[grid.Events.Count];
        _todayColumn = grid.Days.ToList().FindIndex(d => d.IsToday);
        if (grid is { PendingDay: { } day, PendingStartMinute: { } start, PendingEndMinute: { } end } && day < grid.Days.Count && start < end)
        {
            _pendingSlot = new TimeSlot(day, start, end);
        }

        Focusable = true;
        FocusVisualStyle = null;
        RequestBringIntoView += OnRequestBringIntoView;
        AutomationProperties.SetName(this, "Schedule");

        for (int i = 0; i < _blocks.Length; i++)
        {
            _blocks[i] = new BlockVisual(grid.Events[i], RaisedShadow);
            Children.Add(_blocks[i]);
        }

        SetZIndex(_nowLine, 20);
        SetZIndex(_pendingGhost, 30);
        SetZIndex(_dragGhost, 30);
        Children.Add(_nowLine);
        Children.Add(_pendingGhost);
        Children.Add(_dragGhost);
        _pendingGhost.Visibility = _pendingSlot is null ? Visibility.Collapsed : Visibility.Visible;
        if (_pendingSlot is { } pending)
        {
            _pendingGhost.SetTime(TimeGridMath.FormatRange(pending.Start, pending.End));
        }

        _dragGhost.Visibility = Visibility.Collapsed;
        _nowLine.Visibility = _todayColumn >= 0 && grid.NowMinute is not null ? Visibility.Visible : Visibility.Collapsed;
        Unloaded += (_, _) => _revertTimer?.Stop();
    }

    /// <summary>Gets whether the surface has been laid out (anchors can be resolved).</summary>
    public bool IsLaidOut => _geometry.ColumnsWidth > 0;

    /// <summary>Finds the rectangle of a popover anchor in surface coordinates.</summary>
    /// <param name="anchorId">A block id, or the grid id for the pending new block.</param>
    /// <returns>The rectangle, or <see langword="null"/> when no such block exists.</returns>
    public RectD? AnchorRect(string anchorId)
    {
        if (anchorId == _grid.Id)
        {
            return _pendingSlot is { } pending ? TimeGridMath.BlockRect(_geometry, pending, 0, 1) : null;
        }

        for (int i = 0; i < _rects.Length; i++)
        {
            if (_grid.Events[i].Id == anchorId)
            {
                return _rects[i];
            }
        }

        return null;
    }

    /// <summary>Cancels a running drag (Escape) and restores the layout.</summary>
    /// <returns><see langword="true"/> when a gesture was running.</returns>
    public bool CancelDrag()
    {
        if (_gesture is null)
        {
            return false;
        }

        _gesture = null;
        ReleaseMouseCapture();
        ResetPreview();
        return true;
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsFinite(availableSize.Width) ? availableSize.Width : 700;
        UpdateGeometry(width);
        for (int i = 0; i < _blocks.Length; i++)
        {
            RectD rect = RectFor(i);
            _blocks[i].Prepare(rect.Height, rect.Width);
            _blocks[i].Measure(new Size(rect.Width, rect.Height));
        }

        MeasureGhost(_pendingGhost, _pendingSlot is { } pending ? TimeGridMath.BlockRect(_geometry, pending, 0, 1) : default);
        MeasureGhost(_dragGhost, _dragGhostRect);
        _nowLine.Measure(new Size(_geometry.ColumnWidth, NowLineVisual.BandHeight));
        return new Size(width, TimeGridMath.ContentHeight);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        UpdateGeometry(finalSize.Width);
        for (int i = 0; i < _blocks.Length; i++)
        {
            _blocks[i].Arrange(ToRect(RectFor(i)));
        }

        if (_pendingSlot is { } pending)
        {
            _pendingGhost.Arrange(ToRect(TimeGridMath.BlockRect(_geometry, pending, 0, 1)));
        }

        _dragGhost.Arrange(ToRect(_dragGhostRect));
        if (_todayColumn >= 0 && _grid.NowMinute is { } now)
        {
            double y = _geometry.YOf(now) - (NowLineVisual.BandHeight / 2);
            _nowLine.Arrange(new Rect(_geometry.ColumnX(_todayColumn), y, _geometry.ColumnWidth, NowLineVisual.BandHeight));
        }

        return finalSize;
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));
        if (_geometry.DayCount == 0 || width <= _geometry.ColumnsLeft)
        {
            return;
        }

        Brush lineBrush = Resource("Blocker.Separator", Brushes.DimGray);
        var linePen = new Pen(lineBrush, 1);
        drawingContext.PushOpacity(0.5);
        for (int hour = 0; hour < 24; hour++)
        {
            double half = Math.Round(_geometry.YOf((hour * 60) + 30)) + 0.5;
            drawingContext.DrawLine(linePen, new Point(_geometry.ColumnsLeft, half), new Point(width, half));
        }

        drawingContext.Pop();

        for (int hour = 1; hour < 24; hour++)
        {
            double y = Math.Round(_geometry.YOf(hour * 60)) + 0.5;
            drawingContext.DrawLine(linePen, new Point(_geometry.ColumnsLeft - 6, y), new Point(width, y));
        }

        for (int day = 0; day < _geometry.DayCount; day++)
        {
            double x = Math.Round(_geometry.ColumnX(day)) + 0.5;
            drawingContext.DrawLine(linePen, new Point(x, 0), new Point(x, height));
        }

        FormattedText[] labels = _hourLabels ??= BuildHourLabels();
        for (int hour = 0; hour < labels.Length; hour++)
        {
            FormattedText label = labels[hour];
            double y = hour == 0 ? 2 : _geometry.YOf(hour * 60) - (label.Height / 2);
            drawingContext.DrawText(label, new Point(_geometry.ColumnsLeft - 10 - label.Width, y));
        }
    }

    /// <inheritdoc />
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        _hourLabels = null;
        base.OnDpiChanged(oldDpi, newDpi);
    }

    // Focus raises RequestBringIntoView for the whole surface, which scrolls the page to the surface's top edge and moves the grid under the
    // pointer mid-gesture. A pointer already points at something visible, so only keyboard focus may scroll.
    private void OnRequestBringIntoView(object sender, RequestBringIntoViewEventArgs e)
    {
        if (_focusingFromPointer && ReferenceEquals(e.TargetObject, this))
        {
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _focusingFromPointer = true;
        try
        {
            Focus();
        }
        finally
        {
            _focusingFromPointer = false;
        }

        if (_grid is { Popover: not null, DismissId: { } dismissId })
        {
            _raise(UiAction.Click(dismissId));
            e.Handled = true;
            return;
        }

        Point point = e.GetPosition(this);
        if (point.X < _geometry.ColumnsLeft || _geometry.DayCount == 0)
        {
            return;
        }

        _revertTimer?.Stop();
        ResetPreview();
        int block = HitBlock(point, out bool onHandle);
        if (block >= 0)
        {
            UiTimeGridEvent ev = _grid.Events[block];
            TimeGridGestureKind kind = onHandle && ev.IsResizable ? TimeGridGestureKind.Resize
                : ev.IsMovable ? TimeGridGestureKind.Move
                : TimeGridGestureKind.Press;
            _gesture = new TimeGridGesture(kind, ev.Id, new TimeSlot(ev.Day, ev.StartMinute, ev.EndMinute), point.X, point.Y, _geometry);
            Cursor = kind == TimeGridGestureKind.Resize ? Cursors.SizeNS : null;
        }
        else if (_grid.AllowCreate)
        {
            _gesture = new TimeGridGesture(TimeGridGestureKind.Create, _grid.Id, new TimeSlot(_geometry.DayAt(point.X), 0, 0), point.X, point.Y, _geometry);
        }
        else
        {
            return;
        }

        _gestureBlock = block;
        CaptureMouse();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point point = e.GetPosition(this);
        if (_gesture is null)
        {
            Cursor = HitBlock(point, out bool onHandle) >= 0 && onHandle ? Cursors.SizeNS : null;
            return;
        }

        if (_gesture.Update(point.X, point.Y, _geometry))
        {
            ShowPreview(_gesture);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_gesture is not { } gesture)
        {
            return;
        }

        Point point = e.GetPosition(this);
        if (gesture.Update(point.X, point.Y, _geometry))
        {
            ShowPreview(gesture);
        }

        _gesture = null;
        ReleaseMouseCapture();
        UiAction? action = gesture.Complete((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0, _geometry);
        if (gesture.Moved && action is not null)
        {
            // Keep the dropped preview until the plugin re-renders; if it never does (the change was rejected) the layout reverts.
            StartRevertTimer();
        }
        else
        {
            ResetPreview();
        }

        e.Handled = true;
        if (action is not null)
        {
            _raise(action);
        }
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_gesture is not null)
        {
            _gesture = null;
            ResetPreview();
        }
    }

    private static Effect CreateShadow()
    {
        var shadow = new DropShadowEffect { Color = Colors.Black, BlurRadius = 12, ShadowDepth = 3, Opacity = 0.55 };
        shadow.Freeze();
        return shadow;
    }

    private static TextBlock CreateLabel(string text, double size, FontWeight weight, string brushKey)
    {
        var block = new TextBlock { Text = text, FontSize = size, FontWeight = weight, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
        block.SetResourceReference(FrameworkElement.StyleProperty, "Blocker.Text.Caption");
        block.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        return block;
    }

    private static Rect ToRect(RectD r) => new(r.X, r.Y, Math.Max(r.Width, 0), Math.Max(r.Height, 0));

    private static void MeasureGhost(GhostVisual ghost, RectD rect)
    {
        ghost.Prepare(rect.Height);
        ghost.Measure(new Size(Math.Max(rect.Width, 0), Math.Max(rect.Height, 0)));
    }

    private Brush Resource(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;

    private void UpdateGeometry(double width)
    {
        _geometry = new TimeGridGeometry(
            TimeGridMath.GutterWidth,
            Math.Max(0, width - TimeGridMath.GutterWidth),
            _grid.Days.Count,
            TimeGridMath.HourHeight,
            _grid.SnapMinutes);
        for (int i = 0; i < _rects.Length; i++)
        {
            UiTimeGridEvent ev = _grid.Events[i];
            _rects[i] = TimeGridMath.BlockRect(_geometry, new TimeSlot(Math.Min(ev.Day, Math.Max(_geometry.DayCount - 1, 0)), ev.StartMinute, ev.EndMinute), _slots[i].Column, _slots[i].Columns);
        }
    }

    private RectD RectFor(int index) => index == _previewBlock ? _previewRect : _rects[index];

    private FormattedText[] BuildHourLabels()
    {
        double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Brush brush = Resource("Blocker.Text.Muted", Brushes.Gray);
        var family = TryFindResource("Blocker.Font.Ui") as FontFamily ?? new FontFamily("Segoe UI");
        var typeface = new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var labels = new FormattedText[24];
        for (int hour = 0; hour < labels.Length; hour++)
        {
            labels[hour] = new FormattedText(TimeGridMath.FormatTime(hour * 60), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 12, brush, dip);
        }

        return labels;
    }

    private int HitBlock(Point point, out bool onHandle)
    {
        onHandle = false;
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = _blocks.Length - 1; i >= 0; i--)
            {
                if (_grid.Events[i].IsSelected != (pass == 0))
                {
                    continue;
                }

                RectD r = _rects[i];
                if (point.X >= r.X && point.X <= r.Right && point.Y >= r.Y && point.Y <= r.Bottom)
                {
                    onHandle = point.Y >= r.Bottom - TimeGridMath.ResizeHandleHeight && _grid.Events[i].IsResizable;
                    return i;
                }
            }
        }

        return -1;
    }

    private void ShowPreview(TimeGridGesture gesture)
    {
        TimeSlot slot = gesture.Current;
        string label = TimeGridMath.FormatRange(slot.Start, slot.End);
        RectD rect = TimeGridMath.BlockRect(_geometry, slot, 0, 1);
        if (gesture.Kind == TimeGridGestureKind.Create)
        {
            _dragGhostRect = rect;
            _dragGhostVisible = true;
            _dragGhost.SetTime(label);
            _dragGhost.Visibility = Visibility.Visible;
        }
        else if (_gestureBlock >= 0)
        {
            if (_previewBlock != _gestureBlock)
            {
                _previewBlock = _gestureBlock;
                SetZIndex(_blocks[_previewBlock], 40);
            }

            _previewRect = rect;
            _blocks[_previewBlock].SetPreviewTime(label);
        }

        InvalidateMeasure();
    }

    private void ResetPreview()
    {
        if (_previewBlock >= 0)
        {
            _blocks[_previewBlock].ClearPreview();
            _previewBlock = -1;
        }

        if (_dragGhostVisible)
        {
            _dragGhostVisible = false;
            _dragGhost.Visibility = Visibility.Collapsed;
        }

        Cursor = null;
        InvalidateMeasure();
    }

    private void StartRevertTimer()
    {
        if (_revertTimer is null)
        {
            _revertTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = RevertDelay };
            _revertTimer.Tick += (_, _) =>
            {
                _revertTimer.Stop();
                ResetPreview();
            };
        }

        _revertTimer.Stop();
        _revertTimer.Start();
    }

    /// <summary>
    /// One block: a solid tone-coloured rounded fill with dark (or, on the neutral slate, light) text. A tall block stacks a semibold title
    /// over the time; a short one puts both on one line. The selected block gets a ring and a shadow, a past one is muted.
    /// </summary>
    private sealed class BlockVisual : Border
    {
        private const double TextInset = 16;

        private const double NarrowBlockWidth = 100;
        private const double WrapMinHeight = 40;
        private const double PastOpacity = 0.55;
        private const double DetailOpacity = 0.8;

        private readonly TextBlock _title;
        private readonly TextBlock _detail;
        private readonly Grid _oneLine = new();
        private readonly TextBlock _oneLineTime;
        private readonly TextBlock _oneLineTitle;
        private readonly string? _baseDetail;
        private readonly bool _selected;
        private string _time;
        private double _oneLineWidth;

        public BlockVisual(UiTimeGridEvent ev, Effect raisedShadow)
        {
            _baseDetail = string.IsNullOrEmpty(ev.Detail) ? null : ev.Detail;
            _time = _baseDetail ?? string.Empty;
            _selected = ev.IsSelected;
            IsHitTestVisible = false;
            CornerRadius = new CornerRadius(10);
            bool tagged = ev.ColorSlot is >= 1 and <= UiTimeGridEvent.MaxColorSlot;
            SetResourceReference(BackgroundProperty, tagged ? "Blocker.Event.Tag" + ev.ColorSlot.ToString(CultureInfo.InvariantCulture) : EventFillKey(ev.Tone));
            string textKey = tagged || ev.Tone is UiTone.Neutral or UiTone.Accent ? "Blocker.Text.Primary" : "Blocker.Event.OnLight";

            _title = CreateLabel(ev.Title, 12, FontWeights.SemiBold, textKey);
            _detail = CreateLabel(_time, 12, FontWeights.Normal, textKey);
            _detail.Opacity = DetailOpacity;

            // The title gives way to the time: a short block keeps its start readable and cuts the title instead.
            _oneLineTime = CreateLabel(string.Empty, 12, FontWeights.Normal, textKey);
            _oneLineTime.TextTrimming = TextTrimming.None;
            _oneLineTime.Opacity = DetailOpacity;
            _oneLineTime.Margin = new Thickness(6, 0, 0, 0);
            _oneLineTime.VerticalAlignment = VerticalAlignment.Center;
            _oneLine.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _oneLine.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(_oneLineTime, 1);
            _oneLineTitle = CreateLabel(ev.Title, 12, FontWeights.SemiBold, textKey);
            _oneLine.Children.Add(_oneLineTitle);
            _oneLine.Children.Add(_oneLineTime);
            _oneLine.Visibility = Visibility.Collapsed;
            UpdateOneLineTime();

            var texts = new StackPanel { Margin = new Thickness(8, 4, 8, 4), VerticalAlignment = VerticalAlignment.Top };
            texts.Children.Add(_oneLine);
            texts.Children.Add(_title);
            texts.Children.Add(_detail);

            var content = new Grid();
            content.Children.Add(texts);
            if (ev.IsSelected)
            {
                // The ring is its own overlay so it stays crisp on every fill colour and does not shift the text.
                var ring = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(2), IsHitTestVisible = false };
                ring.SetResourceReference(BorderBrushProperty, "Blocker.Text.Primary");
                content.Children.Add(ring);
                Effect = raisedShadow;
                SetZIndex(this, 10);
            }
            else if (ev.IsPast)
            {
                Opacity = PastOpacity;
            }

            Child = content;
            AutomationProperties.SetName(this, _baseDetail is null ? ev.Title : ev.Title + ", " + _baseDetail);
        }

        /// <summary>Picks the one-line, two-line or wrapped layout for the size the block gets.</summary>
        /// <param name="height">The block height.</param>
        /// <param name="width">The block width.</param>
        public void Prepare(double height, double width)
        {
            // In a narrow column one line cuts the title to a few letters, so a block tall enough for two lines wraps it and drops the time.
            bool wrap = width < NarrowBlockWidth && height >= WrapMinHeight;
            bool stacked = TimeGridMath.ShowsDetail(height) && !wrap;
            bool hasTime = _time.Length > 0;
            SetVisible(_oneLine, !stacked && !wrap);
            SetVisible(_title, stacked || wrap);
            SetVisible(_detail, stacked && hasTime);
            _title.TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
            _oneLineWidth = width - TextInset;
            UpdateOneLineTime();
        }

        /// <summary>Replaces the detail with the live time range while the block is dragged.</summary>
        /// <param name="label">The range text.</param>
        public void SetPreviewTime(string label)
        {
            if (_time != label)
            {
                _time = label;
                _detail.Text = label;
                UpdateOneLineTime();
            }
        }

        /// <summary>Restores the detail the plugin supplied and the normal stacking.</summary>
        public void ClearPreview()
        {
            _time = _baseDetail ?? string.Empty;
            _detail.Text = _time;
            UpdateOneLineTime();
            SetZIndex(this, _selected ? 10 : 0);
        }

        private static string EventFillKey(UiTone tone) => tone switch
        {
            UiTone.Accent => "Blocker.Event.Accent",
            UiTone.Neutral => "Blocker.Event.Neutral",
            _ => ToneMap.FillKey(tone),
        };

        private static void SetVisible(UIElement element, bool visible) =>
            element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

        // The time only stays when the whole title still fits beside it; a trimmed title is worth more than the start time.
        private void UpdateOneLineTime()
        {
            _oneLineTime.Text = TimeGridMath.StartOf(_time);
            _oneLineTitle.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            _oneLineTime.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            bool fits = _oneLineTitle.DesiredSize.Width + _oneLineTime.DesiredSize.Width + _oneLineTime.Margin.Left <= _oneLineWidth;
            _oneLineTime.Visibility = fits || _oneLineWidth <= 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>A solid, slightly transparent accent block: the pending new block, or the block being drawn by a drag.</summary>
    private sealed class GhostVisual : Grid
    {
        private const string NoTitle = "(No title)";

        private readonly TextBlock _title;
        private readonly TextBlock _detail;
        private readonly TextBlock _oneLine;
        private readonly Run _oneLineTime = new() { FontWeight = FontWeights.Normal };
        private string _time = string.Empty;

        public GhostVisual()
        {
            IsHitTestVisible = false;
            var fill = new Border { CornerRadius = new CornerRadius(10), Opacity = 0.85 };
            fill.SetResourceReference(Border.BackgroundProperty, "Blocker.Event.Accent");
            Children.Add(fill);

            _title = CreateLabel(NoTitle, 12, FontWeights.SemiBold, "Blocker.Text.Primary");
            _detail = CreateLabel(string.Empty, 12, FontWeights.Normal, "Blocker.Text.Primary");
            _oneLine = CreateLabel(string.Empty, 12, FontWeights.SemiBold, "Blocker.Text.Primary");
            _oneLine.Inlines.Add(new Run(NoTitle));
            _oneLine.Inlines.Add(_oneLineTime);
            _oneLine.Visibility = Visibility.Collapsed;

            var texts = new StackPanel { Margin = new Thickness(8, 4, 8, 4), VerticalAlignment = VerticalAlignment.Top };
            texts.Children.Add(_oneLine);
            texts.Children.Add(_title);
            texts.Children.Add(_detail);
            Children.Add(texts);
        }

        public void SetTime(string label)
        {
            if (_time != label)
            {
                _time = label;
                _detail.Text = label;
                _oneLineTime.Text = ", " + label;
            }
        }

        /// <summary>Puts the title and the time on one line when the block is too short for two.</summary>
        /// <param name="height">The block height.</param>
        public void Prepare(double height)
        {
            bool stacked = TimeGridMath.ShowsDetail(height);
            _oneLine.Visibility = stacked ? Visibility.Collapsed : Visibility.Visible;
            _title.Visibility = stacked ? Visibility.Visible : Visibility.Collapsed;
            _detail.Visibility = stacked ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>The current-time line across today's column, drawn above the blocks.</summary>
    private sealed class NowLineVisual : FrameworkElement
    {
        public const double BandHeight = 12;

        public NowLineVisual() => IsHitTestVisible = false;

        protected override void OnRender(DrawingContext drawingContext)
        {
            Brush brush = TryFindResource("Blocker.Accent.Bar") as Brush ?? Brushes.YellowGreen;
            double y = BandHeight / 2;
            drawingContext.DrawRectangle(brush, null, new Rect(0, y - 1, ActualWidth, 2));
            drawingContext.DrawEllipse(brush, null, new Point(4, y), 4, 4);
        }
    }
}
