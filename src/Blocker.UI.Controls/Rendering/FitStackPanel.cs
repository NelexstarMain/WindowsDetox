using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Blocker.UI.Controls.Rendering;

/// <summary>
/// A vertical stack for dashboard widgets: children that do not fit the height of the cell are left out as a whole instead of being cut
/// through the middle of a line. The first child always stays, and a heading (<see cref="KeepWithNextProperty"/>) is never left
/// alone at the bottom without what it introduces.
/// </summary>
internal sealed class FitStackPanel : Panel
{
    private const double FocusBleed = 6;
    private const double HeaderBleed = 10;

    /// <summary>Marks a child that introduces the next one, so it is dropped when the next one does not fit.</summary>
    public static readonly AttachedProperty<bool> KeepWithNextProperty =
        AvaloniaProperty.RegisterAttached<FitStackPanel, Control, bool>("KeepWithNext");

    /// <summary>Initializes a new instance of the <see cref="FitStackPanel"/> class.</summary>
    public FitStackPanel() => ClipToBounds = false;

    /// <summary>Reads <see cref="KeepWithNextProperty"/>.</summary>
    /// <param name="element">The child.</param>
    /// <returns>Whether the child introduces the next one.</returns>
    public static bool GetKeepWithNext(AvaloniaObject element) => element.GetValue(KeepWithNextProperty);

    /// <summary>Sets <see cref="KeepWithNextProperty"/>.</summary>
    /// <param name="element">The child.</param>
    /// <param name="value">Whether the child introduces the next one.</param>
    public static void SetKeepWithNext(AvaloniaObject element, bool value) => element.SetValue(KeepWithNextProperty, value);

    /// <summary>Marks a child that grows into the height left over by the others, down to its own minimum height.</summary>
    public static readonly AttachedProperty<bool> FlexibleProperty =
        AvaloniaProperty.RegisterAttached<FitStackPanel, Control, bool>("Flexible");

    private double[] _required = [];
    private double[] _heights = [];

    /// <summary>Reads <see cref="FlexibleProperty"/>.</summary>
    /// <param name="element">The child.</param>
    /// <returns>Whether the child takes the leftover height.</returns>
    public static bool GetFlexible(AvaloniaObject element) => element.GetValue(FlexibleProperty);

    /// <summary>Sets <see cref="FlexibleProperty"/>.</summary>
    /// <param name="element">The child.</param>
    /// <param name="value">Whether the child takes the leftover height.</param>
    public static void SetFlexible(AvaloniaObject element, bool value) => element.SetValue(FlexibleProperty, value);

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = 0;
        _required = new double[Children.Count];
        _heights = new double[Children.Count];
        for (int i = 0; i < Children.Count; i++)
        {
            Control child = Children[i];
            bool fills = Children.Count == 1 && child is SceneElement { FillsAvailableHeight: true };
            child.Measure(new Size(availableSize.Width, fills ? availableSize.Height : double.PositiveInfinity));
            width = Math.Max(width, child.DesiredSize.Width);
            _required[i] = child.DesiredSize.Height;
            _heights[i] = child.DesiredSize.Height;
        }

        if (!double.IsInfinity(availableSize.Height))
        {
            ShareLeftoverHeight(availableSize);
        }

        int visible = CountThatFit(availableSize.Height);
        double height = 0;
        for (int i = 0; i < visible; i++)
        {
            height += _heights[i];
        }

        return new Size(width, height);
    }

    private void ShareLeftoverHeight(Size availableSize)
    {
        int[] flexible = [.. Enumerable.Range(0, Children.Count).Where(i => GetFlexible(Children[i]))];
        if (flexible.Length == 0)
        {
            return;
        }

        double[] natural = [.. _required];
        foreach (int i in flexible)
        {
            Children[i].Measure(new Size(availableSize.Width, 0));
            _required[i] = Children[i].DesiredSize.Height;
        }

        int visible = CountThatFit(availableSize.Height);
        int[] shown = [.. flexible.Where(i => i < visible)];
        double fixedHeight = Enumerable.Range(0, visible).Where(i => !shown.Contains(i)).Sum(i => _required[i]);
        double share = shown.Length == 0 ? 0 : (availableSize.Height - fixedHeight) / shown.Length;
        foreach (int i in flexible)
        {
            double height = i < visible ? Math.Max(_required[i], share) : natural[i];
            Children[i].Measure(new Size(availableSize.Width, height));
            _heights[i] = Math.Max(Children[i].DesiredSize.Height, height);
        }
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        Clip = new RectangleGeometry(new Rect(-FocusBleed, -HeaderBleed, finalSize.Width + (2 * FocusBleed), finalSize.Height + HeaderBleed));
        int visible = CountThatFit(finalSize.Height);
        double y = 0;
        for (int i = 0; i < Children.Count; i++)
        {
            Control child = Children[i];
            double height = i < _heights.Length ? _heights[i] : child.DesiredSize.Height;
            if (i < visible)
            {
                child.Arrange(new Rect(0, y, finalSize.Width, height));
                y += height;
            }
            else
            {
                // Parked below the panel: the clip hides it and takes it out of hit testing.
                child.Arrange(new Rect(0, finalSize.Height + 1, finalSize.Width, height));
            }
        }

        return finalSize;
    }

    private int CountThatFit(double available)
    {
        int count = Children.Count;
        if (double.IsInfinity(available))
        {
            return count;
        }

        double used = 0;
        int fit = 0;
        while (fit < count && (fit == 0 || used + Required(fit) <= available + 0.5))
        {
            used += Required(fit);
            fit++;
        }

        while (fit > 1 && fit < count && GetKeepWithNext(Children[fit - 1]))
        {
            fit--;
        }

        return fit;
    }

    private double Required(int index) => index < _required.Length ? _required[index] : Children[index].DesiredSize.Height;
}
