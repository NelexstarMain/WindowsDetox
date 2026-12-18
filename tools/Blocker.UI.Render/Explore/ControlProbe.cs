using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Services;

namespace Blocker.UI.Render.Explore;

/// <summary>Reads the live visual tree the way a person looks at it: what is shown, where, and what can be clicked.</summary>
internal static class ControlProbe
{
    private const double MinOpacity = 0.1;

    public static bool IsInteractive(Control control) =>
        control is Button or ListBoxItem or TabItem or TextBox or ComboBox or NumericUpDown or Slider or ToggleButton;

    public static bool IsShown(Control control) => control.IsEffectivelyVisible && EffectiveOpacity(control) >= MinOpacity;

    public static bool IsUsable(Control control) => control.IsEffectivelyVisible && control.IsEffectivelyEnabled && IsHitTestVisible(control);

    public static string NameOf(Control control)
    {
        string? automation = AutomationProperties.GetName(control);
        if (!string.IsNullOrWhiteSpace(automation))
        {
            return Short(automation);
        }

        if (control is TextBox { PlaceholderText: { Length: > 0 } placeholder })
        {
            return Short(placeholder);
        }

        if (control is ContentControl { Content: string content } && !string.IsNullOrWhiteSpace(content))
        {
            return Short(content);
        }

        TextBlock? text = control.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.Text));
        if (text?.Text is { } label)
        {
            return Short(label);
        }

        return string.IsNullOrWhiteSpace(control.Name) ? control.GetType().Name : control.Name;
    }

    public static string Describe(Control control) => $"{control.GetType().Name} '{NameOf(control)}'";

    public static Rect BoundsIn(Visual root, Control control) =>
        control.TransformToVisual(root) is { } transform
            ? new Rect(0, 0, control.Bounds.Width, control.Bounds.Height).TransformToAABB(transform)
            : control.Bounds;

    /// <summary>Gets the part of the control a person can see: cut by every clipping ancestor and by the window, or empty.</summary>
    /// <param name="window">The window.</param>
    /// <param name="control">The control.</param>
    /// <returns>The visible rectangle in window coordinates, empty when nothing shows.</returns>
    public static Rect VisibleRect(Window window, Control control)
    {
        Rect shown = BoundsIn(window, control);
        for (Visual? up = control.GetVisualParent(); up is not null && shown.Width > 0 && shown.Height > 0; up = up.GetVisualParent())
        {
            if (up is Control parent && (parent.ClipToBounds || parent is ScrollContentPresenter))
            {
                shown = shown.Intersect(BoundsIn(window, parent));
            }
        }

        return shown.Intersect(new Rect(0, 0, window.Bounds.Width, window.Bounds.Height));
    }

    public static bool IsInsideScroller(Control control) => control.GetVisualAncestors().OfType<ScrollViewer>().Any();

    public static bool IsInsideDialog(Visual visual) => visual.GetSelfAndVisualAncestors().Any(v => v is DialogHost);

    public static int LayerOf(Visual visual)
    {
        foreach (Visual ancestor in visual.GetSelfAndVisualAncestors())
        {
            if (ancestor is DialogHost)
            {
                return 1;
            }

            if (ancestor is SnackbarHost)
            {
                return 2;
            }
        }

        return 0;
    }

    public static bool IsAncestorOrSelf(Visual candidate, Visual of) => of.GetSelfAndVisualAncestors().Contains(candidate);

    public static IEnumerable<Control> Visible(Window window) =>
        window.GetVisualDescendants().OfType<Control>().Where(IsShown);

    public static IEnumerable<Control> Displayed(Window window) =>
        window.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible);

    private static bool IsHitTestVisible(Control control)
    {
        for (Visual? current = control; current is not null; current = current.GetVisualParent())
        {
            if (current is Control { IsHitTestVisible: false })
            {
                return false;
            }
        }

        return true;
    }

    private static double EffectiveOpacity(Visual visual)
    {
        double opacity = 1;
        for (Visual? current = visual; current is not null; current = current.GetVisualParent())
        {
            opacity *= current.Opacity;
        }

        return opacity;
    }

    private static string Short(string text)
    {
        string flat = text.ReplaceLineEndings(" ").Trim();
        return flat.Length <= 40 ? flat : flat[..40] + "…";
    }
}
