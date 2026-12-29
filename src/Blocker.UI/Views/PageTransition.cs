using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;
using Blocker.UI.Controls;
using Blocker.UI.Controls.Rendering;

namespace Blocker.UI.Views;

/// <summary>
/// The arrival of a page: going down the menu its panes surface from below, going up they sink in from above, the title first and the
/// others in a short wave along the direction of travel. Panes that lie on each other move as one. The page is never empty and never
/// blocks a click.
/// </summary>
internal static class PageTransition
{
    public const double Travel = 20;

    private const int WaveLimit = 8;
    private const double TitleSize = 24;

    private static readonly AttachedProperty<Arrival?> ArrivalProperty =
        AvaloniaProperty.RegisterAttached<Control, Arrival?>("Arrival", typeof(PageTransition));

    public static readonly TimeSpan Step = TimeSpan.FromMilliseconds(24);

    public static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(250);

    /// <summary>Plays the arrival of a page that has been laid out.</summary>
    /// <param name="page">The page just navigated to.</param>
    /// <param name="fromAbove">Whether the user went up the menu.</param>
    public static void Arrive(Control page, bool fromAbove)
    {
        if (!Motion.Enabled)
        {
            return;
        }

        List<Control> parts = [];
        Collect(page, parts);
        if (parts.Count == 0)
        {
            Motion.Enter(page, fromAbove ? -Travel : Travel, Motion.PageFloor);
            return;
        }

        Rect[] bounds = [.. parts.Select(part => new Rect(part.TranslatePoint(default, page) ?? default, part.Bounds.Size))];
        bool[] titles = [.. parts.Select(part => part is TextBlock { FontSize: >= TitleSize })];
        int[] wave = Wave(bounds, titles, fromAbove);
        for (int i = 0; i < parts.Count; i++)
        {
            Play(parts[i], fromAbove ? -Travel : Travel, Step * Math.Min(wave[i], WaveLimit - 1));
        }
    }

    /// <summary>
    /// Gets the place of every part in the wave. Parts that overlap share one place; the title leads and the others follow by their
    /// position, from the top when they rise and from the bottom when they come down.
    /// </summary>
    internal static int[] Wave(IReadOnlyList<Rect> parts, IReadOnlyList<bool> titles, bool fromAbove)
    {
        List<(List<int> Members, Rect Area)> groups = [];
        for (int i = 0; i < parts.Count; i++)
        {
            List<int> members = [i];
            Rect area = parts[i];
            for (int g = groups.Count - 1; g >= 0; g--)
            {
                if (groups[g].Members.Any(m => Overlap(parts[m], parts[i])))
                {
                    members.AddRange(groups[g].Members);
                    area = area.Union(groups[g].Area);
                    groups.RemoveAt(g);
                }
            }

            groups.Add((members, area));
        }

        int[] wave = new int[parts.Count];
        int place = 0;
        foreach ((List<int> members, _) in groups
                     .OrderByDescending(group => group.Members.Any(m => titles[m]))
                     .ThenBy(group => fromAbove ? -group.Area.Bottom : group.Area.Top)
                     .ThenBy(group => group.Area.Left))
        {
            foreach (int member in members)
            {
                wave[member] = place;
            }

            place++;
        }

        return wave;
    }

    private static bool Overlap(Rect a, Rect b)
    {
        Rect shared = a.Intersect(b);
        return shared.Width > 1 && shared.Height > 1;
    }

    private static void Collect(Control element, List<Control> parts)
    {
        if (!element.IsVisible || element.Opacity <= 0)
        {
            return;
        }

        IEnumerable<Control?> inside;
        switch (element)
        {
            case Border border when !HasLook(border):
                inside = [border.Child];
                break;
            case Panel panel:
                inside = panel.Children;
                break;
            case ScrollViewer { Content: Control content }:
                inside = [content];
                break;
            case UserControl { Content: Control content }:
                inside = [content];
                break;
            case UiNodeView { Content: Control content }:
                inside = [content];
                break;
            case ContentPresenter { Child: { } child }:
                inside = [child];
                break;
            case ItemsControl items and not SelectingItemsControl:
                inside = items.GetRealizedContainers();
                break;
            default:
                if (element.Bounds is { Width: > 0, Height: > 0 })
                {
                    parts.Add(element);
                }

                return;
        }

        foreach (Control child in inside.OfType<Control>())
        {
            Collect(child, parts);
        }
    }

    private static bool HasLook(Border border) =>
        Glass.GetMaterial(border) != GlassMaterial.None || border.BoxShadow.Count > 0 || border.BorderThickness != default
        || border.Background is not (null or ISolidColorBrush { Color.A: 0 });

    private static void Play(Control part, double travel, TimeSpan delay)
    {
        Arrival arrival = part.GetValue(ArrivalProperty) ?? new Arrival();
        part.SetValue(ArrivalProperty, arrival);
        if (MotionFrames.Now >= arrival.Until)
        {
            arrival.Opacity = part.Opacity;
        }

        arrival.Until = MotionFrames.Now + delay + Duration;

        // A part that something else is already moving keeps that movement and only fades.
        if (ReferenceEquals(part.RenderTransform, arrival.Shift) || part.RenderTransform is null || part.RenderTransform.Value.IsIdentity)
        {
            part.RenderTransform = arrival.Shift;
            _ = Motion.Sprung(arrival.Shift, TranslateTransform.YProperty, travel, 0, Duration, hold: true, delay: delay);
        }

        if (!Motion.GetBusy(part))
        {
            _ = Motion.Animate(part, Visual.OpacityProperty, arrival.Opacity * Motion.PageFloor, arrival.Opacity, Duration, delay: delay);
        }
    }

    private sealed class Arrival
    {
        public TranslateTransform Shift { get; } = new();

        public double Opacity { get; set; }

        public TimeSpan Until { get; set; }
    }
}
