using System.Windows;

namespace Blocker.UI.Controls;

internal static class ShapeMath
{
    public const int Samples = 360;

    private const double ArchBottomRadius = 12;
    private const int ArchCornerSegments = 16;
    private const double BurstSharpness = 1.5;

    public static double Radius(ExpressiveShape shape, double angle) => shape switch
    {
        ExpressiveShape.Cookie4 => Scallop(angle, 4, 0.16),
        ExpressiveShape.Cookie6 => Scallop(angle, 6, 0.12),
        ExpressiveShape.Cookie9 => Scallop(angle, 9, 0.09),
        ExpressiveShape.Cookie12 => Scallop(angle, 12, 0.07),
        ExpressiveShape.Flower => Scallop(angle, 8, 0.22),
        ExpressiveShape.SoftBurst => Burst(angle, 10, 0.14),
        ExpressiveShape.Blob => 1 + (0.06 * Math.Sin(2 * angle)) + (0.05 * Math.Sin(3 * angle)) + (0.03 * Math.Cos(5 * angle)),
        ExpressiveShape.Circle or ExpressiveShape.Pill or ExpressiveShape.Squircle or ExpressiveShape.Arch => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null),
    };

    public static IReadOnlyList<Point> Outline(ExpressiveShape shape, double width, double height) => shape switch
    {
        ExpressiveShape.Arch => ArchOutline(width, height),
        ExpressiveShape.Squircle => FillBox(SquircleUnit(), width, height),
        _ => FillBox(PolarUnit(shape), width, height),
    };

    public static double TopRadius(double width, double height) => Math.Min(width / 2, height);

    public static double BottomRadius(double width, double height) =>
        Math.Max(0, Math.Min(ArchBottomRadius, Math.Min(width / 2, height - TopRadius(width, height))));

    private static double Scallop(double angle, int count, double depth) =>
        1 - (depth * (1 - Math.Cos(count * angle)) / 2);

    private static double Burst(double angle, int count, double depth)
    {
        double peak = (1 + Math.Cos(count * angle)) / 2;
        return 1 - (depth * (1 - Math.Pow(peak, BurstSharpness)));
    }

    private static Point[] PolarUnit(ExpressiveShape shape)
    {
        Point[] points = new Point[Samples];
        for (int index = 0; index < Samples; index++)
        {
            double angle = 2 * Math.PI * index / Samples;
            double radius = Radius(shape, angle);
            points[index] = new Point(radius * Math.Cos(angle), radius * Math.Sin(angle));
        }

        return points;
    }

    private static Point[] SquircleUnit()
    {
        Point[] points = new Point[Samples];
        for (int index = 0; index < Samples; index++)
        {
            double angle = 2 * Math.PI * index / Samples;
            double cos = Math.Cos(angle);
            double sin = Math.Sin(angle);
            points[index] = new Point(Math.CopySign(Math.Sqrt(Math.Abs(cos)), cos), Math.CopySign(Math.Sqrt(Math.Abs(sin)), sin));
        }

        return points;
    }

    private static Point[] FillBox(Point[] unit, double width, double height)
    {
        double minX = unit.Min(p => p.X);
        double maxX = unit.Max(p => p.X);
        double minY = unit.Min(p => p.Y);
        double maxY = unit.Max(p => p.Y);
        double scaleX = maxX > minX ? width / (maxX - minX) : 0;
        double scaleY = maxY > minY ? height / (maxY - minY) : 0;
        return [.. unit.Select(p => new Point((p.X - minX) * scaleX, (p.Y - minY) * scaleY))];
    }

    private static Point[] ArchOutline(double width, double height)
    {
        double top = TopRadius(width, height);
        double bottom = BottomRadius(width, height);
        List<Point> points = [];
        AddCorner(points, top, top, top, 180, 270);
        AddCorner(points, width - top, top, top, 270, 360);
        AddCorner(points, width - bottom, height - bottom, bottom, 0, 90);
        AddCorner(points, bottom, height - bottom, bottom, 90, 180);
        return [.. points];
    }

    private static void AddCorner(List<Point> points, double centreX, double centreY, double radius, double fromDegrees, double toDegrees)
    {
        for (int step = 0; step <= ArchCornerSegments; step++)
        {
            double angle = (fromDegrees + ((toDegrees - fromDegrees) * step / ArchCornerSegments)) * Math.PI / 180;
            points.Add(new Point(centreX + (radius * Math.Cos(angle)), centreY + (radius * Math.Sin(angle))));
        }
    }
}
