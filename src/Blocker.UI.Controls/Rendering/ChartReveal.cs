using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Blocker.UI.Controls.Rendering;

internal static class ChartReveal
{
    private const double BarMilliseconds = 320;
    private const double MaxStepMilliseconds = 30;
    private const double StaggerMilliseconds = 240;

    public static double Rise(double baseline, double target, double reveal) =>
        baseline + ((target - baseline) * Math.Clamp(reveal, 0, 1));

    /// <summary>One bar's own progress when a row of them starts one after another.</summary>
    /// <param name="reveal">Share of the whole arrival that has passed, 0 to 1.</param>
    /// <param name="index">Position of the bar.</param>
    /// <param name="count">Number of bars.</param>
    /// <returns>0 before the bar starts, 1 once it has landed.</returns>
    public static double Stagger(double reveal, int index, int count) =>
        Phase(reveal * BarsDuration(count).TotalMilliseconds, index * BarStep(count), (index * BarStep(count)) + BarMilliseconds);

    public static TimeSpan BarsDuration(int count) => TimeSpan.FromMilliseconds(BarMilliseconds + (BarStep(count) * Math.Max(count - 1, 0)));

    /// <summary>How far <paramref name="value"/> is between <paramref name="start"/> and <paramref name="end"/>, held to 0..1.</summary>
    public static double Phase(double value, double start, double end) => Math.Clamp((value - start) / (end - start), 0, 1);

    private static double BarStep(int count) => count > 1 ? Math.Min(MaxStepMilliseconds, StaggerMilliseconds / (count - 1)) : 0;

    /// <summary>Runs <paramref name="start"/> once the control is in the visual tree, or right away when it already is.</summary>
    /// <param name="control">The control.</param>
    /// <param name="start">The action to run.</param>
    public static void WhenAttached(Control control, Action start)
    {
        if (TopLevel.GetTopLevel(control) is not null)
        {
            start();
            return;
        }

        void Attached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            control.AttachedToVisualTree -= Attached;
            start();
        }

        control.AttachedToVisualTree += Attached;
    }

    public static void FadeIn(Control element, bool animate)
    {
        if (!animate || !Motion.Enabled)
        {
            return;
        }

        element.Opacity = 0;
        WhenAttached(element, () =>
        {
            element.ClearValue(Visual.OpacityProperty);
            _ = Motion.Animate(element, Visual.OpacityProperty, 0, 1, Motion.Entrance);
        });
    }
}
