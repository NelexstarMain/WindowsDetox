using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace Blocker.UI.Controls.Rendering;

/// <summary>A small ring that fills clockwise from the top, with a count in the middle.</summary>
internal sealed class ProgressRing : Control
{
    private const double Diameter = 44;
    private const double Stroke = 4;
    private const double FullTurn = 360;

    internal static readonly StyledProperty<double> ShareProperty = AvaloniaProperty.Register<ProgressRing, double>(nameof(Share));

    static ProgressRing() => AffectsRender<ProgressRing>(ShareProperty);

    internal double Share
    {
        get => GetValue(ShareProperty);
        set => SetValue(ShareProperty, value);
    }

    internal string Text { get; init; } = string.Empty;

    /// <summary>Formats the middle of the ring: "2/4" for small whole counts, else a percentage.</summary>
    /// <param name="value">Current value.</param>
    /// <param name="maximum">Maximum value.</param>
    /// <returns>At most five characters.</returns>
    public static string Label(double value, double maximum) =>
        maximum is > 0 and < 100 && value % 1 == 0 && maximum % 1 == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{Math.Clamp(value, 0, maximum):0}/{maximum:0}")
            : string.Create(CultureInfo.InvariantCulture, $"{ChartScale.Ratio(value, maximum) * 100:0}%");

    /// <summary>Shows <paramref name="to"/>, turning there from <paramref name="from"/> when motion is on.</summary>
    /// <param name="from">Share to start from.</param>
    /// <param name="to">Share to end at.</param>
    public void TurnTo(double from, double to)
    {
        AutomationProperties.SetName(this, "Progress " + Text);
        Share = Motion.Enabled ? from : to;
        if (Motion.Enabled && from != to)
        {
            ChartReveal.WhenAttached(this, () => ChartReveal.Play(this, Motion.Emphasis, progress => Share = from + ((to - from) * progress)));
        }
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        var centre = new Point(Bounds.Width / 2, Bounds.Height / 2);
        double radius = (Diameter - Stroke) / 2;
        context.DrawEllipse(null, new Pen(Brush("Blocker.Bg.Selected"), Stroke), centre, radius, radius);
        IBrush ink = Brush("Blocker.Accent");
        if (Share >= 1)
        {
            context.DrawEllipse(null, new Pen(ink, Stroke), centre, radius, radius);
        }
        else if (Share > 0)
        {
            context.DrawGeometry(null, new Pen(ink, Stroke, lineCap: PenLineCap.Round), Arc(centre, radius, Share * FullTurn));
        }

        FontFamily family = this.TryFindResource("Blocker.Font.Ui", ActualThemeVariant, out object? found) && found is FontFamily font ? font : FontFamily.Default;
        var count = new FormattedText(Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyle.Normal, FontWeight.SemiBold), 13, Brush("Blocker.Text.Primary"));
        context.DrawText(count, new Point(centre.X - (count.Width / 2), centre.Y - (count.Height / 2)));
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize) => new(Diameter, Diameter);

    private static StreamGeometry Arc(Point centre, double radius, double degrees)
    {
        double angle = (degrees - 90) * Math.PI / 180;
        var arc = new StreamGeometry();
        using StreamGeometryContext context = arc.Open();
        context.BeginFigure(new Point(centre.X, centre.Y - radius), false);
        context.ArcTo(new Point(centre.X + (radius * Math.Cos(angle)), centre.Y + (radius * Math.Sin(angle))), new Size(radius, radius), 0, degrees > 180, SweepDirection.Clockwise);
        context.EndFigure(false);
        return arc;
    }

    private IBrush Brush(string key) => this.TryFindResource(key, ActualThemeVariant, out object? found) && found is IBrush brush ? brush : Brushes.Gray;
}
