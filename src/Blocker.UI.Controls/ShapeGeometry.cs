using System.Windows;
using System.Windows.Media;

namespace Blocker.UI.Controls;

/// <summary>Builds the outlines of <see cref="ExpressiveShape"/> as frozen geometries.</summary>
public static class ShapeGeometry
{
    /// <summary>Creates the outline of a shape that fills a box from its top-left corner.</summary>
    /// <param name="shape">The shape.</param>
    /// <param name="size">The box to fill; negative sizes count as zero.</param>
    /// <returns>A frozen geometry whose bounds are the box.</returns>
    public static Geometry Create(ExpressiveShape shape, Size size)
    {
        double width = Math.Max(size.Width, 0);
        double height = Math.Max(size.Height, 0);
        Geometry geometry = shape switch
        {
            ExpressiveShape.Circle => new EllipseGeometry(new Rect(0, 0, width, height)),
            ExpressiveShape.Pill => new RectangleGeometry(new Rect(0, 0, width, height), Math.Min(width, height) / 2, Math.Min(width, height) / 2),
            _ => Polygon(ShapeMath.Outline(shape, width, height)),
        };
        geometry.Freeze();
        return geometry;
    }

    /// <summary>Creates the outline of a shape part of the way towards another, as a frozen geometry that fills a box.</summary>
    /// <param name="from">The resting shape.</param>
    /// <param name="to">The shape it morphs to; it must be the partner of <paramref name="from"/>.</param>
    /// <param name="progress">Zero for <paramref name="from"/>, one for <paramref name="to"/>; a spring may pass slightly beyond either.</param>
    /// <param name="size">The box to fill; negative sizes count as zero.</param>
    /// <returns>A frozen geometry.</returns>
    public static Geometry CreateMorph(ExpressiveShape from, ExpressiveShape to, double progress, Size size)
    {
        StreamGeometry geometry = Polygon(ShapeMath.Morph(from, to, progress, Math.Max(size.Width, 0), Math.Max(size.Height, 0)));
        geometry.Freeze();
        return geometry;
    }

    private static StreamGeometry Polygon(IReadOnlyList<Point> points)
    {
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(points[0], true, true);
            context.PolyLineTo([.. points.Skip(1)], true, true);
        }

        return geometry;
    }
}
