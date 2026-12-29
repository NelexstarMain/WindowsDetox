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

    internal static readonly StyledProperty<double> PulseProperty = AvaloniaProperty.Register<ProgressRing, double>(nameof(Pulse));

    private static readonly TimeSpan PulseDuration = TimeSpan.FromMilliseconds(520);
    private static readonly TimeSpan PulseDelay = TimeSpan.FromMilliseconds(220);

    static ProgressRing() => AffectsRender<ProgressRing>(ShareProperty, PulseProperty);

    internal double Share
    {
        get => GetValue(ShareProperty);
        set => SetValue(ShareProperty, value);
    }

    /// <summary>Gets the progress of the one ripple that marks reaching a full ring; 0 and 1 draw nothing.</summary>
    internal double Pulse => GetValue(PulseProperty);

    /// <summary>Gets the share the ring is turning towards.</summary>
    internal double Target { get; private set; }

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
        Target = to;
        Motion.Stop(this, ShareProperty);
        Share = Motion.Enabled ? from : to;
        if (Motion.Enabled && from != to)
        {
            ChartReveal.WhenAttached(this, () =>
            {
                _ = Motion.Follow(this, ShareProperty, to, MotionSpring.Fluid);
                if (to >= 1 && from < 1)
                {
                    _ = Motion.Animate(this, PulseProperty, 0, 1, PulseDuration, delay: PulseDelay);
                }
            });
        }
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        var centre = new Point(Bounds.Width / 2, Bounds.Height / 2);
        double radius = (Diameter - Stroke) / 2;
        context.DrawEllipse(null, new Pen(Brush("Blocker.Bg.Selected"), Stroke), centre, radius, radius);
        IBrush ink = Brush("Blocker.Accent");
        if (Pulse is > 0 and < 1)
        {
            using (context.PushOpacity(0.6 * (1 - Pulse)))
            {
                double reach = radius + 2 + (10 * Motion.EaseOut(Pulse));
                context.DrawEllipse(null, new Pen(ink, 2), centre, reach, reach);
            }
        }

        if (Share >= 1)
        {
            double swell = Pulse is > 0 and < 1 ? 2 * Math.Sin(Math.PI * Pulse) : 0;
            context.DrawEllipse(null, new Pen(ink, Stroke + swell), centre, radius, radius);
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
