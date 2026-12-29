using Avalonia;
using Avalonia.Controls;
using Blocker.UI.Controls;

namespace Blocker.UI.Behaviors;

/// <summary>
/// One scroller on its way to where the wheel has sent it. It moves on the shared frame clock with a spring that does not swing back, keeps
/// its speed when another notch arrives, never leaves the scrollable range and gives way when something else moves the offset.
/// </summary>
internal sealed class ScrollGlide : AvaloniaObject
{
    private static readonly StyledProperty<double> PositionProperty = AvaloniaProperty.Register<ScrollGlide, double>("Position");

    private static readonly MotionSpring Spring = new(0.24, 1);

    // A glide that finds the offset moved by something else (scrollbar drag, ScrollToTop, resize) gives way.
    private const double ExternalMoveTolerance = 1;

    private readonly ScrollViewer _viewer;
    private readonly Action<double> _move;
    private readonly Action _ended;
    private double _target;
    private bool _done;

    public ScrollGlide(ScrollViewer viewer, double offset, Action<double> move, Action ended)
    {
        SetValue(PositionProperty, offset);
        _viewer = viewer;
        _move = move;
        _ended = ended;
        _target = offset;
        Applied = offset;
    }

    public double Applied { get; private set; }

    public void Push(double distance)
    {
        _target = SmoothScrollMath.Retarget(_target, distance, _viewer.ScrollBarMaximum.Y);
        _ = Motion.Follow(this, PositionProperty, _target, Spring);

        // A notch against the end of the range has nowhere to go and would otherwise never report back.
        if (!_done && GetValue(PositionProperty) == _target)
        {
            Stop();
            _ended();
        }
    }

    public void Stop()
    {
        _done = true;
        Motion.Stop(this, PositionProperty);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != PositionProperty || _move is null || _done)
        {
            return;
        }

        if (Math.Abs(_viewer.Offset.Y - Applied) > ExternalMoveTolerance)
        {
            Stop();
            _ended();
            return;
        }

        double position = GetValue(PositionProperty);
        Applied = Math.Clamp(position, 0, Math.Max(_viewer.ScrollBarMaximum.Y, 0));
        _move(Applied);
        if (position == _target)
        {
            Stop();
            _ended();
        }
    }
}
