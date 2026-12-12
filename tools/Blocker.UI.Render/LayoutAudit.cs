using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Fluent = Wpf.Ui.Controls;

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
        window.UpdateLayout();
        List<(double Y, double X, string Kind, string Text)> findings = [];
        HashSet<string> seenRows = [];
        foreach (Panel panel in Descendants(window).OfType<Panel>().Where(p => p.TemplatedParent is null && IsRowPanel(p)))
        {
            List<(FrameworkElement Element, UIElement Child)> members = [];
            foreach (UIElement child in VisibleChildren(panel))
            {
                members.AddRange(Slot(child, panel).Where(e => IsLineLevel(child, e)).Select(e => (e, child)));
            }

            foreach (List<FrameworkElement> row in Rows(window, panel, members).Where(r => seenRows.Add(string.Join("|", r.Select(Id)))))
            {
                Describe(window, row, findings);
            }
        }

        foreach (TextBlock block in Descendants(window).OfType<TextBlock>().Where(b => b.TemplatedParent is null && b.IsVisible && b.ActualWidth > 0))
        {
            if (ClipReason(window, block) is { } reason)
            {
                Rect bounds = BoundsIn(window, block);
                findings.Add((bounds.Y, bounds.X, "clip", $"{reason}: [{Name(block)} {Format(bounds)}]"));
            }
        }

        string[] lines = [.. findings.OrderBy(f => f.Y).ThenBy(f => f.X).ThenBy(f => f.Text, StringComparer.Ordinal).Select(f => $"{f.Kind}: {f.Text}").Distinct()];
        File.WriteAllLines(Path.Combine(_directory, shot + ".txt"), lines);
        _summary[shot] = string.Join(" ", new[] { "height", "centre", "size", "clip" }.Select(kind => $"{kind}={lines.Count(l => l.StartsWith(kind + ":", StringComparison.Ordinal))}"));
        File.WriteAllLines(Path.Combine(_directory, "summary.txt"), _summary.Select(pair => $"{pair.Key,-32} {pair.Value}"));
    }

    private static void Describe(Window window, List<FrameworkElement> row, List<(double, double, string, string)> findings)
    {
        FrameworkElement[] ordered = [.. row.OrderBy(e => BoundsIn(window, e).X)];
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
            if (ordered[i] is not (Border or CheckBox or Fluent.ToggleSwitch) && !DesignHeights.Any(h => Math.Abs(h - bounds[i].Height) < 0.5))
            {
                findings.Add((bounds[i].Y, bounds[i].X, "size", $"[{Name(ordered[i])} {Format(bounds[i])}]"));
            }
        }
    }

    private static IEnumerable<List<FrameworkElement>> Rows(Window window, Panel panel, List<(FrameworkElement Element, UIElement Child)> members)
    {
        List<List<(FrameworkElement Element, UIElement Child)>> groups = [];
        foreach (var member in members.OrderBy(m => BoundsIn(window, m.Element).Y))
        {
            Rect rect = BoundsIn(window, member.Element);
            List<(FrameworkElement Element, UIElement Child)>? home = groups.FirstOrDefault(g => g.All(o =>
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
    private static bool IsLineLevel(UIElement child, FrameworkElement control) =>
        ReferenceEquals(child, control) || child.RenderSize.Height <= (control.ActualHeight * 1.5) + 8;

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

    private static bool IsControl(DependencyObject element, DependencyObject? parent) => element switch
    {
        ButtonBase or TextBoxBase or PasswordBox or ComboBox or Fluent.NumberBox or Fluent.AutoSuggestBox or Fluent.ToggleSwitch => true,
        ListBoxItem => parent is StackPanel { Orientation: Orientation.Horizontal } or WrapPanel { Orientation: Orientation.Horizontal },
        _ => false,
    };

    private static bool IsRoundedFill(UIElement element) => element is Border { CornerRadius: var radius, Background: not null } && radius != default;

    private static IEnumerable<UIElement> VisibleChildren(DependencyObject parent) =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent)).Select(i => VisualTreeHelper.GetChild(parent, i)).OfType<UIElement>()
            .Where(c => c.IsVisible && c is not FrameworkElement { ActualWidth: 0 } and not FrameworkElement { ActualHeight: 0 });

    // The controls a direct child of a row panel stands for: itself, or the top-level controls inside it (never inside a control).
    private static IEnumerable<FrameworkElement> Slot(UIElement child, DependencyObject parent)
    {
        if (child is FrameworkElement fe && (IsControl(child, parent) || (IsRoundedFill(child) && VisibleChildren(parent).Any(c => IsControl(c, parent)))))
        {
            return [fe];
        }

        return TopLevelControls(child);
    }

    private static IEnumerable<FrameworkElement> TopLevelControls(DependencyObject node)
    {
        UIElement[] kids = [.. VisibleChildren(node)];
        bool hasControl = kids.Any(k => IsControl(k, node));
        foreach (UIElement kid in kids.OfType<UIElement>())
        {
            if (kid is FrameworkElement fe && (IsControl(kid, node) || (hasControl && IsRoundedFill(kid))))
            {
                yield return fe;
            }

            if (!IsControl(kid, node))
            {
                foreach (FrameworkElement inner in TopLevelControls(kid))
                {
                    yield return inner;
                }
            }
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            foreach (DependencyObject inner in Descendants(VisualTreeHelper.GetChild(root, i)))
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
                new Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch), block.FontSize, Brushes.Black, VisualTreeHelper.GetDpi(block).PixelsPerDip);
            if (text.WidthIncludingTrailingWhitespace > block.ActualWidth + 0.5)
            {
                return "trimmed";
            }
        }

        Rect own = BoundsIn(window, block);
        for (DependencyObject? up = VisualTreeHelper.GetParent(block); up is not null && up is not Window; up = VisualTreeHelper.GetParent(up))
        {
            if (up is FrameworkElement { ClipToBounds: true } clipper)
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

    private static Rect BoundsIn(Window window, FrameworkElement element) =>
        element.TransformToAncestor(window).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));

    private static string Name(FrameworkElement element) =>
        new[] { System.Windows.Automation.AutomationProperties.GetName(element), (element as ContentControl)?.Content as string, (element as TextBlock)?.Text, element.Name, element.GetType().Name }
            .First(s => !string.IsNullOrWhiteSpace(s))!;

    private static string Id(FrameworkElement element) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(element).ToString(CultureInfo.InvariantCulture);

    private static string Format(Rect rect) => $"{Round(rect.Width)}x{Round(rect.Height)} @ ({Round(rect.X)},{Round(rect.Y)})";

    private static string Round(double value) => (Math.Round(value * 2) / 2).ToString("0.#", CultureInfo.InvariantCulture);
}
