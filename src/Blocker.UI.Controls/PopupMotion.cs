using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Blocker.UI.Controls;

/// <summary>
/// Lets the surface of a popup (menu, flyout, tooltip, drop-down) unfold from the edge it hangs on each time it opens. Closing stays
/// immediate, so input is never held back.
/// </summary>
public static class PopupMotion
{
    /// <summary>Identifies the <c>PopupMotion.Unfold</c> attached property.</summary>
    public static readonly AttachedProperty<bool> UnfoldProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("Unfold", typeof(PopupMotion));

    private const double Width = 0.96;

    static PopupMotion() => UnfoldProperty.Changed.AddClassHandler<Control>((surface, e) => OnUnfoldChanged(surface, e.GetNewValue<bool>()));

    /// <summary>Gets whether the surface unfolds.</summary>
    /// <param name="surface">The popup surface.</param>
    /// <returns>The value of the attached property.</returns>
    public static bool GetUnfold(Control surface) => surface.GetValue(UnfoldProperty);

    /// <summary>Sets whether the surface unfolds.</summary>
    /// <param name="surface">The popup surface.</param>
    /// <param name="value">Whether it unfolds when it opens.</param>
    public static void SetUnfold(Control surface, bool value) => surface.SetValue(UnfoldProperty, value);

    private static void OnUnfoldChanged(Control surface, bool unfold)
    {
        surface.AttachedToVisualTree -= OnAttached;
        if (unfold)
        {
            surface.AttachedToVisualTree += OnAttached;
            if (surface.IsAttachedToVisualTree())
            {
                Open(surface);
            }
        }
    }

    private static void OnAttached(object? sender, VisualTreeAttachmentEventArgs e) => Open((Control)sender!);

    private static void Open(Control surface)
    {
        if (!Motion.Enabled)
        {
            return;
        }

        ScaleTransform scale = new(Width, Motion.MenuUnfoldScale);
        surface.RenderTransform = scale;
        surface.RenderTransformOrigin = new RelativePoint(0.5, 0, RelativeUnit.Relative);
        _ = Motion.Animate(surface, Visual.OpacityProperty, 0, 1, Motion.Fast, hold: true);
        _ = Motion.Follow(scale, ScaleTransform.ScaleXProperty, 1, MotionSpring.Snappy);
        _ = Motion.Follow(scale, ScaleTransform.ScaleYProperty, 1, MotionSpring.Fluid);
        Dispatcher.UIThread.Post(() => Aim(surface), DispatcherPriority.Loaded);
    }

    private static void Aim(Control surface)
    {
        Popup? popup = surface.GetLogicalAncestors().OfType<Popup>().FirstOrDefault();
        Control? anchor = popup?.PlacementTarget ?? popup?.GetVisualParent() as Control;
        if (anchor is { } target && target.IsAttachedToVisualTree() && surface.IsAttachedToVisualTree()
            && surface.PointToScreen(default).Y < target.PointToScreen(default).Y)
        {
            surface.RenderTransformOrigin = new RelativePoint(0.5, 1, RelativeUnit.Relative);
        }
    }
}
