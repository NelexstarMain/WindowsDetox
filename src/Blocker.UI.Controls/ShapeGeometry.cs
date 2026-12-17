using Avalonia;
using Avalonia.Media;

namespace Blocker.UI.Controls;

/// <summary>Builds the outlines of <see cref="ExpressiveShape"/> as geometries.</summary>
public static class ShapeGeometry
{
    /// <summary>Creates the outline of a shape that fills a box from its top-left corner.</summary>
    /// <param name="shape">The shape.</param>
    /// <param name="size">The box to fill; negative sizes count as zero.</param>
    /// <returns>A geometry whose bounds are the box.</returns>
    public static Geometry Create(ExpressiveShape shape, Size size)
    {
        double width = Math.Max(size.Width, 0);
        double height = Math.Max(size.Height, 0);
        Rect box = new(0, 0, width, height);
        return shape switch
        {
            ExpressiveShape.Circle => new EllipseGeometry(box),
            ExpressiveShape.Pill => new RectangleGeometry(box, Math.Min(width, height) / 2, Math.Min(width, height) / 2),
            _ => Polygon(ShapeMath.Outline(shape, width, height)),
        };
    }

    /// <summary>Creates the outline of a shape part of the way towards another, as a geometry that fills a box.</summary>
    /// <param name="from">The resting shape.</param>
    /// <param name="to">The shape it morphs to; it must be the partner of <paramref name="from"/>.</param>
    /// <param name="progress">Zero for <paramref name="from"/>, one for <paramref name="to"/>; a spring may pass slightly beyond either.</param>
    /// <param name="size">The box to fill; negative sizes count as zero.</param>
    /// <returns>A geometry.</returns>
    public static Geometry CreateMorph(ExpressiveShape from, ExpressiveShape to, double progress, Size size) =>
        Polygon(ShapeMath.Morph(from, to, progress, Math.Max(size.Width, 0), Math.Max(size.Height, 0)));

    private static StreamGeometry Polygon(IReadOnlyList<Point> points)
    {
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(points[0], true);
            foreach (Point point in points.Skip(1))
            {
                context.LineTo(point);
            }

            context.EndFigure(true);
        }

        return geometry;
    }
}
