using System.Windows;
using System.Windows.Media;

namespace Blocker.UI.Views;

/// <summary>A thick ring with a rounded-end arc that starts at the top and sweeps clockwise by <see cref="Fraction"/> of a full turn, ending in a head dot.</summary>
internal sealed class SessionRing : FrameworkElement
{
    private const double HeadDiameter = 14;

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

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double radius = (Math.Min(ActualWidth, ActualHeight) - Thickness) / 2;
        if (radius <= 0)
        {
            return;
        }

        var centre = new Point(ActualWidth / 2, ActualHeight / 2);
        drawingContext.DrawEllipse(null, new Pen(TrackBrush, Thickness), centre, radius, radius);
        double fraction = Math.Clamp(double.IsFinite(Fraction) ? Fraction : 0, 0, 1);
        if (fraction <= 0)
        {
            return;
        }

        var pen = new Pen(ArcBrush, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (fraction >= 0.999)
        {
            drawingContext.DrawEllipse(null, pen, centre, radius, radius);
            DrawHead(drawingContext, new Point(centre.X, centre.Y - radius));
            return;
        }

        double angle = fraction * 2 * Math.PI;
        var start = new Point(centre.X, centre.Y - radius);
        var end = new Point(centre.X + (radius * Math.Sin(angle)), centre.Y - (radius * Math.Cos(angle)));
        var figure = new PathFigure(start, [new ArcSegment(end, new Size(radius, radius), 0, fraction > 0.5, SweepDirection.Clockwise, true)], false);
        var geometry = new PathGeometry([figure]);
        geometry.Freeze();
        drawingContext.DrawGeometry(null, pen, geometry);
        DrawHead(drawingContext, end);
    }

    private void DrawHead(DrawingContext drawingContext, Point at) =>
        drawingContext.DrawEllipse(HeadBrush, null, at, HeadDiameter / 2, HeadDiameter / 2);
}
