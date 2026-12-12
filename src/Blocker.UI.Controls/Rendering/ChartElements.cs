using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Shared drawing helpers for the lightweight, dependency-free charts.</summary>
internal abstract class ChartElementBase : FrameworkElement
{
    private const double MinChartWidth = 160;

    protected const double AxisFontSize = 12;
    protected const double PlotGap = 8;

    protected ChartElementBase()
    {
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
    }

    internal static readonly DependencyProperty RevealProperty = DependencyProperty.Register(
        nameof(Reveal), typeof(double), typeof(ChartElementBase), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));

    internal double Reveal
    {
        get => (double)GetValue(RevealProperty);
        set => SetValue(RevealProperty, value);
    }

    protected abstract double PreferredHeight { get; }

    internal void PlayReveal()
    {
        if (!Motion.Enabled)
        {
            return;
        }

        Reveal = 0;
        RoutedEventHandler? start = null;
        start = (_, _) =>
        {
            Loaded -= start;
            BeginAnimation(RevealProperty, Motion.Animate(0, 1, Motion.Emphasis, hold: true));
        };
        Loaded += start;
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? MinChartWidth * 2 : Math.Max(availableSize.Width, MinChartWidth), PreferredHeight);

    protected Brush ThemeBrush(string key, Color fallback) => TryFindResource(key) as Brush ?? new SolidColorBrush(fallback);

    protected Typeface MonoFace() => FaceFor("Blocker.Font.Ui", "Segoe UI");

    protected Typeface UiFace() => FaceFor("Blocker.Font.Ui", "Segoe UI Variable Text, Segoe UI");

    protected FormattedText Text(string text, Typeface face, Brush brush, double maxWidth = double.PositiveInfinity, double size = AxisFontSize)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection, face, size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip)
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

    protected static Geometry TopRounded(Rect rect, double radius)
    {
        double r = Math.Min(radius, Math.Min(rect.Width / 2, rect.Height));
        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(rect.Left, rect.Bottom), true, true);
            ctx.LineTo(new Point(rect.Left, rect.Top + r), true, false);
            ctx.ArcTo(new Point(rect.Left + r, rect.Top), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(rect.Right - r, rect.Top), true, false);
            ctx.ArcTo(new Point(rect.Right, rect.Top + r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(rect.Right, rect.Bottom), true, false);
        }

        geometry.Freeze();
        return geometry;
    }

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
        new(TryFindResource(key) as FontFamily ?? new FontFamily(fallback), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
}

/// <summary>Single-series bar chart drawn directly with <see cref="DrawingContext"/>.</summary>
internal sealed class BarChartElement : ChartElementBase
{
    private readonly IReadOnlyList<UiDataPoint> _points;
    private readonly string? _suffix;

    public BarChartElement(IReadOnlyList<UiDataPoint> points, string? suffix)
    {
        _points = points;
        _suffix = suffix;
    }

    protected override double PreferredHeight => 200;

    // Left edge of the first slot, remembered by the last render so the tooltip can map the pointer to a bar.
    private double _plotLeft;
    private int _hover = -1;

    // A ranking (values falling from the first bar) highlights its leader, a series over time its latest bar.
    private int HighlightedIndex => IsRanking ? 0 : _points.Count - 1;

    private bool IsRanking => _points.Count > 1 && _points[0].Value > _points[^1].Value && _points.Zip(_points.Skip(1), (a, b) => a.Value >= b.Value).All(ordered => ordered);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        double slot = (ActualWidth - _plotLeft) / Math.Max(1, _points.Count);
        int index = (int)Math.Floor((e.GetPosition(this).X - _plotLeft) / slot);
        bool inside = index >= 0 && index < _points.Count;
        ToolTip = inside ? _points[index].Label + ": " + ChartScale.FormatValue(_points[index].Value, _suffix) : null;
        SetHover(ref _hover, inside ? index : -1);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        SetHover(ref _hover, -1);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));
        if (_points.Count == 0 || width < 40 || height < 40)
        {
            return;
        }

        Brush muted = ThemeBrush("Blocker.Text.Muted", Color.FromRgb(0x85, 0x8B, 0x9A));
        Brush secondary = ThemeBrush("Blocker.Text.Secondary", Color.FromRgb(0x9A, 0xA0, 0xAE));
        Brush primary = ThemeBrush("Blocker.Text.Primary", Color.FromRgb(0xEE, 0xF0, 0xF4));
        Brush neutral = ThemeBrush("Blocker.Chart.Series3", Color.FromRgb(0x5C, 0x5C, 0x63));
        Brush accent = ThemeBrush("Blocker.Accent.Bar", Color.FromRgb(0x7C, 0x91, 0x3D));
        Typeface mono = MonoFace();
        Typeface ui = UiFace();
        Pen grid = HairPen();

        double min = _points.Min(p => p.Value);
        double max = _points.Max(p => p.Value);
        AxisScale axis = ChartScale.Nice(min, max);

        double labelWidth = axis.Ticks.Max(t => Text(ChartScale.FormatValue(t), mono, muted).Width);
        double left = labelWidth + PlotGap;
        _plotLeft = left;
        double top = 18;
        double bottom = height - 22;
        double plotWidth = width - left;
        double plotHeight = bottom - top;
        if (plotWidth < 20 || plotHeight < 20)
        {
            return;
        }

        double Y(double value) => bottom - (axis.Normalize(value) * plotHeight);

        foreach (double tick in axis.Ticks)
        {
            double y = Crisp(Y(tick));
            dc.DrawLine(grid, new Point(left, y), new Point(width, y));
            FormattedText label = Text(ChartScale.FormatValue(tick), mono, muted);
            dc.DrawText(label, new Point(left - PlotGap - label.Width, y - (label.Height / 2)));
        }

        double slot = plotWidth / _points.Count;
        double barWidth = Math.Min(slot * 0.62, 44);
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
            dc.DrawGeometry(highlighted ? accent : neutral, null, TopRounded(new Rect(x, barTop, barWidth, barHeight), 6));

            if (highlighted || i == _hover)
            {
                FormattedText value = Text(ChartScale.FormatValue(point.Value, _suffix), mono, primary, slot);
                double vy = point.Value >= 0 ? barTop - value.Height - 4 : barTop + barHeight + 4;
                dc.PushOpacity(Reveal);
                dc.DrawText(value, new Point(left + (i * slot) + ((slot - value.Width) / 2), Math.Max(0, vy)));
                dc.Pop();
            }

            if (i % labelEvery == 0)
            {
                double room = (slot * labelEvery) - 2;
                FormattedText category = Text(AxisLabels.Fit(point.Label, room, text => Text(text, ui, muted).Width), ui, muted, room);
                dc.DrawText(category, new Point(left + (i * slot) + ((slot - category.Width) / 2), bottom + 6));
            }
        }
    }
}

/// <summary>Multi-series line chart (up to six series) drawn directly with <see cref="DrawingContext"/>.</summary>
internal sealed class LineChartElement : ChartElementBase
{
    private readonly IReadOnlyList<UiSeries> _series;
    private readonly string? _suffix;

    public LineChartElement(IReadOnlyList<UiSeries> series, string? suffix)
    {
        _series = series;
        _suffix = suffix;
    }

    protected override double PreferredHeight => _series.Count > 1 ? 232 : 208;

    private double _plotLeft;
    private double _plotRight;
    private int _hover = -1;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int count = _series.Count == 0 ? 0 : _series.Max(s => s.Points.Count);
        double span = _plotRight - _plotLeft;
        int index = count <= 1 || span <= 0 ? -1 : (int)Math.Round((e.GetPosition(this).X - _plotLeft) / span * (count - 1));
        SetHover(ref _hover, index >= 0 && index < count ? index : -1);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        SetHover(ref _hover, -1);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        int pointCount = _series.Count == 0 ? 0 : _series.Max(s => s.Points.Count);
        if (pointCount == 0 || width < 40 || height < 60)
        {
            return;
        }

        Brush muted = ThemeBrush("Blocker.Text.Muted", Color.FromRgb(0x85, 0x8B, 0x9A));
        Brush secondary = ThemeBrush("Blocker.Text.Secondary", Color.FromRgb(0x9A, 0xA0, 0xAE));
        Brush primary = ThemeBrush("Blocker.Text.Primary", Color.FromRgb(0xEE, 0xF0, 0xF4));
        Brush card = ThemeBrush("Blocker.Bg.Card", Color.FromRgb(0x0B, 0x0C, 0x0F));
        Typeface mono = MonoFace();
        Typeface ui = UiFace();
        Pen grid = HairPen();

        double min = _series.Min(s => s.Points.Count == 0 ? 0 : s.Points.Min(p => p.Value));
        double max = _series.Max(s => s.Points.Count == 0 ? 0 : s.Points.Max(p => p.Value));
        AxisScale axis = ChartScale.Nice(min, max, includeZero: min >= 0 && min < max * 0.6);

        double labelWidth = axis.Ticks.Max(t => Text(ChartScale.FormatValue(t), mono, muted).Width);
        double left = labelWidth + PlotGap;
        double legendHeight = _series.Count > 1 ? 22 : 0;
        double top = 18;
        double bottom = height - 22 - legendHeight;
        double plotWidth = width - left - 12;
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

        foreach (double tick in axis.Ticks)
        {
            double y = Crisp(Y(tick));
            dc.DrawLine(grid, new Point(left, y), new Point(width, y));
            FormattedText label = Text(ChartScale.FormatValue(tick), mono, muted);
            dc.DrawText(label, new Point(left - PlotGap - label.Width, y - (label.Height / 2)));
        }

        UiSeries labelSource = _series.OrderByDescending(s => s.Points.Count).First();
        double step = pointCount == 1 ? plotWidth : plotWidth / (pointCount - 1);
        int labelEvery = Math.Max(1, (int)Math.Ceiling(56 / step));
        for (int i = 0; i < labelSource.Points.Count; i += labelEvery)
        {
            FormattedText category = Text(labelSource.Points[i].Label, ui, muted, step * labelEvery);
            double cx = Math.Clamp(X(i) - (category.Width / 2), left, Math.Max(left, width - category.Width));
            dc.DrawText(category, new Point(cx, bottom + 6));
        }

        for (int s = 0; s < _series.Count; s++)
        {
            UiSeries series = _series[s];
            if (series.Points.Count == 0)
            {
                continue;
            }

            Brush stroke = ThemeBrush(UiMetrics.SeriesKey(s), Color.FromRgb(0x5F, 0x6F, 0x2E));
            var line = new StreamGeometry();
            using (StreamGeometryContext ctx = line.Open())
            {
                ctx.BeginFigure(new Point(X(0), RevealedY(series.Points[0].Value)), false, false);
                for (int i = 1; i < series.Points.Count; i++)
                {
                    ctx.LineTo(new Point(X(i), RevealedY(series.Points[i].Value)), true, true);
                }
            }

            line.Freeze();
            var pen = new Pen(stroke, 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawGeometry(null, pen, line);

            var ring = new Pen(stroke, 2);
            int last = series.Points.Count - 1;
            foreach (int i in new[] { last, _hover }.Distinct())
            {
                if (i < 0 || i > last)
                {
                    continue;
                }

                dc.DrawEllipse(card, ring, new Point(X(i), RevealedY(series.Points[i].Value)), 4, 4);
            }

            if (_series.Count == 1)
            {
                int shown = _hover >= 0 && _hover <= last ? _hover : last;
                FormattedText value = Text(ChartScale.FormatValue(series.Points[shown].Value, _suffix), mono, primary);
                double vx = Math.Clamp(X(shown) - (value.Width / 2), left, width - value.Width);
                dc.PushOpacity(Reveal);
                dc.DrawText(value, new Point(vx, Math.Max(0, RevealedY(series.Points[shown].Value) - value.Height - 8)));
                dc.Pop();
            }
        }

        if (_series.Count > 1)
        {
            double x = left;
            double y = height - 15;
            for (int s = 0; s < _series.Count; s++)
            {
                Brush swatch = ThemeBrush(UiMetrics.SeriesKey(s), Color.FromRgb(0x5F, 0x6F, 0x2E));
                FormattedText name = Text(_series[s].Name, ui, secondary, 140);
                if (x + 16 + name.Width > width)
                {
                    break;
                }

                dc.DrawRoundedRectangle(swatch, null, new Rect(x, y + 2, 8, 8), 4, 4);
                dc.DrawText(name, new Point(x + 14, y - 1));
                x += 14 + name.Width + 16;
            }
        }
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
