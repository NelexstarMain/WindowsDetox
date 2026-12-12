using System.Windows;
using System.Windows.Media;
using Blocker.UI.Controls;

namespace Blocker.UI.Views;

/// <summary>A clock face of an expressive shape whose outline is the progress track: a rounded-end stroke starts at the top and runs clockwise along the edge by <see cref="Fraction"/> of its length, ending in a head dot.</summary>
internal sealed class SessionRing : FrameworkElement
{
    private const double HeadDiameter = 14;

    /// <summary>Identifies the <see cref="Shape"/> property.</summary>
    public static readonly DependencyProperty ShapeProperty = DependencyProperty.Register(
        nameof(Shape), typeof(ExpressiveShape), typeof(SessionRing), new FrameworkPropertyMetadata(ExpressiveShape.Circle, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="FaceBrush"/> property.</summary>
    public static readonly DependencyProperty FaceBrushProperty = DependencyProperty.Register(
        nameof(FaceBrush), typeof(Brush), typeof(SessionRing), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="Fraction"/> property.</summary>
    public static readonly DependencyProperty FractionProperty = DependencyProperty.Register(
        nameof(Fraction), typeof(double), typeof(SessionRing), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="Thickness"/> property.</summary>
    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness), typeof(double), typeof(SessionRing), new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="TrackBrush"/> property.</summary>
    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush), typeof(Brush), typeof(SessionRing), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="ArcBrush"/> property.</summary>
    public static readonly DependencyProperty ArcBrushProperty = DependencyProperty.Register(
        nameof(ArcBrush), typeof(Brush), typeof(SessionRing), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="HeadBrush"/> property.</summary>
    public static readonly DependencyProperty HeadBrushProperty = DependencyProperty.Register(
        nameof(HeadBrush), typeof(Brush), typeof(SessionRing), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Gets or sets the part of the ring the arc covers, from 0 to 1.</summary>
    public double Fraction
    {
        get => (double)GetValue(FractionProperty);
        set => SetValue(FractionProperty, value);
    }

    /// <summary>Gets or sets the stroke width of track and arc.</summary>
    public double Thickness
    {
        get => (double)GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    /// <summary>Gets or sets the brush of the full ring behind the arc.</summary>
    public Brush? TrackBrush
    {
        get => (Brush?)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    /// <summary>Gets or sets the brush of the arc.</summary>
    public Brush? ArcBrush
    {
        get => (Brush?)GetValue(ArcBrushProperty);
        set => SetValue(ArcBrushProperty, value);
    }

    /// <summary>Gets or sets the brush of the dot at the end of the arc; no dot is drawn when it is <see langword="null"/>.</summary>
    public Brush? HeadBrush
    {
        get => (Brush?)GetValue(HeadBrushProperty);
        set => SetValue(HeadBrushProperty, value);
    }

    /// <summary>Gets or sets the outline the face and the progress follow.</summary>
    public ExpressiveShape Shape
    {
        get => (ExpressiveShape)GetValue(ShapeProperty);
        set => SetValue(ShapeProperty, value);
    }

    /// <summary>Gets or sets the brush filling the face inside the outline.</summary>
    public Brush? FaceBrush
    {
        get => (Brush?)GetValue(FaceBrushProperty);
        set => SetValue(FaceBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double inset = Math.Max(Thickness, HeadDiameter) / 2;
        var size = new Size(ActualWidth - (2 * inset), ActualHeight - (2 * inset));
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        Point[] outline = Outline(size, inset);
        drawingContext.DrawGeometry(FaceBrush, new Pen(TrackBrush, Thickness) { LineJoin = PenLineJoin.Round }, Polyline(outline, closed: true));
        double fraction = Math.Clamp(double.IsFinite(Fraction) ? Fraction : 0, 0, 1);
        if (fraction <= 0)
        {
            return;
        }

        var pen = new Pen(ArcBrush, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        Point[] arc = Prefix(outline, fraction);
        drawingContext.DrawGeometry(null, pen, Polyline(arc, closed: fraction >= 0.999));
        drawingContext.DrawEllipse(HeadBrush, null, arc[^1], HeadDiameter / 2, HeadDiameter / 2);
    }

    private Point[] Outline(Size size, double inset)
    {
        PathGeometry flat = ShapeGeometry.Create(Shape, size).GetFlattenedPathGeometry(0.1, ToleranceType.Absolute);
        List<Point> points = [];
        foreach (PathFigure figure in flat.Figures)
        {
            points.Add(figure.StartPoint);
            foreach (PathSegment segment in figure.Segments)
            {
                switch (segment)
                {
                    case PolyLineSegment poly:
                        points.AddRange(poly.Points);
                        break;
                    case LineSegment line:
                        points.Add(line.Point);
                        break;
                }
            }
        }

        var centre = new Point(size.Width / 2, size.Height / 2);
        Point[] shifted = [.. points.Select(p => new Point(p.X + inset, p.Y + inset))];
        centre.Offset(inset, inset);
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

    private static Point[] Prefix(Point[] outline, double fraction)
    {
        double total = 0;
        for (int i = 0; i < outline.Length; i++)
        {
            total += (outline[(i + 1) % outline.Length] - outline[i]).Length;
        }

        double remaining = total * fraction;
        List<Point> arc = [outline[0]];
        for (int i = 0; i < outline.Length; i++)
        {
            Point from = outline[i];
            Point to = outline[(i + 1) % outline.Length];
            double step = (to - from).Length;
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

    private static StreamGeometry Polyline(Point[] points, bool closed)
    {
        var geometry = new StreamGeometry();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(points[0], isFilled: closed, isClosed: closed);
            context.PolyLineTo(points[1..], isStroked: true, isSmoothJoin: true);
        }

        geometry.Freeze();
        return geometry;
    }
}
