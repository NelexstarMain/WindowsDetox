using Avalonia;
using Avalonia.Data;
using Avalonia.Media;
using Blocker.UI.Controls;

namespace Blocker.UI.Behaviors;

/// <summary>
/// The two edges of a highlight that travels like a drop of ink: the edge in front moves with a snappy spring and the one behind with a
/// softer one, so it stretches on the way and gathers itself at the goal. A new goal halfway keeps the speed of both edges.
/// </summary>
internal sealed class InkStretch : AvaloniaObject
{
    public static readonly StyledProperty<double> StartProperty = AvaloniaProperty.Register<InkStretch, double>(nameof(Start));

    public static readonly StyledProperty<double> EndProperty = AvaloniaProperty.Register<InkStretch, double>(nameof(End));

    private readonly Action _changed;
    private double _startGoal;
    private double _endGoal;
    private bool _forward;

    public InkStretch(Action changed) => _changed = changed;

    /// <summary>Gets or sets how long the highlight may stretch; the edge behind is pulled along beyond that.</summary>
    public double Longest { get; set; } = double.PositiveInfinity;

    public double Start => _forward ? Math.Max(GetValue(StartProperty), GetValue(EndProperty) - Longest) : GetValue(StartProperty);

    public double End => _forward ? GetValue(EndProperty) : Math.Min(GetValue(EndProperty), GetValue(StartProperty) + Longest);

    public bool IsMoving => GetValue(StartProperty) != _startGoal || GetValue(EndProperty) != _endGoal;

    public bool AimsAt(double start, double end) => Math.Abs(_startGoal - start) <= 0.5 && Math.Abs(_endGoal - end) <= 0.5;

    public void Snap(double start, double end)
    {
        Motion.Stop(this, StartProperty);
        Motion.Stop(this, EndProperty);
        (_startGoal, _endGoal) = (start, end);
        SetValue(StartProperty, start);
        SetValue(EndProperty, end);
        _changed();
    }

    public void Glide(double start, double end)
    {
        bool forward = start + end >= GetValue(StartProperty) + GetValue(EndProperty);

        // Turning round halfway: keep the edges where they show, not where the longest stretch had hidden them.
        (double shownStart, double shownEnd) = (Start, End);
        _forward = forward;
        Pull(StartProperty, shownStart);
        Pull(EndProperty, shownEnd);
        (_startGoal, _endGoal) = (start, end);
        _ = Motion.Follow(this, StartProperty, start, forward ? MotionSpring.Fluid : MotionSpring.Snappy);
        _ = Motion.Follow(this, EndProperty, end, forward ? MotionSpring.Snappy : MotionSpring.Fluid);
    }

    private void Pull(StyledProperty<double> edge, double shown)
    {
        if (Math.Abs(GetValue(edge) - shown) > 0.5)
        {
            Motion.Stop(this, edge);
            SetValue(edge, shown);
        }
    }

    /// <summary>Gets how much of the item from <paramref name="from"/> to <paramref name="to"/> lies under the highlight, from 0 to 1.</summary>
    public double Coverage(double from, double to) => to <= from ? 0 : Math.Clamp((Math.Min(End, to) - Math.Max(Start, from)) / (to - from), 0, 1);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        _changed?.Invoke();
    }
}

/// <summary>Colours that follow an <see cref="InkStretch"/> while it travels; they sit above the styles and vanish once it rests.</summary>
internal sealed class InkTint
{
    private readonly Dictionary<(AvaloniaObject, AvaloniaProperty), IDisposable> _set = [];

    public static IBrush Mix(Color under, Color over, double coverage)
    {
        double t = Math.Clamp((coverage - 0.2) / 0.6, 0, 1);
        byte Blend(byte a, byte b) => (byte)Math.Round(a + ((b - a) * t));
        return new SolidColorBrush(Color.FromArgb(Blend(under.A, over.A), Blend(under.R, over.R), Blend(under.G, over.G), Blend(under.B, over.B)));
    }

    public void Set<T>(AvaloniaObject target, AvaloniaProperty<T> property, T value)
    {
        if (_set.Remove((target, property), out IDisposable? previous))
        {
            previous.Dispose();
        }

        if (target.SetValue(property, value, BindingPriority.Animation) is { } entry)
        {
            _set[(target, property)] = entry;
        }
    }

    public void Clear()
    {
        foreach (IDisposable entry in _set.Values)
        {
            entry.Dispose();
        }

        _set.Clear();
    }
}
