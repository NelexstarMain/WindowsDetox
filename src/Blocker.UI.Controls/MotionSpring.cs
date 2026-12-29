namespace Blocker.UI.Controls;

/// <summary>
/// A physical spring for <see cref="Motion.Follow"/>. Unlike a timed curve it keeps the speed of whatever it interrupts, so a movement
/// can change its goal halfway without a jolt.
/// </summary>
/// <param name="Response">Seconds of one swing if nothing damped it; smaller is quicker.</param>
/// <param name="Damping">One settles without overshoot, less lets it swing past the goal.</param>
public readonly record struct MotionSpring(double Response, double Damping)
{
    /// <summary>Direct manipulation and small controls: quick, almost no overshoot.</summary>
    public static readonly MotionSpring Snappy = new(0.26, 0.86);

    /// <summary>Panes and indicators that travel: soft, a hint of overshoot.</summary>
    public static readonly MotionSpring Fluid = new(0.4, 0.8);

    /// <summary>Something that floats on the lake: bobs once before it rests.</summary>
    public static readonly MotionSpring Water = new(0.52, 0.62);

    /// <summary>Position and speed relative to the goal after <paramref name="time"/>.</summary>
    /// <param name="offset">Distance from the goal at the start.</param>
    /// <param name="velocity">Speed at the start, in units per second.</param>
    /// <param name="time">Seconds since the start.</param>
    /// <returns>The distance from the goal and the speed.</returns>
    public (double Offset, double Velocity) At(double offset, double velocity, double time)
    {
        double omega = Math.Tau / Response;
        double damping = Math.Clamp(Damping, 0.05, 1);
        double decay = Math.Exp(-damping * omega * time);
        if (damping >= 1)
        {
            double push = velocity + (omega * offset);
            return (decay * (offset + (push * time)), decay * (velocity - (omega * push * time)));
        }

        double damped = omega * Math.Sqrt(1 - (damping * damping));
        double swing = (velocity + (damping * omega * offset)) / damped;
        double cos = Math.Cos(damped * time);
        double sin = Math.Sin(damped * time);
        double position = decay * ((offset * cos) + (swing * sin));
        double speed = (decay * damped * ((swing * cos) - (offset * sin))) - (damping * omega * position);
        return (position, speed);
    }

    /// <summary>Seconds until the swing stays smaller than <paramref name="tolerance"/>.</summary>
    /// <param name="offset">Distance from the goal at the start.</param>
    /// <param name="velocity">Speed at the start.</param>
    /// <param name="tolerance">Largest offset that no longer shows.</param>
    /// <returns>The time to rest.</returns>
    public double RestTime(double offset, double velocity, double tolerance)
    {
        double omega = Math.Tau / Response;
        double reach = Math.Abs(offset) + (Math.Abs(velocity) / omega);
        return reach <= tolerance ? 0 : Math.Log(reach * 2 / tolerance) / (Math.Clamp(Damping, 0.05, 1) * omega);
    }
}
