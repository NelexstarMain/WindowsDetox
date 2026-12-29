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

    static ChartElementBase()
    {
        AffectsRender<ChartElementBase>(RevealProperty);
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

    protected abstract double PreferredHeight { get; }

    internal bool FillsAvailableHeight { get; set; }

    internal void PlayReveal()
    {
        if (!Motion.Enabled)
        {
            return;
        }

        Reveal = 0;
        ChartReveal.WhenAttached(this, () => ChartReveal.Play(this, Motion.Emphasis, progress => Reveal = progress));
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

    protected void SetHover(ref int field, int value)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        InvalidateVisual();
    }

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

    // Left edge of the first slot, remembered by the last render so the tooltip can map the pointer to a bar.
    private double _plotLeft;
    private int _hover = -1;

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
        ToolTip.SetTip(this, inside ? _points[index].Label + ": " + ChartScale.FormatValue(_points[index].Value, _suffix) : null);
        SetHover(ref _hover, inside ? index : -1);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        SetHover(ref _hover, -1);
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

        double Y(double value) => bottom - ((_compact && min >= 0 && max > 0 ? value / max : axis.Normalize(value)) * plotHeight);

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

        for (int i = 0; i < _points.Count; i++)
        {
            UiDataPoint point = _points[i];
            double x = left + (i * slot) + ((slot - barWidth) / 2);
            double y = ChartReveal.Rise(zero, Y(point.Value), Reveal);
            double barTop = Math.Min(y, zero);
            double barHeight = Math.Max(Math.Abs(zero - y), 1);
            bool highlighted = i == HighlightedIndex;
            double corner = Math.Min(BarCorner, Math.Min(barWidth, barHeight) / 2);
            dc.DrawRectangle(highlighted ? accent : neutral, null, new Rect(x, barTop, barWidth, barHeight), corner, corner);

            if (highlighted || i == _hover || (_compact && point.Value > 0))
            {
                FormattedText value = Text(ChartScale.FormatValue(point.Value, _compact ? null : _suffix), mono, primary, size: ValueFontSize);
                double vy = point.Value >= 0 ? barTop - value.Height - 4 : barTop + barHeight + 4;
                using (dc.PushOpacity(Reveal))
                {
                    dc.DrawText(value, new Point(Math.Clamp(left + (i * slot) + ((slot - value.Width) / 2), 0, Math.Max(0, width - value.Width)), Math.Max(0, vy)));
                }
            }

            if (i % labelEvery == 0)
            {
                double room = (slot * labelEvery) - 2;
                FormattedText category = Text(AxisLabels.Fit(point.Label, room, text => Text(text, ui, muted).Width), ui, secondary, room);
                dc.DrawText(category, new Point(left + (i * slot) + ((slot - category.Width) / 2), bottom + 6));
            }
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

    protected override double PreferredHeight => _series.Count > 1 ? 232 : 208;

    private double _plotLeft;
    private double _plotRight;
    private int _hover = -1;

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int count = _series.Count == 0 ? 0 : _series.Max(s => s.Points.Count);
        double span = _plotRight - _plotLeft;
        int index = count <= 1 || span <= 0 ? -1 : (int)Math.Round((e.GetPosition(this).X - _plotLeft) / span * (count - 1));
        SetHover(ref _hover, index >= 0 && index < count ? index : -1);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        SetHover(ref _hover, -1);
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

        double min = _series.Min(s => s.Points.Count == 0 ? 0 : s.Points.Min(p => p.Value));
        double max = _series.Max(s => s.Points.Count == 0 ? 0 : s.Points.Max(p => p.Value));
        AxisScale axis = ChartScale.Nice(min, max, includeZero: min >= 0 && min < max * 0.6);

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
        double RevealedY(double value) => ChartReveal.Rise(bottom, Y(value), Reveal);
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
            Point[] points = [.. series.Points.Select((p, i) => new Point(X(i), RevealedY(p.Value)))];
            if (_series.Count == 1 && points.Length > 1)
            {
                dc.DrawGeometry(ThemeBrush("Blocker.Chart.Area", Colors.Transparent), null, Curve(points, bottom));
            }

            StreamGeometry line = Curve(points, null);
            var pen = new Pen(stroke, 2.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            dc.DrawGeometry(null, pen, line);

            int last = series.Points.Count - 1;
            foreach (int i in new[] { last, _hover }.Distinct())
            {
                if (i < 0 || i > last)
                {
                    continue;
                }

                dc.DrawEllipse(stroke, null, new Point(X(i), RevealedY(series.Points[i].Value)), i == last ? 5 : 4, i == last ? 5 : 4);
            }

            if (_series.Count == 1 && (!_compact || (_hover >= 0 && _hover <= last)))
            {
                int shown = _hover >= 0 && _hover <= last ? _hover : last;
                FormattedText value = Text(ChartScale.FormatValue(series.Points[shown].Value, _suffix), mono, primary, size: ValueFontSize);
                double vx = Math.Clamp(X(shown) - (value.Width / 2), 0, Math.Max(0, width - value.Width));
                using (dc.PushOpacity(Reveal))
                {
                    dc.DrawText(value, new Point(vx, Math.Max(0, RevealedY(series.Points[shown].Value) - value.Height - 8)));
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
