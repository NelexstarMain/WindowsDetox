using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Blocker.UI.Controls;

/// <summary>
/// A soft light that glides once across a pane of glass when the pointer arrives: a faint wash over the face and a brighter run along
/// the rim. It draws nothing at rest.
/// </summary>
public sealed class Glint : Control
{
    /// <summary>Identifies the <see cref="IsActive"/> styled property.</summary>
    public static readonly StyledProperty<bool> IsActiveProperty = AvaloniaProperty.Register<Glint, bool>(nameof(IsActive));

    /// <summary>Identifies the <see cref="Surface"/> styled property.</summary>
    public static readonly StyledProperty<IBrush?> SurfaceProperty = AvaloniaProperty.Register<Glint, IBrush?>(nameof(Surface));

    /// <summary>Identifies the <see cref="CornerRadius"/> styled property.</summary>
    public static readonly StyledProperty<CornerRadius> CornerRadiusProperty = AvaloniaProperty.Register<Glint, CornerRadius>(nameof(CornerRadius));

    /// <summary>Identifies the <see cref="Sweep"/> styled property.</summary>
    public static readonly StyledProperty<double> SweepProperty = AvaloniaProperty.Register<Glint, double>(nameof(Sweep));

    /// <summary>How long the light takes to cross.</summary>
    public static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(520);

    static Glint() => AffectsRender<Glint>(SweepProperty);

    /// <summary>Initializes a new instance of the <see cref="Glint"/> class.</summary>
    public Glint()
    {
        IsHitTestVisible = false;
        DetachedFromVisualTree += (_, _) => Rest();
    }

    /// <summary>Gets or sets whether the pointer is on the pane; turning it on starts one sweep.</summary>
    public bool IsActive
    {
        get => GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    /// <summary>Gets or sets the brush of the pane; a transparent pane only glints when it is square, like an icon button.</summary>
    public IBrush? Surface
    {
        get => GetValue(SurfaceProperty);
        set => SetValue(SurfaceProperty, value);
    }

    /// <summary>Gets or sets the corners of the pane.</summary>
    public CornerRadius CornerRadius
    {
        get => GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    /// <summary>Gets or sets how far the light has travelled, 0 to 1; both ends are dark.</summary>
    public double Sweep
    {
        get => GetValue(SweepProperty);
        set => SetValue(SweepProperty, value);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        Size size = Bounds.Size;
        if (Sweep <= 0 || Sweep >= 1 || size.Width <= 1 || size.Height <= 1)
        {
            return;
        }

        double half = Math.Max(size.Width * 0.28, 22);
        double center = -half + (Sweep * (size.Width + (2 * half)));
        double strength = Math.Sqrt(Math.Sin(Math.PI * Sweep)) * (Surface is ISolidColorBrush { Color.A: 0 } ? 0.55 : 1);
        RoundedRect pane = new(new Rect(size).Deflate(0.75), CornerRadius);
        context.DrawRectangle(Band(center, half, size.Height, 0.2 * strength), null, pane);
        context.DrawRectangle(null, new Pen(Band(center, half, size.Height, strength), 1.5), pane);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsActiveProperty && change.GetNewValue<bool>() && Sweep <= 0 && Motion.Enabled && Glints())
        {
            _ = Motion.Tween(this, SweepProperty, 0, 1, Duration, Motion.EaseInOut);
        }
    }

    private static LinearGradientBrush Band(double center, double half, double height, double alpha)
    {
        Color light = Color.FromArgb((byte)(alpha * 255), 255, 255, 255);
        Color dark = Color.FromArgb(0, 255, 255, 255);
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(center - half, height, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(center + half, 0, RelativeUnit.Absolute),
            GradientStops = { new GradientStop(dark, 0), new GradientStop(light, 0.5), new GradientStop(dark, 1) },
        };
    }

    private bool Glints() => Surface is ISolidColorBrush { Color.A: 0 } ? Bounds.Width <= Bounds.Height + 1 : Surface is not null;

    private void Rest()
    {
        Motion.Stop(this, SweepProperty);
        Sweep = 0;
    }
}
