using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Blocker.UI.Controls;

/// <summary>
/// The knob of a switch and the colour that fills the track behind it. The two sides of the knob travel on springs of different speed,
/// so it stretches like a drop in the direction it moves and gathers itself when it lands; a press squeezes it.
/// </summary>
public sealed class SwitchKnob : Control
{
    /// <summary>Identifies the <see cref="IsOn"/> styled property.</summary>
    public static readonly StyledProperty<bool?> IsOnProperty = AvaloniaProperty.Register<SwitchKnob, bool?>(nameof(IsOn), false);

    /// <summary>Identifies the <see cref="IsPressed"/> styled property.</summary>
    public static readonly StyledProperty<bool> IsPressedProperty = AvaloniaProperty.Register<SwitchKnob, bool>(nameof(IsPressed));

    /// <summary>Identifies the <see cref="Knob"/> styled property.</summary>
    public static readonly StyledProperty<IBrush?> KnobProperty = AvaloniaProperty.Register<SwitchKnob, IBrush?>(nameof(Knob));

    /// <summary>Identifies the <see cref="KnobOn"/> styled property.</summary>
    public static readonly StyledProperty<IBrush?> KnobOnProperty = AvaloniaProperty.Register<SwitchKnob, IBrush?>(nameof(KnobOn));

    /// <summary>Identifies the <see cref="Fill"/> styled property.</summary>
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<SwitchKnob, IBrush?>(nameof(Fill));

    /// <summary>Identifies the <see cref="Start"/> styled property.</summary>
    public static readonly StyledProperty<double> StartProperty = AvaloniaProperty.Register<SwitchKnob, double>(nameof(Start), 3.5);

    /// <summary>Identifies the <see cref="End"/> styled property.</summary>
    public static readonly StyledProperty<double> EndProperty = AvaloniaProperty.Register<SwitchKnob, double>(nameof(End), 19.5);

    private const double Inner = 41;
    private const double Border = 1.5;
    private const double Middle = 11.5;
    private const double OffCenter = 11.5;
    private const double Travel = 18;
    private const double Squeeze = 3;

    static SwitchKnob() => AffectsRender<SwitchKnob>(KnobProperty, KnobOnProperty, FillProperty, StartProperty, EndProperty);

    /// <summary>Initializes a new instance of the <see cref="SwitchKnob"/> class.</summary>
    public SwitchKnob()
    {
        Width = Inner;
        Height = Middle * 2;
        AttachedToVisualTree += (_, _) => Land();
        DetachedFromVisualTree += (_, _) => Land();
    }

    /// <summary>Gets or sets whether the switch is on.</summary>
    public bool? IsOn
    {
        get => GetValue(IsOnProperty);
        set => SetValue(IsOnProperty, value);
    }

    /// <summary>Gets or sets whether the switch is held down.</summary>
    public bool IsPressed
    {
        get => GetValue(IsPressedProperty);
        set => SetValue(IsPressedProperty, value);
    }

    /// <summary>Gets or sets the colour of the knob when off.</summary>
    public IBrush? Knob
    {
        get => GetValue(KnobProperty);
        set => SetValue(KnobProperty, value);
    }

    /// <summary>Gets or sets the colour of the knob when on; it takes over as the knob travels.</summary>
    public IBrush? KnobOn
    {
        get => GetValue(KnobOnProperty);
        set => SetValue(KnobOnProperty, value);
    }

    /// <summary>Gets or sets the colour that fills the track when on.</summary>
    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the left side of the knob.</summary>
    public double Start
    {
        get => GetValue(StartProperty);
        set => SetValue(StartProperty, value);
    }

    /// <summary>Gets or sets the right side of the knob.</summary>
    public double End
    {
        get => GetValue(EndProperty);
        set => SetValue(EndProperty, value);
    }

    /// <summary>Where the two sides of the knob rest.</summary>
    /// <param name="on">Whether the switch is on.</param>
    /// <param name="pressed">Whether it is held down.</param>
    /// <returns>The left and the right side, from the inside of the track.</returns>
    public static (double Start, double End) Resting(bool on, bool pressed)
    {
        double squeeze = pressed ? Squeeze : 0;
        return on ? (20.5 - squeeze, 38.5) : (3.5, 19.5 + squeeze);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        double center = (Start + End) / 2;
        double progress = Math.Clamp((center - OffCenter - (Squeeze / 2)) / (Travel - Squeeze), 0, 1);
        if (progress > 0 && Fill is { } fill)
        {
            double width = Math.Clamp(End + (2.5 * progress), Middle * 2, Inner);
            Rect track = new Rect(0, 0, width, Middle * 2).Inflate(Border);
            using (context.PushOpacity(Math.Min(progress * 2.5, 1)))
            {
                context.DrawRectangle(fill, null, new RoundedRect(track, track.Height / 2));
            }
        }

        double diameter = 16 + (2 * progress);
        double length = Math.Max(End - Start, 8);
        double height = diameter - Math.Min(Math.Max(length - diameter, 0) * 0.3, 4);
        RoundedRect knob = new(new Rect(center - (length / 2), Middle - (height / 2), length, height), height / 2);
        context.DrawRectangle(Knob, null, knob);
        using (context.PushOpacity(progress))
        {
            context.DrawRectangle(KnobOn, null, knob);
        }
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != IsOnProperty && change.Property != IsPressedProperty)
        {
            return;
        }

        if (!this.IsAttachedToVisualTree() || !IsEffectivelyVisible || !Motion.Enabled)
        {
            Land();
            return;
        }

        (double start, double end) = Resting(IsOn == true, IsPressed);
        bool rightwards = start + end > Start + End;
        _ = Motion.Follow(this, StartProperty, start, rightwards ? MotionSpring.Fluid : MotionSpring.Snappy);
        _ = Motion.Follow(this, EndProperty, end, rightwards ? MotionSpring.Snappy : MotionSpring.Fluid);
    }

    private void Land()
    {
        Motion.Stop(this, StartProperty);
        Motion.Stop(this, EndProperty);
        (Start, End) = Resting(IsOn == true, IsPressed);
    }
}
