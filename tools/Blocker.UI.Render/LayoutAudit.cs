using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Blocker.UI.Render;

/// <summary>
/// Deterministic "crooked element" detector: finds top-level controls that sit in one row but differ in height or vertical centre,
/// heights outside the design scale, and trimmed text. Writes <c>layout-audit/&lt;shot&gt;.txt</c> and a running <c>summary.txt</c>.
/// </summary>
internal sealed class LayoutAudit
{
    private static readonly double[] DesignHeights = [24, 32, 36, 44];
    private readonly string _directory;
    private readonly SortedDictionary<string, string> _summary = new(StringComparer.Ordinal);

    public LayoutAudit(string outputDirectory)
    {
        _directory = Path.Combine(outputDirectory, "layout-audit");
        _ = Directory.CreateDirectory(_directory);
    }

    public void Run(Window window, string shot)
    {
        string[] lines = [.. Collect(window)];
        File.WriteAllLines(Path.Combine(_directory, shot + ".txt"), lines);
        _summary[shot] = string.Join(" ", new[] { "height", "centre", "size", "clip", "stroke" }.Select(kind => $"{kind}={lines.Count(l => l.StartsWith(kind + ":", StringComparison.Ordinal))}"));
        File.WriteAllLines(Path.Combine(_directory, "summary.txt"), _summary.Select(pair => $"{pair.Key,-32} {pair.Value}"));
    }

    /// <summary>Finds the crooked, trimmed and cut-off elements of the window as <c>kind: text</c> lines, top to bottom.</summary>
    /// <param name="window">The shown window.</param>
    /// <param name="onScreenOnly">Leaves out text and strokes a person cannot see: hidden, transparent or scrolled out of the window.</param>
    /// <returns>The distinct findings.</returns>
    public static IEnumerable<string> Collect(Window window, bool onScreenOnly = false)
    {
        window.UpdateLayout();
        List<(double Y, double X, string Kind, string Text)> findings = [];
        HashSet<string> seenRows = [];
        foreach (Panel panel in Descendants(window).OfType<Panel>().Where(p => p.TemplatedParent is null && IsRowPanel(p)))
        {
            List<(Control Element, Control Child)> members = [];
            foreach (Control child in VisibleChildren(panel))
            {
                members.AddRange(Slot(child, panel).Where(e => IsLineLevel(child, e)).Select(e => (e, child)));
            }

            foreach (List<Control> row in Rows(window, panel, members).Where(r => seenRows.Add(string.Join("|", r.Select(Id)))))
            {
                Describe(window, row, findings);
            }
        }

        foreach (TextBlock block in Descendants(window).OfType<TextBlock>().Where(b => b.TemplatedParent is null && b.IsVisible && b.Bounds.Width > 0 && (!onScreenOnly || IsOnScreen(window, b))))
        {
            if (ClipReason(window, block) is { } reason)
            {
                Rect bounds = BoundsIn(window, block);
                findings.Add((bounds.Y, bounds.X, "clip", $"{reason}: [{Name(block)} {Format(bounds)}]"));
            }
        }

        foreach (Border border in Descendants(window).OfType<Border>().Where(b => b.IsVisible && b.Bounds.Width > 0 && IsStroked(b) && (!onScreenOnly || IsOnScreen(window, b))))
        {
            if (StrokeClipReason(window, border) is { } reason)
            {
                Rect bounds = BoundsIn(window, border);
                findings.Add((bounds.Y, bounds.X, "stroke", $"{reason}: [{Name(border)} {Format(bounds)}]"));
            }
        }

        return findings.OrderBy(f => f.Y).ThenBy(f => f.X).ThenBy(f => f.Text, StringComparer.Ordinal).Select(f => $"{f.Kind}: {f.Text}").Distinct();
    }

    private static void Describe(Window window, List<Control> row, List<(double, double, string, string)> findings)
    {
        Control[] ordered = [.. row.OrderBy(e => BoundsIn(window, e).X)];
        Rect[] bounds = [.. ordered.Select(e => BoundsIn(window, e))];
        string list = string.Join(" vs ", ordered.Select((e, i) => $"[{Name(e)} {Format(bounds[i])}]"));
        double y = bounds.Min(b => b.Y);
        double x = bounds.Min(b => b.X);
        if (bounds.Max(b => b.Height) - bounds.Min(b => b.Height) > 0.5)
        {
            findings.Add((y, x, "height", list));
        }

        if (bounds.Max(b => b.Y + (b.Height / 2)) - bounds.Min(b => b.Y + (b.Height / 2)) > 1)
        {
            findings.Add((y, x, "centre", list));
        }

        for (int i = 0; i < ordered.Length; i++)
        {
            if (ordered[i] is not (Border or CheckBox or ToggleSwitch) && !DesignHeights.Any(h => Math.Abs(h - bounds[i].Height) < 0.5))
            {
                findings.Add((bounds[i].Y, bounds[i].X, "size", $"[{Name(ordered[i])} {Format(bounds[i])}]"));
            }
        }
    }

    private static IEnumerable<List<Control>> Rows(Window window, Panel panel, List<(Control Element, Control Child)> members)
    {
        List<List<(Control Element, Control Child)>> groups = [];
        foreach (var member in members.OrderBy(m => BoundsIn(window, m.Element).Y))
        {
            Rect rect = BoundsIn(window, member.Element);
            List<(Control Element, Control Child)>? home = groups.FirstOrDefault(g => g.All(o =>
                (panel is not Grid || Grid.GetRow(o.Child) == Grid.GetRow(member.Child)) && SameLine(BoundsIn(window, o.Element), rect)));
            if (home is null)
            {
                groups.Add([member]);
            }
            else
            {
                home.Add(member);
            }
        }

        return groups.Where(g => g.Select(m => m.Child).Distinct().Count() > 1).Select(g => g.Select(m => m.Element).ToList());
    }

    // A control deep inside a tall container (a page column) belongs to the rows of its own inner panels, not to this one.
    private static bool IsLineLevel(Control child, Control control) =>
        ReferenceEquals(child, control) || child.Bounds.Height <= (control.Bounds.Height * 1.5) + 8;

    private static bool SameLine(Rect a, Rect b) => Contains(a, Centre(b)) && Contains(b, Centre(a));

    private static double Centre(Rect rect) => rect.Y + (rect.Height / 2);

    private static bool Contains(Rect rect, double y) => y > rect.Top && y < rect.Bottom;

    private static bool IsRowPanel(Panel panel) => panel switch
    {
        StackPanel stack => stack.Orientation == Orientation.Horizontal,
        WrapPanel wrap => wrap.Orientation == Orientation.Horizontal,
        DockPanel or Grid => true,
        _ => false,
    };

    private static bool IsControl(Visual element, Visual? parent) => element switch
    {
        Button or TextBox or ComboBox or NumericUpDown or AutoCompleteBox or ToggleSwitch => true,
        ListBoxItem => parent is StackPanel { Orientation: Orientation.Horizontal } or WrapPanel { Orientation: Orientation.Horizontal },
        _ => false,
    };

    private static bool IsRoundedFill(Control element) => element is Border { CornerRadius: var radius, Background: not null } && radius != default;

    private static IEnumerable<Control> VisibleChildren(Visual parent) =>
        parent.GetVisualChildren().OfType<Control>().Where(c => c.IsVisible && c.Bounds.Width > 0 && c.Bounds.Height > 0);

    // The controls a direct child of a row panel stands for: itself, or the top-level controls inside it (never inside a control).
    private static IEnumerable<Control> Slot(Control child, Visual parent)
    {
        if (IsControl(child, parent) || (IsRoundedFill(child) && VisibleChildren(parent).Any(c => IsControl(c, parent))))
        {
            return [child];
        }

        return TopLevelControls(child);
    }

    private static IEnumerable<Control> TopLevelControls(Visual node)
    {
        Control[] kids = [.. VisibleChildren(node)];
        bool hasControl = kids.Any(k => IsControl(k, node));
        foreach (Control kid in kids)
        {
            if (IsControl(kid, node) || (hasControl && IsRoundedFill(kid)))
            {
                yield return kid;
            }

            if (!IsControl(kid, node))
            {
                foreach (Control inner in TopLevelControls(kid))
                {
                    yield return inner;
                }
            }
        }
    }

    private static IEnumerable<Visual> Descendants(Visual root)
    {
        yield return root;
        foreach (Visual child in root.GetVisualChildren())
        {
            foreach (Visual inner in Descendants(child))
            {
                yield return inner;
            }
        }
    }

    private static string? ClipReason(Window window, TextBlock block)
    {
        if (block.TextTrimming != TextTrimming.None && block.TextWrapping == TextWrapping.NoWrap && !string.IsNullOrEmpty(block.Text))
        {
            var text = new FormattedText(block.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch), block.FontSize, Brushes.Black);
            if (text.WidthIncludingTrailingWhitespace > block.Bounds.Width + 0.5)
            {
                return "trimmed";
            }
        }

        Rect own = BoundsIn(window, block);
        for (Visual? up = block.GetVisualParent(); up is not null and not Window; up = up.GetVisualParent())
        {
            if (up is Control { ClipToBounds: true } clipper)
            {
                Rect clip = BoundsIn(window, clipper);
                if (own.Right > clip.Right + 0.5 || own.Bottom > clip.Bottom + 0.5)
                {
                    return "overflows " + clipper.GetType().Name;
                }
            }
        }

        return null;
    }

    private static bool IsOnScreen(Window window, Control element) =>
        Explore.ControlProbe.IsShown(element) && Explore.ControlProbe.VisibleRect(window, element) is { Width: > 0, Height: > 0 };

    private static bool IsStroked(Border border) => border.BorderBrush is not null && border.BorderThickness != default;

    private static string? StrokeClipReason(Window window, Border border)
    {
        Rect own = BoundsIn(window, border);
        bool scrolled = false;
        for (Visual? up = border.GetVisualParent(); up is not null and not Window; up = up.GetVisualParent())
        {
            scrolled |= up is Avalonia.Controls.Presenters.ScrollContentPresenter or ScrollViewer;
            if (up is not Control clipper || !(clipper.ClipToBounds || clipper.Clip is not null))
            {
                continue;
            }

            Rect clip = clipper.Clip is { } geometry && clipper.TransformToVisual(window) is { } toWindow
                ? geometry.Bounds.TransformToAABB(toWindow)
                : BoundsIn(window, clipper);
            bool scrolls = scrolled;
            if (own.X < clip.X - 0.5 || own.Right > clip.Right + 0.5 || (!scrolls && (own.Y < clip.Y - 0.5 || own.Bottom > clip.Bottom + 0.5)))
            {
                return $"stroke cut by {clipper.GetType().Name} {Format(clip)}";
            }
        }

        return null;
    }

    private static Rect BoundsIn(Window window, Control element) =>
        element.TransformToVisual(window) is { } transform ? new Rect(0, 0, element.Bounds.Width, element.Bounds.Height).TransformToAABB(transform) : element.Bounds;

    private static string Name(Control element) =>
        new[] { AutomationProperties.GetName(element), (element as ContentControl)?.Content as string, (element as TextBlock)?.Text, element.Name, element.GetType().Name }
            .First(s => !string.IsNullOrWhiteSpace(s))!;

    private static string Id(Control element) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(element).ToString(CultureInfo.InvariantCulture);

    private static string Format(Rect rect) => $"{Round(rect.Width)}x{Round(rect.Height)} @ ({Round(rect.X)},{Round(rect.Y)})";

    private static string Round(double value) => (Math.Round(value * 2) / 2).ToString("0.#", CultureInfo.InvariantCulture);
}
