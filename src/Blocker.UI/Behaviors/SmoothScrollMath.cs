using Blocker.UI.Controls;

namespace Blocker.UI.Behaviors;

/// <summary>The arithmetic of <see cref="SmoothScroll"/>: how far a wheel notch moves and where a glide is after some time.</summary>
internal static class SmoothScrollMath
{
    private const double LineHeight = 16;
    private const int NotchDelta = 120;

    /// <summary>Gets how far a wheel turn scrolls, in the same distance Windows scrolls without smoothing.</summary>
    /// <param name="delta">Wheel delta; positive scrolls up, negative scrolls down.</param>
    /// <param name="wheelLines">Lines per notch from the system settings.</param>
    /// <returns>The signed distance in DIPs; positive moves the offset down.</returns>
    internal static double Distance(int delta, int wheelLines) => -(double)delta / NotchDelta * wheelLines * LineHeight;

    /// <summary>Adds a wheel turn to where the glide is heading, so quick notches accumulate.</summary>
    /// <param name="target">Offset the glide is heading to.</param>
    /// <param name="distance">The distance of the new turn.</param>
    /// <param name="scrollableExtent">Largest offset.</param>
    /// <returns>The new target, never outside the scrollable range.</returns>
    internal static double Retarget(double target, double distance, double scrollableExtent) => Math.Clamp(target + distance, 0, Math.Max(scrollableExtent, 0));

    /// <summary>Gets the offset of a glide.</summary>
    /// <param name="from">Offset the glide started from.</param>
    /// <param name="target">Offset it is heading to.</param>
    /// <param name="elapsed">Time since the glide started.</param>
    /// <param name="duration">Length of the glide; zero lands at once.</param>
    /// <returns>The eased offset.</returns>
    internal static double Offset(double from, double target, TimeSpan elapsed, TimeSpan duration) =>
        duration <= TimeSpan.Zero || elapsed >= duration ? target : from + ((target - from) * Motion.EaseOut(elapsed / duration));

    /// <summary>Gets whether a glide has run its course.</summary>
    /// <param name="elapsed">Time since the glide started.</param>
    /// <param name="duration">Length of the glide.</param>
    /// <returns><see langword="true"/> once <paramref name="elapsed"/> has reached <paramref name="duration"/>.</returns>
    internal static bool IsFinished(TimeSpan elapsed, TimeSpan duration) => elapsed >= duration;
}
