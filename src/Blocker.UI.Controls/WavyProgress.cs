using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Blocker.UI.Controls;

/// <summary>
/// A progress bar drawn as a wave: the finished part undulates in the accent colour, a small gap follows, then a flat track with a
/// stop dot at its end. Indeterminate, a short wave segment travels across while the wave drifts; while the value is between zero and the
/// maximum the wave drifts slowly. With Windows animations switched off, or the window hidden or minimised, it stands still.
/// </summary>
public sealed class WavyProgress : FrameworkElement
{
    /// <summary>Identifies the <see cref="Value"/> dependency property.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(WavyProgress),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((WavyProgress)d)._gate.Update()));

    /// <summary>Identifies the <see cref="Maximum"/> dependency property.</summary>
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(WavyProgress),
        new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((WavyProgress)d)._gate.Update()));

    /// <summary>Identifies the <see cref="IsIndeterminate"/> dependency property.</summary>
    public static readonly DependencyProperty IsIndeterminateProperty = DependencyProperty.Register(
        nameof(IsIndeterminate), typeof(bool), typeof(WavyProgress),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((WavyProgress)d)._gate.Update()));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(WavyProgress),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="Track"/> dependency property.</summary>
    public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
        nameof(Track), typeof(Brush), typeof(WavyProgress),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>How long the wave takes to drift by one wavelength while indeterminate.</summary>
    public static readonly TimeSpan DriftPeriod = TimeSpan.FromMilliseconds(1200);

    /// <summary>How long the wave takes to drift by one wavelength while the value is between zero and the maximum.</summary>
    public static readonly TimeSpan ActiveDriftPeriod = TimeSpan.FromSeconds(2);

    /// <summary>How long the indeterminate segment takes to cross the bar.</summary>
    public static readonly TimeSpan TravelPeriod = TimeSpan.FromMilliseconds(1800);

    private static readonly DependencyProperty PhaseProperty = DependencyProperty.Register(
        "Phase", typeof(double), typeof(WavyProgress),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly DependencyProperty TravelProperty = DependencyProperty.Register(
        "Travel", typeof(double), typeof(WavyProgress),
        new FrameworkPropertyMetadata(0.45, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Brush FallbackFill = Frozen(new SolidColorBrush(Color.FromRgb(0x97, 0xAD, 0x52)));
    private static readonly Brush FallbackTrack = Frozen(new SolidColorBrush(Color.FromArgb(0x17, 0xFF, 0xFF, 0xFF)));

    private readonly ContinuousMotionGate _gate;

    private Drift _drift;

    /// <summary>Initializes a new instance of the <see cref="WavyProgress"/> class.</summary>
    public WavyProgress()
    {
        Height = WavyMath.Height;
        IsHitTestVisible = false;
        _gate = new ContinuousMotionGate(this, UpdateAnimation);
    }

    /// <summary>Gets or sets the finished amount between zero and <see cref="Maximum"/>.</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Gets or sets the value that counts as complete.</summary>
    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    /// <summary>Gets or sets whether the bar shows unknown progress.</summary>
    public bool IsIndeterminate
    {
        get => (bool)GetValue(IsIndeterminateProperty);
        set => SetValue(IsIndeterminateProperty, value);
    }

    /// <summary>Gets or sets the brush of the wave and the stop dot; the accent bar colour when unset.</summary>
    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the brush of the flat track; the strong glass fill when unset.</summary>
    public Brush? Track
    {
        get => (Brush?)GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, WavyMath.Height);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        if (width <= 0)
        {
            return;
        }

        Brush fill = Fill ?? TryFindResource("Blocker.Accent.Bar") as Brush ?? FallbackFill;
        Brush track = Track ?? TryFindResource("Blocker.Glass.FillStrong") as Brush ?? FallbackTrack;
        double centre = WavyMath.Height / 2;
        double phase = (double)GetValue(PhaseProperty);
        if (IsIndeterminate)
        {
            DrawIndeterminate(drawingContext, width, centre, phase, fill, track);
            return;
        }

        WavyMath.Layout layout = WavyMath.Compute(width, WavyMath.Fraction(Value, Maximum));
        if (layout.HasTrack)
        {
            DrawTrack(drawingContext, track, layout.TrackStart, layout.TrackEnd, centre);
        }

        if (layout.HasWave)
        {
            DrawWave(drawingContext, fill, layout.WaveStart, layout.WaveEnd, centre, phase);
        }

        if (layout.ShowDot)
        {
            drawingContext.DrawEllipse(fill, null, new Point(width - (WavyMath.DotSize / 2), centre), WavyMath.DotSize / 2, WavyMath.DotSize / 2);
        }
    }

    private static T Frozen<T>(T freezable)
        where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }

    private static void DrawTrack(DrawingContext context, Brush brush, double from, double to, double centre) =>
        context.DrawRectangle(brush, null, new Rect(from, centre - (WavyMath.TrackThickness / 2), to - from, WavyMath.TrackThickness));

    private static void DrawWave(DrawingContext context, Brush brush, double from, double to, double centre, double phase)
    {
        IReadOnlyList<Point> points = WavyMath.WavePoints(from, to, centre, phase);
        StreamGeometry wave = new();
        using (StreamGeometryContext geometry = wave.Open())
        {
            geometry.BeginFigure(points[0], false, false);
            geometry.PolyLineTo([.. points.Skip(1)], true, true);
        }

        wave.Freeze();
        Pen pen = new(brush, WavyMath.StrokeThickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        context.DrawGeometry(null, pen, wave);
    }

    private void DrawIndeterminate(DrawingContext context, double width, double centre, double phase, Brush fill, Brush track)
    {
        DrawTrack(context, track, 0, width, centre);
        (double start, double end) = WavyMath.Segment(width, (double)GetValue(TravelProperty));
        double cap = WavyMath.StrokeThickness / 2;
        if (end - start > WavyMath.StrokeThickness)
        {
            DrawWave(context, fill, start + cap, end - cap, centre, phase);
        }
    }

    private void UpdateAnimation()
    {
        bool active = Value > 0 && Value < Maximum;
        Drift wanted = !_gate.CanRun ? Drift.None : IsIndeterminate ? Drift.Travelling : active ? Drift.Steady : Drift.None;
        if (wanted == _drift)
        {
            return;
        }

        _drift = wanted;
        if (wanted == Drift.None)
        {
            StopAnimation();
            return;
        }

        DoubleAnimation drift = new(0, WavyMath.Wavelength, IsIndeterminate ? DriftPeriod : ActiveDriftPeriod) { RepeatBehavior = RepeatBehavior.Forever };
        BeginAnimation(PhaseProperty, drift);
        if (!IsIndeterminate)
        {
            BeginAnimation(TravelProperty, null);
            return;
        }

        DoubleAnimation travel = new(0, 1, TravelPeriod) { RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
        BeginAnimation(TravelProperty, travel);
    }

    private enum Drift
    {
        None,
        Steady,
        Travelling,
    }

    private void StopAnimation()
    {
        BeginAnimation(PhaseProperty, null);
        BeginAnimation(TravelProperty, null);
    }
}
