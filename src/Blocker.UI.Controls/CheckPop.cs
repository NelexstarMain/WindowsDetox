using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Blocker.UI.Controls;

/// <summary>A tiny swell of a box at the moment it gets ticked.</summary>
public static class CheckPop
{
    /// <summary>Identifies the <c>CheckPop.IsChecked</c> attached property.</summary>
    public static readonly AttachedProperty<bool?> IsCheckedProperty =
        AvaloniaProperty.RegisterAttached<Control, bool?>("IsChecked", typeof(CheckPop), false);

    private const double Swell = 1.18;

    static CheckPop() => IsCheckedProperty.Changed.AddClassHandler<Control>((box, e) => OnChanged(box, e.GetNewValue<bool?>() == true));

    /// <summary>Gets whether the box is ticked.</summary>
    /// <param name="box">The box.</param>
    /// <returns>The value of the attached property.</returns>
    public static bool? GetIsChecked(Control box) => box.GetValue(IsCheckedProperty);

    /// <summary>Sets whether the box is ticked.</summary>
    /// <param name="box">The box.</param>
    /// <param name="value">The state of its check box.</param>
    public static void SetIsChecked(Control box, bool? value) => box.SetValue(IsCheckedProperty, value);

    private static void OnChanged(Control box, bool ticked)
    {
        if (box.RenderTransform is not ScaleTransform scale)
        {
            box.RenderTransform = scale = new ScaleTransform();
        }

        Motion.Stop(scale, ScaleTransform.ScaleXProperty);
        Motion.Stop(scale, ScaleTransform.ScaleYProperty);
        scale.ScaleX = scale.ScaleY = 1;
        if (ticked && box.IsAttachedToVisualTree() && box.IsEffectivelyVisible && Motion.Enabled)
        {
            Func<double, double> bump = t => Math.Sin(Math.PI * t);
            _ = Motion.Tween(scale, ScaleTransform.ScaleXProperty, 1, Swell, Motion.Emphasis, bump, delay: Motion.TickDelay);
            _ = Motion.Tween(scale, ScaleTransform.ScaleYProperty, 1, Swell, Motion.Emphasis, bump, delay: Motion.TickDelay);
        }
    }
}
