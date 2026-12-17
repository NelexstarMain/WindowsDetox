using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Blocker.UI.Controls;

/// <summary>
/// A progress bar drawn as a wave: the finished part undulates in the accent colour, a small gap follows, then a flat track with a
/// stop dot at its end. Indeterminate, a short wave segment travels across while the wave drifts; while the value is between zero and the
/// maximum the wave drifts slowly. With Windows animations switched off, or the window hidden or minimised, it stands still.
/// </summary>
public sealed class WavyProgress : Control
{
    /// <summary>Identifies the <see cref="Value"/> styled property.</summary>
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<WavyProgress, double>(nameof(Value));

    /// <summary>Identifies the <see cref="Maximum"/> styled property.</summary>
    public static readonly StyledProperty<double> MaximumProperty =
        AvaloniaProperty.Register<WavyProgress, double>(nameof(Maximum), 100.0);

    /// <summary>Identifies the <see cref="IsIndeterminate"/> styled property.</summary>
    public static readonly StyledProperty<bool> IsIndeterminateProperty =
        AvaloniaProperty.Register<WavyProgress, bool>(nameof(IsIndeterminate));

    /// <summary>Identifies the <see cref="Fill"/> styled property.</summary>
    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<WavyProgress, IBrush?>(nameof(Fill));

    /// <summary>Identifies the <see cref="Track"/> styled property.</summary>
    public static readonly StyledProperty<IBrush?> TrackProperty =
        AvaloniaProperty.Register<WavyProgress, IBrush?>(nameof(Track));

    /// <summary>How long the wave takes to drift by one wavelength while indeterminate.</summary>
    public static readonly TimeSpan DriftPeriod = TimeSpan.FromMilliseconds(1200);

    /// <summary>How long the wave takes to drift by one wavelength while the value is between zero and the maximum.</summary>
    public static readonly TimeSpan ActiveDriftPeriod = TimeSpan.FromSeconds(2);

    /// <summary>How long the indeterminate segment takes to cross the bar.</summary>
    public static readonly TimeSpan TravelPeriod = TimeSpan.FromMilliseconds(1800);

    private static readonly IBrush FallbackFill = new ImmutableSolidColorBrush(Color.FromRgb(0x97, 0xAD, 0x52));
    private static readonly IBrush FallbackTrack = new ImmutableSolidColorBrush(Color.FromArgb(0x17, 0xFF, 0xFF, 0xFF));

    private readonly ContinuousMotionGate _gate;

    private Drift _drift;
    private long _started;
    private double _phase;
    private double _travel = 0.45;
    private bool _frameRequested;

    /// <summary>Initializes a new instance of the <see cref="WavyProgress"/> class.</summary>
    public WavyProgress()
    {
        Height = WavyMath.Height;
        IsHitTestVisible = false;
        _gate = new ContinuousMotionGate(this, UpdateAnimation);
    }

    static WavyProgress()
    {
        AffectsRender<WavyProgress>(ValueProperty, MaximumProperty, IsIndeterminateProperty, FillProperty, TrackProperty);
        ValueProperty.Changed.AddClassHandler<WavyProgress>((bar, _) => bar._gate.Update());
        MaximumProperty.Changed.AddClassHandler<WavyProgress>((bar, _) => bar._gate.Update());
        IsIndeterminateProperty.Changed.AddClassHandler<WavyProgress>((bar, _) => bar._gate.Update());
    }

    private enum Drift
    {
        None,
        Steady,
        Travelling,
    }

    /// <summary>Gets or sets the finished amount between zero and <see cref="Maximum"/>.</summary>
    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Gets or sets the value that counts as complete.</summary>
    public double Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    /// <summary>Gets or sets whether the bar shows unknown progress.</summary>
    public bool IsIndeterminate
    {
        get => GetValue(IsIndeterminateProperty);
        set => SetValue(IsIndeterminateProperty, value);
    }

    /// <summary>Gets or sets the brush of the wave and the stop dot; the accent bar colour when unset.</summary>
    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the brush of the flat track; the strong glass fill when unset.</summary>
    public IBrush? Track
    {
        get => GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        double width = Bounds.Width;
        if (width <= 0)
        {
            return;
        }

        IBrush fill = Fill ?? Resource("Blocker.Accent.Bar") ?? FallbackFill;
        IBrush track = Track ?? Resource("Blocker.Glass.FillStrong") ?? FallbackTrack;
        double centre = WavyMath.Height / 2;
        if (IsIndeterminate)
        {
            DrawIndeterminate(context, width, centre, fill, track);
            return;
        }

        WavyMath.Layout layout = WavyMath.Compute(width, WavyMath.Fraction(Value, Maximum));
        if (layout.HasTrack)
        {
            DrawTrack(context, track, layout.TrackStart, layout.TrackEnd, centre);
        }

        if (layout.HasWave)
        {
            DrawWave(context, fill, layout.WaveStart, layout.WaveEnd, centre, _phase);
        }

        if (layout.ShowDot)
        {
            context.DrawEllipse(fill, null, new Point(width - (WavyMath.DotSize / 2), centre), WavyMath.DotSize / 2, WavyMath.DotSize / 2);
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, WavyMath.Height);

    private static void DrawTrack(DrawingContext context, IBrush brush, double from, double to, double centre) =>
        context.DrawRectangle(brush, null, new Rect(from, centre - (WavyMath.TrackThickness / 2), to - from, WavyMath.TrackThickness));

    private static void DrawWave(DrawingContext context, IBrush brush, double from, double to, double centre, double phase)
    {
        IReadOnlyList<Point> points = WavyMath.WavePoints(from, to, centre, phase);
        StreamGeometry wave = new();
        using (StreamGeometryContext geometry = wave.Open())
        {
            geometry.BeginFigure(points[0], false);
            foreach (Point point in points.Skip(1))
            {
                geometry.LineTo(point);
            }

            geometry.EndFigure(false);
        }

        Pen pen = new(brush, WavyMath.StrokeThickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        context.DrawGeometry(null, pen, wave);
    }

    private IBrush? Resource(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out object? value) ? value as IBrush : null;

    private void DrawIndeterminate(DrawingContext context, double width, double centre, IBrush fill, IBrush track)
    {
        DrawTrack(context, track, 0, width, centre);
        (double start, double end) = WavyMath.Segment(width, _travel);
        double cap = WavyMath.StrokeThickness / 2;
        if (end - start > WavyMath.StrokeThickness)
        {
            DrawWave(context, fill, start + cap, end - cap, centre, _phase);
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
            _phase = 0;
            _travel = 0.45;
            InvalidateVisual();
            return;
        }

        _started = TimeProvider.System.GetTimestamp();
        RequestFrame();
    }

    private void RequestFrame()
    {
        if (_frameRequested || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        _frameRequested = true;
        top.RequestAnimationFrame(OnFrame);
    }

    private void OnFrame(TimeSpan timestamp)
    {
        _frameRequested = false;
        if (_drift == Drift.None)
        {
            return;
        }

        TimeSpan elapsed = TimeProvider.System.GetElapsedTime(_started);
        TimeSpan period = IsIndeterminate ? DriftPeriod : ActiveDriftPeriod;
        _phase = WavyMath.Wavelength * (elapsed.TotalMilliseconds % period.TotalMilliseconds / period.TotalMilliseconds);
        if (IsIndeterminate)
        {
            double cycle = elapsed.TotalMilliseconds % TravelPeriod.TotalMilliseconds / TravelPeriod.TotalMilliseconds;
            _travel = 0.5 - (Math.Cos(Math.PI * cycle) / 2);
        }

        if (_gate.CanRun)
        {
            InvalidateVisual();
        }

        RequestFrame();
    }
}
