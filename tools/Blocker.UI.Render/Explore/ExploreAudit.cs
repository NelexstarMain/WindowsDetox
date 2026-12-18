using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Services;

namespace Blocker.UI.Render.Explore;

/// <summary>One thing wrong on screen. The signature is stable across steps and seeds, so one cause is reported once.</summary>
internal readonly record struct Finding(string Kind, string Signature, string Message);

/// <summary>The layout and visibility invariants checked after every step.</summary>
internal static partial class ExploreAudit
{
    private const double MinOverlapArea = 24;
    private const double MinOverlapShare = 0.1;
    private const double Tolerance = 1.5;

    /// <summary>Checks the window as it is now.</summary>
    /// <param name="window">The shown window.</param>
    /// <param name="page">Name of the page the rail shows, part of every signature.</param>
    /// <returns>The findings, one per distinct cause.</returns>
    public static IReadOnlyList<Finding> Run(Window window, string page)
    {
        window.UpdateLayout();
        List<Finding> findings = [];
        DialogHost? dialog = window.GetVisualDescendants().OfType<DialogHost>().FirstOrDefault(d => d.IsOpen);
        Control[] controls = [.. ControlProbe.Visible(window).Where(c => ControlProbe.IsInteractive(c) && c.Bounds.Width > 0 && c.Bounds.Height > 0)];
        FindOverlaps(window, page, controls, findings);
        FindClipped(window, page, controls, dialog, findings);
        FindOversizedScrollers(window, page, findings);
        FindTextCuts(window, page, findings);
        if (dialog is not null)
        {
            FindDialogProblems(window, page, dialog, findings);
        }

        return [.. findings.GroupBy(f => f.Signature).Select(g => g.First())];
    }

    /// <summary>Checks that the window shows content: text on the page and more than a flat colour in the rendered frame.</summary>
    /// <param name="window">The shown window.</param>
    /// <param name="page">Name of the page the rail shows.</param>
    /// <returns>The findings.</returns>
    public static IReadOnlyList<Finding> RunBlankCheck(Window window, string page)
    {
        List<Finding> findings = [];
        Control[] texts = [.. ControlProbe.Visible(window).OfType<TextBlock>().Where(t => !string.IsNullOrWhiteSpace(t.Text) && t.Bounds.Width > 0)];
        double contentLeft = window.Bounds.Width * 0.2;
        if (!texts.Any(t => ControlProbe.BoundsIn(window, t).X > contentLeft))
        {
            findings.Add(new Finding("blank-page", $"blank-page|{page}", $"The '{page}' page shows no text next to the navigation rail."));
        }

        if (DistinctColours(window) < 4)
        {
            findings.Add(new Finding("blank-window", $"blank-window|{page}", $"The rendered frame of the '{page}' page is a flat colour."));
        }

        return findings;
    }

    private static void FindOverlaps(Window window, string page, Control[] controls, List<Finding> findings)
    {
        (Control Control, Rect Rect, int Layer)[] shown = [.. controls
            .Select(c => (Control: c, Rect: ControlProbe.VisibleRect(window, c), Layer: ControlProbe.LayerOf(c)))
            .Where(t => t.Rect.Width > 2 && t.Rect.Height > 2)];
        for (int i = 0; i < shown.Length; i++)
        {
            for (int j = i + 1; j < shown.Length; j++)
            {
                (Control a, Rect ra, int da) = shown[i];
                (Control b, Rect rb, int db) = shown[j];
                if (da != db || ControlProbe.IsAncestorOrSelf(a, b) || ControlProbe.IsAncestorOrSelf(b, a) || a.TemplatedParent == b || b.TemplatedParent == a)
                {
                    continue;
                }

                Rect common = ra.Intersect(rb);
                double area = common.Width * common.Height;
                if (common.Width <= 0 || common.Height <= 0 || area < MinOverlapArea || area < Math.Min(ra.Width * ra.Height, rb.Width * rb.Height) * MinOverlapShare)
                {
                    continue;
                }

                string[] names = [ControlProbe.Describe(a), ControlProbe.Describe(b)];
                Array.Sort(names, StringComparer.Ordinal);
                findings.Add(new Finding("overlap", $"overlap|{page}|{names[0]}|{names[1]}", $"{names[0]} overlaps {names[1]} by {common.Width:0}x{common.Height:0} px"));
            }
        }
    }

    private static void FindClipped(Window window, string page, Control[] controls, DialogHost? dialog, List<Finding> findings)
    {
        Rect client = new(0, 0, window.Bounds.Width, window.Bounds.Height);
        foreach (Control control in controls)
        {
            if (dialog is not null && !ControlProbe.IsInsideDialog(control))
            {
                continue;
            }

            Rect own = ControlProbe.BoundsIn(window, control);
            bool insideScroller = ControlProbe.IsInsideScroller(control);
            bool outsideWindow = own.Right > client.Right + Tolerance || own.X < client.X - Tolerance || (!insideScroller && (own.Bottom > client.Bottom + Tolerance || own.Y < client.Y - Tolerance));
            if (outsideWindow)
            {
                findings.Add(new Finding("outside-window", $"outside-window|{page}|{ControlProbe.Describe(control)}", $"{ControlProbe.Describe(control)} sticks out of the window ({own.X:0},{own.Y:0} {own.Width:0}x{own.Height:0} in {client.Width:0}x{client.Height:0})"));
                continue;
            }

            Rect seen = ControlProbe.VisibleRect(window, control);
            double ownArea = own.Width * own.Height;
            if (!insideScroller && ownArea > 0 && seen.Width * seen.Height < ownArea * 0.8)
            {
                findings.Add(new Finding("clipped", $"clipped|{page}|{ControlProbe.Describe(control)}", $"{ControlProbe.Describe(control)} is cut by a parent: {seen.Width:0}x{seen.Height:0} of {own.Width:0}x{own.Height:0} px visible"));
            }
        }
    }

    private static void FindOversizedScrollers(Window window, string page, List<Finding> findings)
    {
        foreach (ScrollViewer scroller in ControlProbe.Visible(window).OfType<ScrollViewer>().Where(s => s.Bounds.Height > 0 && !ControlProbe.IsInsideScroller(s)))
        {
            Rect own = ControlProbe.BoundsIn(window, scroller);
            if (own.Bottom > window.Bounds.Height + Tolerance || own.Right > window.Bounds.Width + Tolerance)
            {
                findings.Add(new Finding("scroller-outside-window", $"scroller-outside-window|{page}|{scroller.Name ?? "ScrollViewer"}", $"A scroll area of the '{page}' page ends below or right of the window: {own.Right:0}x{own.Bottom:0} in {window.Bounds.Width:0}x{window.Bounds.Height:0}, so its end can never be scrolled into view"));
            }
        }
    }

    private static void FindTextCuts(Window window, string page, List<Finding> findings)
    {
        foreach (string line in LayoutAudit.Collect(window, onScreenOnly: true).Where(l => (l.StartsWith("clip: overflows", StringComparison.Ordinal) && !l.StartsWith("clip: overflows ScrollContentPresenter", StringComparison.Ordinal)) || l.StartsWith("stroke:", StringComparison.Ordinal)))
        {
            string stable = Coordinates().Replace(line, "#");
            findings.Add(new Finding("text-cut", $"text-cut|{page}|{stable}", line));
        }
    }

    private static void FindDialogProblems(Window window, string page, DialogHost dialog, List<Finding> findings)
    {
        Rect client = new(0, 0, window.Bounds.Width, window.Bounds.Height);
        foreach (Control card in dialog.GetVisualChildren().OfType<Border>().Where(b => b.Bounds.Width > 0 && b.Bounds.Width < window.Bounds.Width && b.Bounds.Height > 0))
        {
            Rect own = ControlProbe.BoundsIn(window, card);
            if (own.Y < -Tolerance || own.Bottom > client.Bottom + Tolerance || own.X < -Tolerance || own.Right > client.Right + Tolerance)
            {
                findings.Add(new Finding("dialog-outside-window", $"dialog-outside-window|{page}", $"The dialog card ({own.X:0},{own.Y:0} {own.Width:0}x{own.Height:0}) does not fit the {client.Width:0}x{client.Height:0} window"));
            }
        }

        bool anyButton = ControlProbe.Visible(window).OfType<Button>().Any(b => ControlProbe.IsInsideDialog(b) && b.IsEffectivelyEnabled);
        if (!anyButton)
        {
            findings.Add(new Finding("dialog-no-button", $"dialog-no-button|{page}", "A dialog is open without any usable button"));
        }
    }

    private static int DistinctColours(Window window)
    {
        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        if (frame is null)
        {
            return 0;
        }

        using ILockedFramebuffer buffer = frame.Lock();
        HashSet<int> colours = [];
        for (int y = 0; y < buffer.Size.Height; y += Math.Max(1, buffer.Size.Height / 24))
        {
            for (int x = 0; x < buffer.Size.Width; x += Math.Max(1, buffer.Size.Width / 40))
            {
                _ = colours.Add(Marshal.ReadInt32(buffer.Address, (y * buffer.RowBytes) + (x * 4)));
            }
        }

        return colours.Count;
    }

    [GeneratedRegex(@"-?\d+(\.\d+)?")]
    private static partial Regex Coordinates();
}
