using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Path = Avalonia.Controls.Shapes.Path;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Blocker.UI.Sdk;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Bar, line, donut and heatmap charts with their shared title and summary wrapper.</summary>
internal static class ChartVisuals
{
    internal static Control BuildBarChart(UiBarChart chart, bool animate = false)
    {
        var element = new BarChartElement(chart.Points, chart.ValueSuffix) { HorizontalAlignment = HorizontalAlignment.Stretch };
        if (animate)
        {
            element.PlayReveal();
        }

        string summary = string.Join(", ", chart.Points.Select(p => p.Label + " " + ChartScale.FormatValue(p.Value, chart.ValueSuffix)));
        return WithChartTitle(element, chart.Title, summary);
    }

    internal static Control BuildLineChart(UiLineChart chart, bool animate = false)
    {
        var element = new LineChartElement(chart.Series, chart.ValueSuffix) { HorizontalAlignment = HorizontalAlignment.Stretch };
        if (animate)
        {
            element.PlayReveal();
        }

        string summary = string.Join("; ", chart.Series.Select(s => s.Name + ": " + string.Join(", ", s.Points.Select(p => p.Label + " " + ChartScale.FormatValue(p.Value, chart.ValueSuffix)))));
        return WithChartTitle(element, chart.Title, summary);
    }

    internal static Control BuildDonutChart(UiDonutChart chart, bool animate = false)
    {
        const double diameter = 160;
        double thickness = DonutMath.Thickness(diameter);
        double outer = diameter / 2;
        double inner = outer - thickness;
        double[] values = [.. chart.Slices.Select(s => s.Value)];
        IReadOnlyList<DonutArc> arcs = DonutMath.Arcs(values);
        double total = values.Where(v => double.IsFinite(v) && v > 0).Sum();

        var ring = new Grid { Width = diameter, Height = diameter, VerticalAlignment = VerticalAlignment.Center };
        var canvas = new Canvas { Width = diameter, Height = diameter };
        if (total <= 0)
        {
            var empty = new Ellipse { Width = diameter - thickness, Height = diameter - thickness, StrokeThickness = thickness };
            Resource(empty, Shape.StrokeProperty, "Blocker.Bg.Raised");
            Canvas.SetLeft(empty, thickness / 2);
            Canvas.SetTop(empty, thickness / 2);
            canvas.Children.Add(empty);
        }
        else
        {
            for (int i = 0; i < arcs.Count; i++)
            {
                if (arcs[i].Sweep <= 0)
                {
                    continue;
                }

                UiDataPoint slice = chart.Slices[i];
                var path = new Path
                {
                    Data = DonutSlice(outer, inner, arcs[i]),
                    StrokeThickness = 2,
                    StrokeJoin = PenLineJoin.Round,
                };
                ToolTip.SetTip(path, slice.Label + ": " + ChartScale.FormatValue(slice.Value) + " (" + DonutMath.Percent(arcs[i].Fraction) + ")");
                Resource(path, Shape.FillProperty, UiMetrics.SeriesKey(i));
                Resource(path, Shape.StrokeProperty, "Blocker.Bg.Card");
                canvas.Children.Add(path);
            }
        }

        ChartReveal.FadeIn(canvas, animate);
        ring.Children.Add(canvas);
        var center = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        string centerValue = total <= 0 ? "No data" : chart.CenterValue ?? string.Empty;
        if (centerValue.Length > 0)
        {
            TextBlock big = Styled(new TextBlock { Text = centerValue, TextAlignment = TextAlignment.Center }, "Blocker.Text.Mono");
            big.FontSize = total <= 0 ? 12 : 26;
            big.FontWeight = FontWeight.Normal;
            Resource(big, TextBlock.ForegroundProperty, total <= 0 ? "Blocker.Text.Muted" : "Blocker.Text.Primary");
            center.Children.Add(big);
        }

        if (total > 0 && !string.IsNullOrEmpty(chart.CenterLabel))
        {
            TextBlock caption = Caption(chart.CenterLabel);
            caption.TextAlignment = TextAlignment.Center;
            caption.MaxWidth = inner * 1.6;
            caption.TextTrimming = TextTrimming.CharacterEllipsis;
            center.Children.Add(caption);
        }

        ring.Children.Add(center);

        var legend = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24, 0, 0, 0) };
        for (int i = 0; i < chart.Slices.Count; i++)
        {
            UiDataPoint slice = chart.Slices[i];
            var row = new Grid { Margin = new Thickness(0, i == 0 ? 0 : 6, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 40 });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var swatch = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            Resource(swatch, Border.BackgroundProperty, UiMetrics.SeriesKey(i));
            TextBlock name = Caption(slice.Label);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.Margin = new Thickness(0, 0, 16, 0);
            Resource(name, TextBlock.ForegroundProperty, "Blocker.Text.Secondary");
            string text = ChartScale.FormatValue(slice.Value) + (total > 0 ? "  " + DonutMath.Percent(arcs[i].Fraction) : string.Empty);
            TextBlock value = Styled(new TextBlock { Text = text }, "Blocker.Text.Mono");
            value.FontSize = 12;
            Grid.SetColumn(name, 1);
            Grid.SetColumn(value, 2);
            row.Children.Add(swatch);
            row.Children.Add(name);
            row.Children.Add(value);
            legend.Children.Add(row);
        }

        var layout = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(legend, 1);
        layout.Children.Add(ring);
        layout.Children.Add(legend);

        string summary = total <= 0
            ? "No data"
            : string.Join(", ", chart.Slices.Select((s, i) => s.Label + " " + ChartScale.FormatValue(s.Value) + " (" + DonutMath.Percent(arcs[i].Fraction) + ")"));
        return WithChartTitle(layout, chart.Title, summary);
    }

    internal static Geometry DonutSlice(double outer, double inner, DonutArc arc)
    {
        double end = arc.StartAngle + arc.Sweep;
        (double X, double Y) p1 = DonutMath.ArcPoint(outer, outer, outer, arc.StartAngle);
        (double X, double Y) p2 = DonutMath.ArcPoint(outer, outer, outer, end);
        (double X, double Y) p3 = DonutMath.ArcPoint(outer, outer, inner, end);
        (double X, double Y) p4 = DonutMath.ArcPoint(outer, outer, inner, arc.StartAngle);
        bool large = arc.Sweep > 180;
        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(p1.X, p1.Y), true);
            ctx.ArcTo(new Point(p2.X, p2.Y), new Size(outer, outer), 0, large, SweepDirection.Clockwise);
            ctx.LineTo(new Point(p3.X, p3.Y));
            ctx.ArcTo(new Point(p4.X, p4.Y), new Size(inner, inner), 0, large, SweepDirection.CounterClockwise);
            ctx.EndFigure(true);
        }

        return geometry;
    }

    internal static Control BuildHeatmap(UiHeatmap map, bool animate = false)
    {
        // Columns share the width of the card; cells are wide rather than square so the map reads as a band, not a thumbnail.
        const double cell = 22;
        const double gap = 3;
        double max = HeatmapMath.Max(map.Values);
        int rows = map.RowLabels.Count;
        int cols = map.ColumnLabels.Count;

        var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (int c = 0; c < cols; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        for (int r = 0; r <= rows; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = r == 0 ? GridLength.Auto : new GridLength(cell + gap) });
        }

        for (int c = 0; c < cols; c++)
        {
            if (string.IsNullOrEmpty(map.ColumnLabels[c]))
            {
                continue;
            }

            TextBlock label = Caption(map.ColumnLabels[c]);
            label.FontSize = 10;
            label.TextWrapping = TextWrapping.NoWrap;
            label.HorizontalAlignment = HorizontalAlignment.Left;
            label.Margin = new Thickness(0, 0, 0, 4);
            Grid.SetColumn(label, c + 1);
            grid.Children.Add(label);
        }

        for (int r = 0; r < rows; r++)
        {
            if (!string.IsNullOrEmpty(map.RowLabels[r]))
            {
                TextBlock label = Caption(map.RowLabels[r]);
                label.FontSize = 10;
                label.VerticalAlignment = VerticalAlignment.Center;
                label.Margin = new Thickness(0, 0, 8, 0);
                Grid.SetRow(label, r + 1);
                grid.Children.Add(label);
            }

            for (int c = 0; c < cols; c++)
            {
                double value = r < map.Values.Count && c < map.Values[r].Count ? map.Values[r][c] : 0;
                Border box = HeatCell(HeatmapMath.Intensity(value, max), double.NaN, cell);
                box.Margin = new Thickness(0, 0, gap, gap);
                ToolTip.SetTip(box, map.RowLabels[r] + " · " + map.ColumnLabels[c] + ": " + ChartScale.FormatValue(value, map.ValueSuffix));
                Grid.SetRow(box, r + 1);
                Grid.SetColumn(box, c + 1);
                grid.Children.Add(box);
            }
        }

        var legend = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        TextBlock less = Caption("Less");
        less.FontSize = 10;
        Resource(less, TextBlock.ForegroundProperty, "Blocker.Text.Secondary");
        less.Margin = new Thickness(0, 0, 6, 0);
        less.VerticalAlignment = VerticalAlignment.Center;
        legend.Children.Add(less);
        foreach (double step in new[] { 0, 0.25, 0.5, 0.75, 1 })
        {
            Border swatch = HeatCell(step, 12, 12);
            swatch.Margin = new Thickness(0, 0, 3, 0);
            legend.Children.Add(swatch);
        }

        TextBlock more = Caption("More");
        more.FontSize = 10;
        Resource(more, TextBlock.ForegroundProperty, "Blocker.Text.Secondary");
        more.Margin = new Thickness(3, 0, 0, 0);
        more.VerticalAlignment = VerticalAlignment.Center;
        legend.Children.Add(more);

        ChartReveal.FadeIn(grid, animate);
        var stack = new StackPanel();
        stack.Children.Add(grid);
        stack.Children.Add(legend);
        string summary = string.Join("; ", map.RowLabels.Select((row, r) => row + ": " + string.Join(", ", map.Values[r].Select(v => ChartScale.FormatValue(v, map.ValueSuffix)))));
        return WithChartTitle(stack, map.Title, summary);
    }

    internal static Border HeatCell(double intensity, double width, double height)
    {
        var box = new Border { Width = width, Height = height, CornerRadius = new CornerRadius(2) };
        if (intensity <= 0)
        {
            (byte r, byte g, byte b) = HeatmapMath.Blend(0);
            box.Background = new ImmutableSolidColorBrush(Color.FromRgb(r, g, b));
        }
        else
        {
            (byte r, byte g, byte b) = HeatmapMath.Blend(HeatmapMath.Lift(intensity));
            box.Background = new ImmutableSolidColorBrush(Color.FromRgb(r, g, b));
        }

        return box;
    }

    internal static T Resource<T>(T element, AvaloniaProperty property, string key)
        where T : AvaloniaObject
    {
        element.Bind(property, new DynamicResourceExtension(key));
        return element;
    }

    internal static Control WithChartTitle(Control chart, string? title, string summary)
    {
        AutomationProperties.SetName(chart, title ?? "Chart");
        AutomationProperties.SetHelpText(chart, summary);
        if (string.IsNullOrEmpty(title))
        {
            return chart;
        }

        var stack = new StackPanel();
        TextBlock heading = Styled(new TextBlock { Text = title, Margin = new Thickness(0, 0, 0, 10) }, "Blocker.Text.CardTitle");
        stack.Children.Add(heading);
        stack.Children.Add(chart);
        return stack;
    }

}
