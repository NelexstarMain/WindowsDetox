namespace Blocker.UI.Behaviors;

/// <summary>
/// The rule of when a scroller takes a wheel turn itself. The shell nests several scrollers (the page scroller, the plugin page
/// scroller, cards with their own list or editor scroller) and often only the outermost has a scrollable extent. Avalonia scrollers
/// hand a wheel turn they cannot use to the next ancestor (scroll chaining), so only the decision is kept here.
/// </summary>
internal static class WheelPassThrough
{
    // Layout rounding leaves fractions of a pixel of extent that no wheel notch can use.
    private const double Tolerance = 0.5;

    /// <summary>Decides whether a scroller can move in the wheel direction.</summary>
    /// <param name="offset">Current vertical offset.</param>
    /// <param name="scrollableExtent">Largest vertical offset (extent minus viewport).</param>
    /// <param name="delta">Wheel delta; positive scrolls up, negative scrolls down.</param>
    /// <returns><see langword="true"/> when the scroller would move; <see langword="false"/> when it has no extent or is at the limit.</returns>
    internal static bool CanConsume(double offset, double scrollableExtent, int delta) =>
        delta > 0 ? offset > Tolerance : delta < 0 && offset < scrollableExtent - Tolerance;
}
