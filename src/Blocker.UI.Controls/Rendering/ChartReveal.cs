using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Blocker.UI.Controls.Rendering;

internal static class ChartReveal
{
    public static double Rise(double baseline, double target, double reveal) =>
        baseline + ((target - baseline) * Math.Clamp(reveal, 0, 1));

    /// <summary>Runs <paramref name="step"/> once per frame with eased progress from 0 to 1 over <paramref name="duration"/>.</summary>
    /// <param name="host">The visual that owns the loop; it must be attached to a window.</param>
    /// <param name="duration">Length of the run.</param>
    /// <param name="step">Receives the eased progress.</param>
    public static void Play(Visual host, TimeSpan duration, Action<double> step)
    {
        TopLevel? top = TopLevel.GetTopLevel(host);
        if (top is null || duration <= TimeSpan.Zero)
        {
            step(1);
            return;
        }

        TimeSpan? start = null;
        void Frame(TimeSpan now)
        {
            start ??= now;
            double progress = Math.Clamp((now - start.Value) / duration, 0, 1);
            step(Motion.EaseOut(progress));
            if (progress < 1 && host.GetVisualRoot() is not null)
            {
                top.RequestAnimationFrame(Frame);
            }
        }

        top.RequestAnimationFrame(Frame);
    }

    /// <summary>Runs <paramref name="start"/> once the control is in the visual tree, or right away when it already is.</summary>
    /// <param name="control">The control.</param>
    /// <param name="start">The action to run.</param>
    public static void WhenAttached(Control control, Action start)
    {
        if (control.GetVisualRoot() is not null)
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
        WhenAttached(element, () => Play(element, Motion.Emphasis, progress => element.Opacity = progress));
    }

    public static void GrowFromLeft(Control element, bool animate)
    {
        if (!animate || !Motion.Enabled)
        {
            return;
        }

        var scale = new ScaleTransform(0, 1);
        element.RenderTransformOrigin = new RelativePoint(0, 0.5, RelativeUnit.Relative);
        element.RenderTransform = scale;
        WhenAttached(element, () => Play(element, Motion.Emphasis, progress => scale.ScaleX = progress));
    }
}
