using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Blocker.UI.Controls;

namespace Blocker.UI.Views;

/// <summary>A clock face of an expressive shape whose outline is the progress track: a rounded-end stroke starts at the top and runs clockwise along the edge by <see cref="Fraction"/> of its length, ending in a head dot.</summary>
internal sealed class SessionRing : Control
{
    private const double HeadDiameter = 14;
    private const int OutlineSamples = 480;

    /// <summary>Identifies the <see cref="Shape"/> property.</summary>
    public static readonly StyledProperty<ExpressiveShape> ShapeProperty = AvaloniaProperty.Register<SessionRing, ExpressiveShape>(nameof(Shape), ExpressiveShape.Circle);

    /// <summary>Identifies the <see cref="FaceBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> FaceBrushProperty = AvaloniaProperty.Register<SessionRing, IBrush?>(nameof(FaceBrush));

    /// <summary>Identifies the <see cref="Fraction"/> property.</summary>
    public static readonly StyledProperty<double> FractionProperty = AvaloniaProperty.Register<SessionRing, double>(nameof(Fraction));

    /// <summary>Identifies the <see cref="Thickness"/> property.</summary>
    public static readonly StyledProperty<double> ThicknessProperty = AvaloniaProperty.Register<SessionRing, double>(nameof(Thickness), 10);

    /// <summary>Identifies the <see cref="TrackBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> TrackBrushProperty = AvaloniaProperty.Register<SessionRing, IBrush?>(nameof(TrackBrush));

    /// <summary>Identifies the <see cref="ArcBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> ArcBrushProperty = AvaloniaProperty.Register<SessionRing, IBrush?>(nameof(ArcBrush));

    /// <summary>Identifies the <see cref="HeadBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> HeadBrushProperty = AvaloniaProperty.Register<SessionRing, IBrush?>(nameof(HeadBrush));

    static SessionRing() =>
        AffectsRender<SessionRing>(ShapeProperty, FaceBrushProperty, FractionProperty, ThicknessProperty, TrackBrushProperty, ArcBrushProperty, HeadBrushProperty);

    /// <summary>Gets or sets the part of the ring the arc covers, from 0 to 1.</summary>
    public double Fraction
    {
        get => GetValue(FractionProperty);
        set => SetValue(FractionProperty, value);
    }

    /// <summary>Gets or sets the stroke width of track and arc.</summary>
    public double Thickness
    {
        get => GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    /// <summary>Gets or sets the brush of the full ring behind the arc.</summary>
    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    /// <summary>Gets or sets the brush of the arc.</summary>
    public IBrush? ArcBrush
    {
        get => GetValue(ArcBrushProperty);
        set => SetValue(ArcBrushProperty, value);
    }

    /// <summary>Gets or sets the brush of the dot at the end of the arc; no dot is drawn when it is <see langword="null"/>.</summary>
    public IBrush? HeadBrush
    {
        get => GetValue(HeadBrushProperty);
        set => SetValue(HeadBrushProperty, value);
    }

    /// <summary>Gets or sets the outline the face and the progress follow.</summary>
    public ExpressiveShape Shape
    {
        get => GetValue(ShapeProperty);
        set => SetValue(ShapeProperty, value);
    }

    /// <summary>Gets or sets the brush filling the face inside the outline.</summary>
    public IBrush? FaceBrush
    {
        get => GetValue(FaceBrushProperty);
        set => SetValue(FaceBrushProperty, value);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        double inset = Math.Max(Thickness, HeadDiameter) / 2;
        Size size = new(Bounds.Width - (2 * inset), Bounds.Height - (2 * inset));
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        Point[] outline = Outline(size, inset);
        if (outline.Length < 2)
        {
            return;
        }

        Pen track = new(TrackBrush, Thickness, lineJoin: PenLineJoin.Round);
        context.DrawGeometry(FaceBrush, track, Polyline(outline, closed: true));
        double fraction = Math.Clamp(double.IsFinite(Fraction) ? Fraction : 0, 0, 1);
        if (fraction <= 0)
        {
            return;
        }

        Pen pen = new(ArcBrush, Thickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        Point[] arc = Prefix(outline, fraction);
        context.DrawGeometry(null, pen, Polyline(arc, closed: fraction >= 0.999));
        context.DrawEllipse(HeadBrush, null, arc[^1], HeadDiameter / 2, HeadDiameter / 2);
    }

    private static Point[] Prefix(Point[] outline, double fraction)
    {
        double total = 0;
        for (int i = 0; i < outline.Length; i++)
        {
            total += Distance(outline[i], outline[(i + 1) % outline.Length]);
        }

        double remaining = total * fraction;
        List<Point> arc = [outline[0]];
        for (int i = 0; i < outline.Length; i++)
        {
            Point from = outline[i];
            Point to = outline[(i + 1) % outline.Length];
            double step = Distance(from, to);
            if (step >= remaining)
            {
                arc.Add(step <= 0 ? to : from + ((to - from) * (remaining / step)));
                return [.. arc];
            }

            remaining -= step;
            arc.Add(to);
        }

        return [.. arc];
    }

    private static double Distance(Point from, Point to) => Math.Sqrt(((to.X - from.X) * (to.X - from.X)) + ((to.Y - from.Y) * (to.Y - from.Y)));

    private static StreamGeometry Polyline(Point[] points, bool closed)
    {
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(points[0], isFilled: closed);
            foreach (Point point in points.Skip(1))
            {
                context.LineTo(point);
            }

            context.EndFigure(closed);
        }

        return geometry;
    }

    private Point[] Outline(Size size, double inset)
    {
        Geometry shape = ShapeGeometry.Create(Shape, size);
        double length = shape.ContourLength;
        if (!(length > 0))
        {
            return [];
        }

        List<Point> points = [];
        for (int i = 0; i < OutlineSamples; i++)
        {
            if (shape.TryGetPointAtDistance(length * i / OutlineSamples, out Point point))
            {
                points.Add(new Point(point.X + inset, point.Y + inset));
            }
        }

        if (points.Count < 2)
        {
            return [];
        }

        Point centre = new((size.Width / 2) + inset, (size.Height / 2) + inset);
        Point[] shifted = [.. points];
        int top = 0;
        for (int i = 1; i < shifted.Length; i++)
        {
            if (Math.Abs(shifted[i].X - centre.X) + shifted[i].Y < Math.Abs(shifted[top].X - centre.X) + shifted[top].Y)
            {
                top = i;
            }
        }

        Point[] ordered = [.. shifted.Skip(top), .. shifted.Take(top)];
        Point probe = ordered[Math.Min(ordered.Length - 1, ordered.Length / 8)];
        return probe.X >= centre.X ? ordered : [ordered[0], .. ordered.Skip(1).Reverse()];
    }
}
