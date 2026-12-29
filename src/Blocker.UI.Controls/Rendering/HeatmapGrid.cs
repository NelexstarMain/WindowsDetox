using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Blocker.UI.Controls.Rendering;

/// <summary>The cells of a heatmap: they fill in as a diagonal wave, glide to new values and swell under the pointer.</summary>
internal sealed class HeatmapGrid : Grid
{
    private const double WaveMilliseconds = 340;
    private const double HoverScale = 1.14;

    private static readonly TimeSpan CellDuration = TimeSpan.FromMilliseconds(220);

    private readonly List<(Border Box, int Row, int Column)> _cells = [];

    public void Add(Border box, int row, int column)
    {
        _cells.Add((box, row, column));
        box.PointerEntered += (_, _) => Swell(box, HoverScale);
        box.PointerExited += (_, _) => Swell(box, 1);
    }

    /// <summary>When the cell at <paramref name="row"/>, <paramref name="column"/> starts: every cell on one diagonal together.</summary>
    public static TimeSpan WaveDelay(int row, int column, int rows, int columns) =>
        TimeSpan.FromMilliseconds((row + column) * Math.Min(35, WaveMilliseconds / Math.Max(1, rows + columns - 2)));

    public void PlayWave()
    {
        if (!Motion.Enabled || _cells.Count == 0)
        {
            return;
        }

        int rows = _cells.Max(c => c.Row) + 1;
        int columns = _cells.Max(c => c.Column) + 1;
        foreach ((Border box, _, _) in _cells)
        {
            box.Opacity = 0;
        }

        ChartReveal.WhenAttached(this, () =>
        {
            foreach ((Border box, int row, int column) in _cells)
            {
                box.ClearValue(Visual.OpacityProperty);
                _ = Appear(box, WaveDelay(row, column, rows, columns));
            }
        });
    }

    /// <summary>Turns each cell from the shade <paramref name="previous"/> showed to its own.</summary>
    public void Continue(HeatmapGrid previous)
    {
        foreach ((Border box, int row, int column) in _cells)
        {
            Border? old = previous._cells.FirstOrDefault(c => c.Row == row && c.Column == column).Box;
            if (old?.Child is Border was && box.Child is Border heat && was.Opacity != heat.Opacity)
            {
                _ = Motion.Animate(heat, Visual.OpacityProperty, was.Opacity, heat.Opacity, Motion.Entrance, hold: true);
            }
        }
    }

    private static void Swell(Border box, double to)
    {
        if (box.RenderTransform is not ScaleTransform scale)
        {
            box.RenderTransform = scale = new ScaleTransform(1, 1);
        }

        _ = Motion.Follow(scale, ScaleTransform.ScaleXProperty, to, MotionSpring.Snappy);
        _ = Motion.Follow(scale, ScaleTransform.ScaleYProperty, to, MotionSpring.Snappy);
    }

    private static async Task Appear(Border box, TimeSpan delay)
    {
        var scale = new ScaleTransform(1, 1);
        box.RenderTransform = scale;
        _ = Motion.Animate(box, Visual.OpacityProperty, 0, 1, CellDuration, delay: delay);
        _ = Motion.Sprung(scale, ScaleTransform.ScaleXProperty, 0.4, 1, CellDuration, delay: delay);
        await Motion.Sprung(scale, ScaleTransform.ScaleYProperty, 0.4, 1, CellDuration, delay: delay);
        if (box.RenderTransform == scale && scale.ScaleY == 1)
        {
            box.RenderTransform = null;
        }
    }
}
