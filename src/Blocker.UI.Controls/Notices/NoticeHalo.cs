using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Blocker.UI.Controls.Rendering;

namespace Blocker.UI.Controls.Notices;

/// <summary>The ring of light that runs once from the moon across the pane when a milestone arrives.</summary>
internal sealed class NoticeHalo : Control
{
    public static readonly StyledProperty<double> ProgressProperty = AvaloniaProperty.Register<NoticeHalo, double>("Progress", 1);

    private static readonly StyledProperty<IBrush?> InkProperty = AvaloniaProperty.Register<NoticeHalo, IBrush?>("Ink");

    static NoticeHalo() => AffectsRender<NoticeHalo>(ProgressProperty);

    public NoticeHalo()
    {
        IsHitTestVisible = false;
        UiVisuals.BindResource(this, InkProperty, "Blocker.Accent");
    }

    public Point Center { get; init; }

    public override void Render(DrawingContext context)
    {
        double progress = GetValue(ProgressProperty);
        if (progress is <= 0 or >= 1)
        {
            return;
        }

        double radius = 12 + (Bounds.Width * progress);
        double glow = 1 - progress;
        for (double width = 18; width > 1; width /= 2)
        {
            using (context.PushOpacity(glow * 0.45))
            {
                context.DrawEllipse(null, new Pen(Brushes.White, width), Center, radius, radius);
            }
        }

        using (context.PushOpacity(glow * 0.3))
        {
            context.DrawEllipse(null, new Pen(GetValue(InkProperty)), Center, radius + 10, radius + 10);
        }
    }
}
