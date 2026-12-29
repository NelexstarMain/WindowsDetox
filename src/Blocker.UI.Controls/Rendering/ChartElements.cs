using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Shared drawing helpers for the lightweight, dependency-free charts.</summary>
internal abstract class ChartElementBase : Control
{
    private const double MinChartWidth = 160;

    protected const double AxisFontSize = 12;
    protected const double PlotGap = 8;
    protected const double ValueFontSize = 13;

    internal static readonly StyledProperty<double> RevealProperty =
        AvaloniaProperty.Register<ChartElementBase, double>(nameof(Reveal), 1d);

    internal static readonly StyledProperty<double> BlendProperty =
        AvaloniaProperty.Register<ChartElementBase, double>(nameof(Blend), 1d);

    internal static readonly StyledProperty<double> HoverAtProperty =
        AvaloniaProperty.Register<ChartElementBase, double>(nameof(HoverAt));

    internal static readonly StyledProperty<double> HoverShownProperty =
        AvaloniaProperty.Register<ChartElementBase, double>(nameof(HoverShown));

    private static readonly TimeSpan GlideDuration = TimeSpan.FromMilliseconds(420);

    static ChartElementBase()
    {
        AffectsRender<ChartElementBase>(RevealProperty, BlendProperty, HoverAtProperty, HoverShownProperty);
    }

    protected ChartElementBase()
    {
        UseLayoutRounding = true;
    }

    internal double Reveal
    {
        get => GetValue(RevealProperty);
        set => SetValue(RevealProperty, value);
    }

    /// <summary>Gets how far the drawn values have travelled from those of the previous render to this one; 1 at rest.</summary>
    internal double Blend
    {
        get => GetValue(BlendProperty);
        private set => SetValue(BlendProperty, value);
    }

    /// <summary>Gets the point, as a fractional index, the hover highlight is drawn at.</summary>
    internal double HoverAt => GetValue(HoverAtProperty);

    /// <summary>Gets how visible the hover highlight is, 0 to 1.</summary>
    internal double HoverShown => GetValue(HoverShownProperty);

    protected abstract double PreferredHeight { get; }

    internal bool FillsAvailableHeight { get; set; }

    protected abstract TimeSpan RevealDuration { get; }

    internal void PlayReveal() => RevealFrom(0);

    /// <summary>
    /// Takes over from the chart the previous render showed: an arrival that was still running carries on and changed values glide
    /// from where that chart drew them.
    /// </summary>
    /// <param name="previous">The chart being replaced.</param>
    internal void Continue(ChartElementBase previous)
    {
        if (previous.Reveal is > 0 and < 1)
        {
            RevealFrom(previous.Reveal);
        }

        if (Motion.Enabled && GlideFrom(previous))
        {
            _ = Motion.Tween(this, BlendProperty, 0, 1, GlideDuration, Motion.Spring, hold: true);
        }
    }

    /// <summary>Remembers the levels of <paramref name="previous"/>; answers whether any of them differs from its own.</summary>
    protected abstract bool GlideFrom(ChartElementBase previous);

    protected static double Mix(double from, double to, double t) => from + ((to - from) * t);

    private void RevealFrom(double start)
    {
        if (!Motion.Enabled)
        {
            return;
        }

        Reveal = start;
        ChartReveal.WhenAttached(this, () => _ = Motion.Tween(this, RevealProperty, start, 1, RevealDuration * (1 - start), t => t, hold: true));
    }

    protected void Hover(int index)
    {
        if (index >= 0)
        {
            if (HoverShown <= 0 || !Motion.Enabled)
            {
                Motion.Stop(this, HoverAtProperty);
                SetValue(HoverAtProperty, index);
            }
            else
            {
                _ = Motion.Follow(this, HoverAtProperty, index, MotionSpring.Snappy);
            }
        }

        double shown = index >= 0 ? 1 : 0;
        if (HoverShown != shown)
        {
            _ = Motion.Animate(this, HoverShownProperty, HoverShown, shown, Motion.Fast, hold: true);
        }
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(
            double.IsInfinity(availableSize.Width) ? MinChartWidth * 2 : Math.Max(availableSize.Width, MinChartWidth),
            FillsAvailableHeight && !double.IsInfinity(availableSize.Height) ? availableSize.Height : PreferredHeight);

    protected IBrush ThemeBrush(string key, Color fallback) =>
        this.TryFindResource(key, ActualThemeVariant, out object? found) && found is IBrush brush ? brush : new ImmutableSolidColorBrush(fallback);

    protected Typeface MonoFace() => FaceFor("Blocker.Font.Ui", "Segoe UI");

    protected Typeface UiFace() => FaceFor("Blocker.Font.Ui", "Segoe UI Variable Text, Segoe UI");

    protected FormattedText Text(string text, Typeface face, IBrush brush, double maxWidth = double.PositiveInfinity, double size = AxisFontSize)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection, face, size, brush)
        {
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };

        if (!double.IsInfinity(maxWidth))
        {
            formatted.MaxTextWidth = Math.Max(maxWidth, 1);
        }

        return formatted;
    }

    protected Pen HairPen() => new(ThemeBrush("Blocker.Separator", Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF)), 1);

    /// <summary>Rounds to a half pixel so 1 px lines render crisply.</summary>
    protected static double Crisp(double v) => Math.Floor(v) + 0.5;

    private Typeface FaceFor(string key, string fallback) =>
        new(this.TryFindResource(key, ActualThemeVariant, out object? found) && found is FontFamily family ? family : new FontFamily(fallback));
}

/// <summary>Single-series bar chart drawn directly with <see cref="DrawingContext"/>.</summary>
internal sealed class BarChartElement : ChartElementBase
{
    private readonly IReadOnlyList<UiDataPoint> _points;
    private readonly string? _suffix;
    private readonly bool _compact;

    public BarChartElement(IReadOnlyList<UiDataPoint> points, string? suffix, bool compact)
    {
        _points = points;
        _suffix = suffix;
        _compact = compact;
    }

    protected override double PreferredHeight => 200;

    protected override TimeSpan RevealDuration => ChartReveal.BarsDuration(_points.Count);

    // Left edge of the first slot, remembered by the last render so the hover can map the pointer to a bar.
    private double _plotLeft;
    private int _hover = -1;
    private Dictionary<string, double> _from = [];

    private const double BarCorner = 10;
    private const double WideColumn = 56;

    // A ranking (values falling from the first bar) highlights its leader, a series over time its latest bar.
    private int HighlightedIndex => IsRanking ? 0 : _points.Count - 1;

    private bool IsRanking => _points.Count > 1 && _points[0].Value > _points[^1].Value && _points.Zip(_points.Skip(1), (a, b) => a.Value >= b.Value).All(ordered => ordered);

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        double slot = (Bounds.Width - _plotLeft) / Math.Max(1, _points.Count);
        int index = (int)Math.Floor((e.GetPosition(this).X - _plotLeft) / slot);
        bool inside = index >= 0 && index < _points.Count;
        _hover = inside ? index : _hover;
        Hover(inside ? index : -1);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Hover(-1);
    }

    /// <summary>The share of the plot's height the bar at <paramref name="index"/> is drawn at.</summary>
    internal double LevelAt(int index)
    {
        double target = Target(_points[index].Value);
        return Blend >= 1 ? target : Mix(_from.GetValueOrDefault(_points[index].Label, Target(0)), target, Blend);
    }

    private double Target(double value)
    {
        double min = _points.Min(p => p.Value);
        double max = _points.Max(p => p.Value);
        return _compact && min >= 0 && max > 0 ? value / max : ChartScale.Nice(min, max).Normalize(value);
    }

    protected override bool GlideFrom(ChartElementBase previous)
    {
        if (previous is not BarChartElement old)
        {
            return false;
        }

        _from = [];
        for (int i = 0; i < old._points.Count; i++)
        {
            _from.TryAdd(old._points[i].Label, old.LevelAt(i));
        }

        return Enumerable.Range(0, _points.Count).Any(i => !_from.TryGetValue(_points[i].Label, out double was) || Math.Abs(was - Target(_points[i].Value)) > 0.001);
    }

    public override void Render(DrawingContext dc)
    {
        double width = Bounds.Width;
        double height = Bounds.Height;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));
        if (_points.Count == 0 || width < 40 || height < 40)
        {
            return;
        }

        IBrush muted = ThemeBrush("Blocker.Text.Muted", Color.FromRgb(0x85, 0x8B, 0x9A));
        IBrush secondary = ThemeBrush("Blocker.Text.Secondary", Color.FromRgb(0x9A, 0xA0, 0xAE));
        IBrush primary = ThemeBrush("Blocker.Text.Primary", Color.FromRgb(0xEE, 0xF0, 0xF4));
        IBrush neutral = ThemeBrush("Blocker.Chart.Bar", Color.FromRgb(0xCF, 0xD1, 0xD2));
        IBrush accent = ThemeBrush("Blocker.Accent.Bar", Color.FromRgb(0x7C, 0x91, 0x3D));
        Typeface mono = MonoFace();
        Typeface ui = UiFace();
        Pen grid = HairPen();

        double min = _points.Min(p => p.Value);
        double max = _points.Max(p => p.Value);
        AxisScale axis = ChartScale.Nice(min, max);

        double left = _compact ? 0 : axis.Ticks.Max(t => Text(ChartScale.FormatValue(t), mono, muted).Width) + PlotGap;
        _plotLeft = left;
        double top = 22;
        double bottom = height - 22;
        double plotWidth = width - left;
        double plotHeight = bottom - top;
        if (plotWidth < 20 || plotHeight < 20)
        {
            return;
        }

        double Y(double value) => bottom - (Target(value) * plotHeight);

        foreach (double tick in _compact ? [] : axis.Ticks)
        {
            double y = Crisp(Y(tick));
            dc.DrawLine(grid, new Point(left, y), new Point(width, y));
            FormattedText label = Text(ChartScale.FormatValue(tick), mono, muted);
            dc.DrawText(label, new Point(left - PlotGap - label.Width, y - (label.Height / 2)));
        }

        double slot = plotWidth / _points.Count;
        double barWidth = Math.Min(slot * (_compact ? 0.84 : 0.62), WideColumn);
        double zero = Y(0);
        int labelEvery = Math.Max(1, (int)Math.Ceiling(34 / slot));

        if (HoverShown > 0)
        {
            using (dc.PushOpacity(HoverShown))
            {
                dc.DrawRectangle(ThemeBrush("Blocker.Bg.Selected", Color.FromArgb(0x1A, 0, 0, 0)), null, new Rect(left + (HoverAt * slot) + 1, top - 2, Math.Max(0, slot - 2), plotHeight + 2), 10, 10);
            }
        }

        for (int i = 0; i < _points.Count; i++)
        {
            UiDataPoint point = _points[i];
            double local = ChartReveal.Stagger(Reveal, i, _points.Count);
            double x = left + (i * slot) + ((slot - barWidth) / 2);
            double y = zero + ((bottom - (LevelAt(i) * plotHeight) - zero) * Motion.Spring(local));
            double barTop = Math.Min(y, zero);
            double barHeight = Math.Max(Math.Abs(zero - y), 1);
            bool highlighted = i == HighlightedIndex;
            double corner = Math.Min(BarCorner, Math.Min(barWidth, barHeight) / 2);
            dc.DrawRectangle(highlighted ? accent : neutral, null, new Rect(x, barTop, barWidth, barHeight), corner, corner);

            double landed = ChartReveal.Phase(local, 0.65, 1);
            bool hovered = HoverShown > 0 && i == _hover;
            if (landed > 0 && !hovered && (highlighted || (_compact && point.Value > 0)))
            {
                FormattedText value = Text(ChartScale.FormatValue(point.Value, _compact ? null : _suffix), mono, primary, size: ValueFontSize);
                double vy = point.Value >= 0 ? barTop - value.Height - 4 : barTop + barHeight + 4;
                using (dc.PushOpacity(landed))
                {
                    dc.DrawText(value, new Point(Math.Clamp(left + (i * slot) + ((slot - value.Width) / 2), 0, Math.Max(0, width - value.Width)), Math.Max(0, vy - (4 * (1 - landed)))));
                }
            }

            if (i % labelEvery == 0)
            {
                double room = (slot * labelEvery) - 2;
                FormattedText category = Text(AxisLabels.Fit(point.Label, room, text => Text(text, ui, muted).Width), ui, secondary, room);
                dc.DrawText(category, new Point(left + (i * slot) + ((slot - category.Width) / 2), bottom + 6));
            }
        }

        if (HoverShown > 0 && _hover >= 0 && _hover < _points.Count)
        {
            DrawBubble(dc, _points[_hover].Label + ": " + ChartScale.FormatValue(_points[_hover].Value, _suffix), left + ((HoverAt + 0.5) * slot), mono);
        }
    }

    private void DrawBubble(DrawingContext dc, string text, double centre, Typeface face)
    {
        FormattedText label = Text(text, face, ThemeBrush("Blocker.Text.OnAccent", Colors.White), size: AxisFontSize);
        double width = label.Width + 16;
        double x = Math.Clamp(centre - (width / 2), 0, Math.Max(0, Bounds.Width - width));
        using (dc.PushOpacity(HoverShown))
        {
            double y = 3 * (1 - HoverShown);
            dc.DrawRectangle(ThemeBrush("Blocker.Accent", Colors.Black), null, new Rect(x, y, width, 20), 10, 10);
            dc.DrawText(label, new Point(x + 8, y + 10 - (label.Height / 2)));
        }
    }
}

/// <summary>Multi-series line chart (up to six series) drawn directly with <see cref="DrawingContext"/>.</summary>
internal sealed class LineChartElement : ChartElementBase
{
    private const double CompactEdge = 14;

    private readonly IReadOnlyList<UiSeries> _series;
    private readonly string? _suffix;
    private readonly bool _compact;

    public LineChartElement(IReadOnlyList<UiSeries> series, string? suffix, bool compact)
    {
        _series = series;
        _suffix = suffix;
        _compact = compact;
    }

    private const double LineEnd = 0.62;

    protected override double PreferredHeight => _series.Count > 1 ? 232 : 208;

    protected override TimeSpan RevealDuration => TimeSpan.FromMilliseconds(700);

    private double _plotLeft;
    private double _plotRight;
    private Dictionary<(int Series, string Label), double> _from = [];

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int count = _series.Count == 0 ? 0 : _series.Max(s => s.Points.Count);
        double span = _plotRight - _plotLeft;
        int index = count <= 1 || span <= 0 ? -1 : (int)Math.Round((e.GetPosition(this).X - _plotLeft) / span * (count - 1));
        Hover(index >= 0 && index < count ? index : -1);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Hover(-1);
    }

    /// <summary>The share of the plot's height the point at <paramref name="index"/> of a series is drawn at.</summary>
    internal double LevelAt(int series, int index)
    {
        UiDataPoint point = _series[series].Points[index];
        double target = Axis().Normalize(point.Value);
        return Blend >= 1 ? target : Mix(_from.GetValueOrDefault((series, point.Label), 0), target, Blend);
    }

    private AxisScale Axis()
    {
        double min = _series.Min(s => s.Points.Count == 0 ? 0 : s.Points.Min(p => p.Value));
        double max = _series.Max(s => s.Points.Count == 0 ? 0 : s.Points.Max(p => p.Value));
        return ChartScale.Nice(min, max, includeZero: min >= 0 && min < max * 0.6);
    }

    protected override bool GlideFrom(ChartElementBase previous)
    {
        if (previous is not LineChartElement old)
        {
            return false;
        }

        _from = [];
        for (int s = 0; s < old._series.Count; s++)
        {
            for (int i = 0; i < old._series[s].Points.Count; i++)
            {
                _from.TryAdd((s, old._series[s].Points[i].Label), old.LevelAt(s, i));
            }
        }

        AxisScale axis = Axis();
        return _series.Select((series, s) => series.Points.Any(p => !_from.TryGetValue((s, p.Label), out double was) || Math.Abs(was - axis.Normalize(p.Value)) > 0.001)).Any(changed => changed);
    }

    public override void Render(DrawingContext dc)
    {
        double width = Bounds.Width;
        double height = Bounds.Height;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));
        int pointCount = _series.Count == 0 ? 0 : _series.Max(s => s.Points.Count);
        if (pointCount == 0 || width < 40 || height < 60)
        {
            return;
        }

        IBrush muted = ThemeBrush("Blocker.Text.Muted", Color.FromRgb(0x85, 0x8B, 0x9A));
        IBrush secondary = ThemeBrush("Blocker.Text.Secondary", Color.FromRgb(0x9A, 0xA0, 0xAE));
        IBrush primary = ThemeBrush("Blocker.Text.Primary", Color.FromRgb(0xEE, 0xF0, 0xF4));
        Typeface mono = MonoFace();
        Typeface ui = UiFace();
        Pen grid = HairPen();

        AxisScale axis = Axis();

        double left = _compact ? CompactEdge : axis.Ticks.Max(t => Text(ChartScale.FormatValue(t), mono, muted).Width) + PlotGap;
        double legendHeight = _series.Count > 1 ? 22 : 0;
        double top = 22;
        double bottom = height - 26 - legendHeight;
        double plotWidth = width - left - CompactEdge;
        double plotHeight = bottom - top;
        if (plotWidth < 20 || plotHeight < 20)
        {
            return;
        }

        _plotLeft = left;
        _plotRight = left + plotWidth;
        double Y(double value) => bottom - (axis.Normalize(value) * plotHeight);
        double X(int index) => pointCount == 1 ? left + (plotWidth / 2) : left + (index * plotWidth / (pointCount - 1));

        foreach (double tick in _compact ? [] : axis.Ticks)
        {
            double y = Crisp(Y(tick));
            dc.DrawLine(grid, new Point(left, y), new Point(width, y));
            FormattedText label = Text(ChartScale.FormatValue(tick), mono, muted);
            dc.DrawText(label, new Point(left - PlotGap - label.Width, y - (label.Height / 2)));
        }

        UiSeries labelSource = _series.OrderByDescending(s => s.Points.Count).First();
        double nextFree = double.NegativeInfinity;
        for (int i = 0; i < labelSource.Points.Count; i++)
        {
            bool latest = _compact && i == labelSource.Points.Count - 1;
            FormattedText category = Text(labelSource.Points[i].Label, latest ? Emphasized(ui) : ui, latest ? primary : secondary, Math.Max(0, width - left));
            double edge = _compact ? 0 : left;
            double cx = Math.Clamp(X(i) - (category.Width / 2), edge, Math.Max(edge, width - category.Width));
            if (cx < nextFree)
            {
                continue;
            }

            dc.DrawText(category, new Point(cx, bottom + 8));
            nextFree = cx + category.Width + (_compact ? 4 : 10);
        }

        for (int s = 0; s < _series.Count; s++)
        {
            UiSeries series = _series[s];
            if (series.Points.Count == 0)
            {
                continue;
            }

            IBrush stroke = ThemeBrush(UiMetrics.SeriesKey(s), Color.FromRgb(0x5F, 0x6F, 0x2E));
            Point[] points = [.. series.Points.Select((p, i) => new Point(X(i), bottom - (LevelAt(s, i) * plotHeight)))];
            double drawn = Motion.EaseInOut(ChartReveal.Phase(Reveal, 0, LineEnd));
            double front = drawn >= 1 ? width : left + ((points[^1].X - left) * drawn);
            var pen = new Pen(stroke, 2.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            StreamGeometry line = Curve(points, null);
            if (Reveal < 1)
            {
                using (dc.PushClip(new Rect(0, 0, front, height)))
                {
                    if (_series.Count == 1 && points.Length > 1)
                    {
                        using (dc.PushGeometryClip(Water(left, width, bottom, points.Min(p => p.Y), ChartReveal.Phase(Reveal, 0.1, 0.9))))
                        {
                            dc.DrawGeometry(ThemeBrush("Blocker.Chart.Area", Colors.Transparent), null, Curve(points, bottom));
                        }
                    }

                    dc.DrawGeometry(null, pen, line);
                }
            }
            else
            {
                if (_series.Count == 1 && points.Length > 1)
                {
                    dc.DrawGeometry(ThemeBrush("Blocker.Chart.Area", Colors.Transparent), null, Curve(points, bottom));
                }

                dc.DrawGeometry(null, pen, line);
            }

            int last = series.Points.Count - 1;
            double arrival = ChartReveal.Phase(Reveal, LineEnd - 0.04, LineEnd + 0.14);
            double ripple = ChartReveal.Phase(Reveal, LineEnd + 0.04, 1);
            if (ripple is > 0 and < 1)
            {
                using (dc.PushOpacity(0.55 * (1 - ripple)))
                {
                    double radius = 5 + (13 * Motion.EaseOut(ripple));
                    dc.DrawEllipse(null, new Pen(stroke, 1.5), points[last], radius, radius);
                }
            }

            if (arrival > 0)
            {
                double radius = 5 * Motion.Spring(arrival);
                dc.DrawEllipse(stroke, null, points[last], radius, radius);
            }

            double at = Math.Clamp(HoverAt, 0, last);
            Point hovered = OnCurve(points, at);
            if (HoverShown > 0)
            {
                using (dc.PushOpacity(HoverShown))
                {
                    if (s == 0)
                    {
                        dc.DrawLine(grid, new Point(Crisp(hovered.X), top), new Point(Crisp(hovered.X), bottom));
                    }

                    dc.DrawEllipse(stroke, null, hovered, 4, 4);
                }
            }

            double labelOpacity = _compact ? HoverShown : ChartReveal.Phase(Reveal, LineEnd, LineEnd + 0.2);
            if (_series.Count == 1 && labelOpacity > 0)
            {
                double position = _compact ? at : last + ((at - last) * HoverShown);
                Point anchor = OnCurve(points, position);
                FormattedText value = Text(ChartScale.FormatValue(series.Points[(int)Math.Round(position)].Value, _suffix), mono, primary, size: ValueFontSize);
                double vx = Math.Clamp(anchor.X - (value.Width / 2), 0, Math.Max(0, width - value.Width));
                using (dc.PushOpacity(labelOpacity))
                {
                    dc.DrawText(value, new Point(vx, Math.Max(0, anchor.Y - value.Height - 8)));
                }
            }
        }

        if (_series.Count > 1)
        {
            double x = left;
            double y = height - 15;
            for (int s = 0; s < _series.Count; s++)
            {
                IBrush swatch = ThemeBrush(UiMetrics.SeriesKey(s), Color.FromRgb(0x5F, 0x6F, 0x2E));
                FormattedText name = Text(_series[s].Name, ui, secondary, 140);
                if (x + 16 + name.Width > width)
                {
                    break;
                }

                dc.DrawRectangle(swatch, null, new Rect(x, y + 2, 8, 8), 4, 4);
                dc.DrawText(name, new Point(x + 14, y - 1));
                x += 14 + name.Width + 16;
            }
        }
    }

    /// <summary>The point of the drawn curve at a fractional index.</summary>
    internal static Point OnCurve(Point[] points, double index)
    {
        int from = Math.Clamp((int)Math.Floor(index), 0, points.Length - 1);
        int to = Math.Min(from + 1, points.Length - 1);
        double share = Math.Clamp(index - from, 0, 1);
        double low = 0;
        double high = 1;
        for (int i = 0; i < 20; i++)
        {
            double middle = (low + high) / 2;
            double reached = (1.5 * middle) - (1.5 * middle * middle) + (middle * middle * middle);
            (low, high) = reached < share ? (middle, high) : (low, middle);
        }

        return new Point(
            points[from].X + ((points[to].X - points[from].X) * share),
            points[from].Y + ((points[to].Y - points[from].Y) * low * low * (3 - (2 * low))));
    }

    private static StreamGeometry Water(double left, double right, double bottom, double highest, double fill)
    {
        const double Swell = 7;
        double eased = Motion.EaseInOut(fill);
        double level = bottom - ((bottom - highest + Swell) * eased);
        double height = Swell * (1 - eased);
        var water = new StreamGeometry();
        using StreamGeometryContext context = water.Open();
        context.BeginFigure(new Point(left, bottom), true);
        for (double x = left; x < right + 8; x += 8)
        {
            context.LineTo(new Point(x, level + (height * Math.Sin((x / 22) + (fill * 9)))));
        }

        context.LineTo(new Point(right + 8, bottom));
        context.EndFigure(true);
        return water;
    }

    private static Typeface Emphasized(Typeface face) => new(face.FontFamily, FontStyle.Normal, FontWeight.Bold);

    // Every point is a local flat spot of the curve, so it never rises above or dips below the values it connects.
    private static StreamGeometry Curve(Point[] points, double? baseline)
    {
        var curve = new StreamGeometry();
        using StreamGeometryContext context = curve.Open();
        context.BeginFigure(points[0], baseline is not null);
        for (int i = 1; i < points.Length; i++)
        {
            double middle = (points[i - 1].X + points[i].X) / 2;
            context.CubicBezierTo(new Point(middle, points[i - 1].Y), new Point(middle, points[i].Y), points[i]);
        }

        if (baseline is { } floor)
        {
            context.LineTo(new Point(points[^1].X, floor));
            context.LineTo(new Point(points[0].X, floor));
        }

        context.EndFigure(baseline is not null);
        return curve;
    }
}

/// <summary>Shortens axis labels so the part that identifies them survives.</summary>
internal static class AxisLabels
{
    private const char Ellipsis = '\u2026';

    /// <summary>
    /// Returns <paramref name="label"/> when it fits <paramref name="maxWidth"/>; otherwise a file name keeps its extension
    /// ("telegra….exe": stem, ellipsis, extension) and anything else is cut at the end.
    /// </summary>
    /// <param name="label">Full label.</param>
    /// <param name="maxWidth">Available width.</param>
    /// <param name="measure">Width of a text in the label's font.</param>
    /// <returns>The label to draw.</returns>
    public static string Fit(string label, double maxWidth, Func<string, double> measure)
    {
        if (measure(label) <= maxWidth)
        {
            return label;
        }

        int dot = label.LastIndexOf('.');
        string tail = dot > 0 && label.Length - dot is >= 2 and <= 6 ? label[dot..] : string.Empty;
        string stem = tail.Length == 0 ? label : label[..dot];
        for (int keep = stem.Length - 1; keep >= 1; keep--)
        {
            string candidate = stem[..keep] + Ellipsis + tail;
            if (measure(candidate) <= maxWidth)
            {
                return candidate;
            }
        }

        return label;
    }
}
