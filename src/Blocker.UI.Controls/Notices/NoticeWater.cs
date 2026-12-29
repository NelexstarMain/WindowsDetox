using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Blocker.UI.Controls.Rendering;

namespace Blocker.UI.Controls.Notices;

/// <summary>The lake under a <see cref="NoticeCard"/>: the mirror image of the pane below the waterline and the light that runs along it.</summary>
internal sealed class NoticeWater : Control
{
    /// <summary>How far above the waterline the pane floats at rest.</summary>
    public const double Gap = 6;

    /// <summary>How deep the mirror image reaches below the waterline.</summary>
    public const double Depth = 34;

    /// <summary>How far the light runs past the sides of the pane.</summary>
    public const double Reach = 36;

    public static readonly StyledProperty<double> WakeProperty = AvaloniaProperty.Register<NoticeWater, double>("Wake", 1);

    private const double Strip = 1;
    private const double Tail = 26;

    private static readonly StyledProperty<IBrush?> InkProperty = AvaloniaProperty.Register<NoticeWater, IBrush?>("Ink");
    private static readonly ImmutableLinearGradientBrush Beam = Glint(0.35);
    private static readonly ImmutableLinearGradientBrush Spark = Glint(0.5);
    private static readonly ImmutablePen Ripple = new(Glint(0.3), 1);

    private RenderTargetBitmap? _mirror;
    private double _surface = 1;

    static NoticeWater() => AffectsRender<NoticeWater>(WakeProperty);

    public NoticeWater()
    {
        IsHitTestVisible = false;
        UiVisuals.BindResource(this, InkProperty, "Blocker.Accent");
    }

    /// <summary>Takes the picture that is mirrored; <see langword="null"/> calms the water.</summary>
    public void Reflect(Control? pane)
    {
        _mirror?.Dispose();
        _mirror = null;
        if (pane is { Bounds: { Width: > 0, Height: > 0 } bounds })
        {
            double scale = TopLevel.GetTopLevel(pane)?.RenderScaling ?? 1;
            _mirror = new RenderTargetBitmap(PixelSize.FromSize(bounds.Size, scale), new Vector(96 * scale, 96 * scale));
            _mirror.Render(pane);
        }

        InvalidateVisual();
    }

    /// <summary>Tells how far the pane has come out of the water, 0 (below) to 1 (afloat).</summary>
    public void Rise(double surface)
    {
        _surface = surface;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        double wake = GetValue(WakeProperty);
        double line = Bounds.Height + Gap;
        if (_mirror is { } mirror)
        {
            DrawMirror(context, mirror, line, wake);
        }

        if (wake is > 0 and < 1)
        {
            DrawWake(context, line, wake);
        }
    }

    private static ImmutableLinearGradientBrush Glint(double shoulder) => new(
        [new(0, Colors.Transparent), new(shoulder, Colors.White), new(1 - shoulder, Colors.White), new(1, Colors.Transparent)],
        startPoint: RelativePoint.Parse("0%,0%"),
        endPoint: RelativePoint.Parse("100%,0%"));

    private void DrawMirror(DrawingContext context, RenderTargetBitmap mirror, double line, double wake)
    {
        double above = Math.Round(line * _surface);
        double calm = Math.Clamp((_surface - 0.7) / 0.3, 0, 1);
        double strength = 0.75 * (1 - (calm * calm));
        using (context.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
        {
            for (double depth = 0; depth < Depth; depth += Strip)
            {
                double low = above - depth - Strip;
                Rect slice = new Rect(0, low, Bounds.Width, Strip).Intersect(new Rect(Bounds.Size));
                if (slice.Height <= 0)
                {
                    continue;
                }

                double fade = 1 - (depth / Depth);
                double sway = Math.Sin((depth * 0.3) + (wake * 12)) * (depth * 0.12) * (1 - calm);
                using (context.PushOpacity(strength * fade * fade))
                using (context.PushTransform(new Matrix(1, 0, 0, -1, sway, line + above)))
                {
                    context.DrawImage(mirror, slice, slice);
                }
            }
        }
    }

    private void DrawWake(DrawingContext context, double line, double wake)
    {
        double spread = Motion.EaseOut(wake);
        double half = (Bounds.Width * (0.1 + (0.4 * spread))) + (Reach * spread);
        double middle = Bounds.Width / 2;
        double glow = 1 - (wake * wake);
        Rect beam = new(middle - half, line - 0.75, half * 2, 1.5);
        using (context.PushOpacity(glow * 0.3))
        using (context.PushOpacityMask(Beam, beam))
        {
            context.DrawRectangle(GetValue(InkProperty), null, beam.Translate(new Vector(0, 1.5)));
            context.DrawRectangle(GetValue(InkProperty), null, beam);
        }

        using (context.PushOpacity(glow))
        {
            context.DrawRectangle(Beam, null, beam);
            context.DrawEllipse(Spark, null, new Point(middle - half + Tail, line), Tail, 1.6);
            context.DrawEllipse(Spark, null, new Point(middle + half - Tail, line), Tail, 1.6);
        }

        for (int ring = 1; ring <= 2; ring++)
        {
            double age = Math.Clamp((wake * 1.25) - (ring * 0.14), 0, 1);
            double grown = Motion.EaseOut(age);
            using (context.PushOpacity((1 - age) * Math.Min(age * 6, 1) * 0.7))
            {
                context.DrawEllipse(null, Ripple, new Point(middle, line + 2), (Bounds.Width * 0.46 * grown) + 8, (5 + (8 * ring)) * grown);
            }
        }
    }
}
