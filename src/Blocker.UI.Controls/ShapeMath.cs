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

    public static ExpressiveShape? Partner(ExpressiveShape shape) => shape switch
    {
        ExpressiveShape.Cookie9 => ExpressiveShape.Flower,
        ExpressiveShape.Flower => ExpressiveShape.Cookie9,
        ExpressiveShape.Pill => ExpressiveShape.Squircle,
        ExpressiveShape.Squircle => ExpressiveShape.Pill,
        ExpressiveShape.SoftBurst => ExpressiveShape.Cookie12,
        ExpressiveShape.Cookie12 => ExpressiveShape.SoftBurst,
        ExpressiveShape.Cookie4 => ExpressiveShape.Cookie6,
        ExpressiveShape.Cookie6 => ExpressiveShape.Cookie4,
        _ => null,
    };

    public static bool Swells(ExpressiveShape shape) => shape is ExpressiveShape.Arch or ExpressiveShape.Blob;

    public static IReadOnlyList<Point> Morph(ExpressiveShape from, ExpressiveShape to, double progress, double width, double height)
    {
        if (IsPolar(from) && IsPolar(to))
        {
            return FillBox(PolarUnit(angle => Lerp(Radius(from, angle), Radius(to, angle), progress)), width, height);
        }

        Point[] start = SampledOutline(from, width, height);
        Point[] end = SampledOutline(to, width, height);
        return [.. start.Select((point, index) => new Point(Lerp(point.X, end[index].X, progress), Lerp(point.Y, end[index].Y, progress)))];
    }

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

    private static bool IsPolar(ExpressiveShape shape) => shape is not (ExpressiveShape.Pill or ExpressiveShape.Squircle or ExpressiveShape.Arch or ExpressiveShape.Circle);

    private static double Lerp(double from, double to, double progress) => from + ((to - from) * progress);

    private static Point[] SampledOutline(ExpressiveShape shape, double width, double height) => shape switch
    {
        ExpressiveShape.Pill => PillOutline(width, height),
        ExpressiveShape.Squircle => FillBox(SquircleUnit(), width, height),
        _ => FillBox(PolarUnit(shape), width, height),
    };

    private static Point[] PillOutline(double width, double height)
    {
        bool wide = width >= height;
        double along = wide ? width : height;
        double across = wide ? height : width;
        double capReach = across / along;
        Point[] points = new Point[Samples];
        for (int index = 0; index < Samples; index++)
        {
            double angle = 2 * Math.PI * index / Samples;
            double u = wide ? Math.Cos(angle) : Math.Sin(angle);
            double v = wide ? Math.Sin(angle) : Math.Cos(angle);
            (double hitU, double hitV) = PillHit(u, v, capReach);
            double x = wide ? hitU : hitV;
            double y = wide ? hitV : hitU;
            points[index] = new Point((x + 1) * width / 2, (y + 1) * height / 2);
        }

        return points;
    }

    private static (double U, double V) PillHit(double u, double v, double capReach)
    {
        double flat = 1 - capReach;
        if (Math.Abs(v) > 1e-9)
        {
            double scale = 1 / Math.Abs(v);
            if (Math.Abs(u * scale) <= flat)
            {
                return (u * scale, Math.Sign(v));
            }
        }

        double centre = Math.CopySign(flat, u);
        double a = (u * u / (capReach * capReach)) + (v * v);
        double b = -2 * centre * u / (capReach * capReach);
        double c = (centre * centre / (capReach * capReach)) - 1;
        double rho = (-b + Math.Sqrt(Math.Max((b * b) - (4 * a * c), 0))) / (2 * a);
        return (rho * u, rho * v);
    }

    private static Point[] PolarUnit(ExpressiveShape shape) => PolarUnit(angle => Radius(shape, angle));

    private static Point[] PolarUnit(Func<double, double> radiusAt)
    {
        Point[] points = new Point[Samples];
        for (int index = 0; index < Samples; index++)
        {
            double angle = 2 * Math.PI * index / Samples;
            double radius = radiusAt(angle);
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
