using System.Windows;
using System.Windows.Media;

namespace Blocker.UI.Controls.Rendering;

internal static class ChartReveal
{
    public static double Rise(double baseline, double target, double reveal) =>
        baseline + ((target - baseline) * Math.Clamp(reveal, 0, 1));

    public static void FadeIn(UIElement element, bool animate)
    {
        if (!animate || !Motion.Enabled)
        {
            return;
        }

        RoutedEventHandler? start = null;
        start = (_, _) =>
        {
            ((FrameworkElement)element).Loaded -= start;
            element.BeginAnimation(UIElement.OpacityProperty, Motion.Animate(0, 1, Motion.Emphasis));
        };
        ((FrameworkElement)element).Loaded += start;
    }

    public static void GrowFromLeft(UIElement element, bool animate)
    {
        if (!animate || !Motion.Enabled)
        {
            return;
        }

        var scale = new ScaleTransform(0, 1);
        element.RenderTransformOrigin = new Point(0, 0.5);
        element.RenderTransform = scale;
        RoutedEventHandler? start = null;
        start = (_, _) =>
        {
            ((FrameworkElement)element).Loaded -= start;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, Motion.Animate(0, 1, Motion.Emphasis, hold: true));
        };
        ((FrameworkElement)element).Loaded += start;
    }
}
