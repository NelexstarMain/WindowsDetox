using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using System.Runtime.InteropServices;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

public sealed class InsightsNarrowWidthTests
{
    // Insights page content width = window width - 240 nav rail - 2 x 40 page padding (580 at 900 px, 780 at 1100 px, 1040 at 1360 px).
    public static TheoryData<double> PageWidths => new() { 580, 780, 1040 };

    [Theory]
    [MemberData(nameof(PageWidths))]
    public async Task Outcomes_legend_names_are_shown_in_full_inside_the_card(double pageWidth)
    {
        List<string> problems = [];

        await HeadlessUi.RunAsync(() =>
        {
            Grid host = Show(Ui.Grid(2, TopAppsSection(), OutcomesSection()), pageWidth);
            foreach (TextBlock text in host.GetVisualDescendants().OfType<TextBlock>().Where(t => LegendTexts.Contains(t.Text)))
            {
                TextBlock probe = new() { Text = text.Text, FontSize = text.FontSize, FontFamily = text.FontFamily, FontWeight = text.FontWeight, TextWrapping = TextWrapping.NoWrap };
                probe.Measure(Size.Infinity);
                if (probe.DesiredSize.Width > text.Bounds.Width + 0.5)
                {
                    problems.Add($"'{text.Text}' needs {probe.DesiredSize.Width:0.#} px but is arranged {text.Bounds.Width:0.#} px");
                }

                if (text.TextLayout.TextLines.Count != 1)
                {
                    problems.Add($"'{text.Text}' wraps to {text.TextLayout.TextLines.Count} lines");
                }

                double right = text.TranslatePoint(new Point(text.Bounds.Width, 0), host)?.X ?? double.NaN;
                if (right > pageWidth + 0.5)
                {
                    problems.Add($"'{text.Text}' ends at {right:0.#} px, outside the {pageWidth} px card area");
                }
            }
        });

        Assert.True(problems.Count == 0, $"at page width {pageWidth}: " + string.Join("; ", problems));
    }

    [Theory]
    [MemberData(nameof(PageWidths))]
    public async Task Focus_chart_x_axis_labels_do_not_touch_each_other(double pageWidth)
    {
        IReadOnlyList<(int Start, int End)> runs = [];

        await HeadlessUi.RunAsync(() =>
        {
            Grid host = Show(FocusChartSection(), pageWidth);
            LineChartElement chart = host.GetVisualDescendants().OfType<LineChartElement>().Single();
            runs = InkRuns(host, chart, bandHeight: 16, maxGapInsideLabel: 6);
        });

        Assert.True(runs.Count >= 2, "no axis labels were drawn");
        double median = runs.Select(r => (double)(r.End - r.Start)).Order().ElementAt(runs.Count / 2);
        string widths = string.Join(", ", runs.Select(r => $"{r.Start}-{r.End}"));
        Assert.True(
            runs.All(r => r.End - r.Start <= median * 1.4),
            $"at page width {pageWidth} two axis labels run together (a label cluster is wider than 1.4 x the median label {median} px): {widths}");
    }

    private static readonly string[] LegendNames = ["Completed", "Ended early", "Other"];
    private static readonly string[] LegendValues = ["21  72.4%", "6  20.7%", "2  6.9%"];
    private static readonly HashSet<string?> LegendTexts = [.. LegendNames, .. LegendValues];

    /// <summary>Renders the page to pixels and returns the horizontal extents of ink in the band at the bottom of the chart (the x-axis labels), merging gaps up to maxGapInsideLabel (a word space).</summary>
    private static List<(int Start, int End)> InkRuns(Grid host, Control chart, int bandHeight, int maxGapInsideLabel)
    {
        host.Background = Brushes.Black;
        PixelSize size = new((int)Math.Ceiling(host.Bounds.Width), (int)Math.Ceiling(host.Bounds.Height));
        using RenderTargetBitmap target = new(size, new Vector(96, 96));
        target.Render(host);
        using WriteableBitmap copy = new(size, new Vector(96, 96), target.Format, AlphaFormat.Premul);
        using ILockedFramebuffer frame = copy.Lock();
        target.CopyPixels(frame);

        Point origin = chart.TranslatePoint(default, host)!.Value;
        int top = (int)(origin.Y + chart.Bounds.Height) - bandHeight;
        int left = (int)origin.X;
        bool[] inked = new bool[(int)chart.Bounds.Width];
        for (int y = top; y < top + bandHeight; y++)
        {
            for (int x = 0; x < inked.Length; x++)
            {
                int offset = (y * frame.RowBytes) + ((left + x) * 4);
                int brightest = Math.Max(Marshal.ReadByte(frame.Address, offset), Math.Max(Marshal.ReadByte(frame.Address, offset + 1), Marshal.ReadByte(frame.Address, offset + 2)));
                inked[x] |= brightest > 25;
            }
        }

        List<(int Start, int End)> runs = [];
        int start = -1;
        int lastInk = -1;
        for (int x = 0; x < inked.Length; x++)
        {
            if (!inked[x])
            {
                continue;
            }

            if (start >= 0 && x - lastInk > maxGapInsideLabel)
            {
                runs.Add((start, lastInk));
                start = -1;
            }

            start = start < 0 ? x : start;
            lastInk = x;
        }

        if (start >= 0)
        {
            runs.Add((start, lastInk));
        }

        return runs;
    }

    private static UiNode FocusChartSection() =>
        Ui.Column(
            Ui.Text("Focus, 14 days", UiTextStyle.Subtitle),
            new UiLineChart([new UiSeries("Focus minutes", [.. Enumerable.Range(10, 14).Select(day => Ui.Point($"Nov {day}", ((day * 37) % 300) + 20))])], null, "min"));

    private static UiNode TopAppsSection() =>
        Ui.Column(Ui.Text("Top blocked apps", UiTextStyle.Subtitle), new UiBarChart([.. Enumerable.Range(0, 5).Select(i => Ui.Point("app" + i + ".exe", 50 - (i * 7)))], null, null));

    private static UiNode OutcomesSection() =>
        Ui.Column(
            Ui.Text("Outcomes", UiTextStyle.Subtitle),
            new UiDonutChart([Ui.Point("Completed", 21), Ui.Point("Ended early", 6), Ui.Point("Other", 2)], null, "29", "sessions"));

    private static Grid Show(UiNode node, double width)
    {
        Grid slot = new() { Width = width, Height = 500, ClipToBounds = true };
        slot.Children.Add(new UiNodeView { IsFlat = true, VerticalAlignment = VerticalAlignment.Top, Node = node });
        HeadlessUi.Layout(slot, width, 500);
        return slot;
    }
}
