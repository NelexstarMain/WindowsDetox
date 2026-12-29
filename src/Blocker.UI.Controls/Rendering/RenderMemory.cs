using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;

namespace Blocker.UI.Controls.Rendering;

/// <summary>
/// What the previous tree of a view was showing, so the tree that replaces it can carry on from there: charts, heatmaps, rings, bars and
/// the calendar. Elements are matched by their name and order of appearance.
/// </summary>
internal sealed class RenderMemory
{
    private readonly Dictionary<string, Control> _shown;

    private RenderMemory(Dictionary<string, Control> shown) => _shown = shown;

    public static RenderMemory Of(object? content) => new(content is ILogical root ? Index(root) : []);

    public void CarryInto(object? content)
    {
        if (content is not ILogical root)
        {
            return;
        }

        foreach ((string key, Control next) in Index(root))
        {
            if (!_shown.TryGetValue(key, out Control? previous) || previous == next)
            {
                continue;
            }

            switch (next)
            {
                case ChartElementBase chart:
                    chart.Continue((ChartElementBase)previous);
                    break;
                case HeatmapGrid heatmap:
                    heatmap.Continue((HeatmapGrid)previous);
                    break;
                case ProgressRing ring:
                    ring.TurnTo(((ProgressRing)previous).Share, ring.Target);
                    break;
                case ProgressBar bar:
                    TextVisuals.TurnProgress(bar, ((ProgressBar)previous).Value, bar.Value);
                    break;
                case TextBlock label when previous.GetValue(StrikeSweep.SweepProperty) is < 1 and var sweep:
                    _ = Motion.Animate(label, StrikeSweep.SweepProperty, sweep, 1, Motion.Emphasis);
                    break;
                case TimeGridSurface surface:
                    surface.Continue((TimeGridSurface)previous);
                    break;
            }
        }
    }

    private static Dictionary<string, Control> Index(ILogical root)
    {
        var found = new Dictionary<string, Control>();
        var seen = new Dictionary<string, int>();
        foreach (ILogical element in root.GetSelfAndLogicalDescendants())
        {
            if (element is not (ChartElementBase or HeatmapGrid or ProgressRing or ProgressBar or TimeGridSurface) && !(element is TextBlock text && text.Classes.Contains("taskLabel")))
            {
                continue;
            }

            var control = (Control)element;
            Control named = control is ProgressBar && control.Parent is Control parent ? parent : control;
            string? name = control switch { ProgressRing => null, TextBlock label => label.Text, _ => AutomationProperties.GetName(named) };
            string kind = control.GetType().Name + ":" + name;
            seen[kind] = seen.GetValueOrDefault(kind) + 1;
            found[kind + "#" + seen[kind]] = control;
        }

        return found;
    }
}
