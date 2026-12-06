using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Blocker.UI.Controls;

namespace Blocker.UI.Behaviors;

/// <summary>
/// Turns the mouse wheel into a short glide: every notch moves the target of the vertical offset and the offset eases towards it over
/// <see cref="Motion.Normal"/>, so quick notches accumulate instead of jumping. It only takes over for pixel-scrolled viewers that can move in the
/// wheel direction and only while Windows allows motion; everything else, including a wheel the scroller cannot use, is left to
/// <see cref="WheelPassThrough"/> and WPF. The frame loop runs only while a glide is in flight.
/// </summary>
internal static class SmoothScroll
{
    // A glide that finds the offset moved by something else (scrollbar drag, ScrollToTop, resize) gives way.
    private const double ExternalMoveTolerance = 1;

    private static readonly List<Glide> Gliding = [];

    /// <summary>Registers the class handler once for the process.</summary>
    public static void Register() =>
        EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.MouseWheelEvent, new MouseWheelEventHandler(OnMouseWheel));

    private static bool CanGlide(ScrollViewer viewer) =>
        Motion.Enabled
        && !viewer.CanContentScroll
        && viewer.VerticalScrollBarVisibility != ScrollBarVisibility.Disabled
        && viewer.ScrollableHeight > 0
        && SystemParameters.WheelScrollLines > 0
        && Keyboard.Modifiers == ModifierKeys.None;

    private static void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || sender is not ScrollViewer viewer || !CanGlide(viewer) || !WheelPassThrough.CanConsume(viewer.VerticalOffset, viewer.ScrollableHeight, e.Delta))
        {
            return;
        }

        Glide glide = Gliding.Find(g => g.Viewer == viewer) ?? Begin(viewer);
        glide.Push(SmoothScrollMath.Distance(e.Delta, SystemParameters.WheelScrollLines));
        e.Handled = true;
    }

    private static Glide Begin(ScrollViewer viewer)
    {
        Glide glide = new(viewer);
        viewer.Unloaded += OnUnloaded;
        Gliding.Add(glide);
        if (Gliding.Count == 1)
        {
            CompositionTarget.Rendering += OnRendering;
        }

        return glide;
    }

    private static void End(Glide glide)
    {
        glide.Viewer.Unloaded -= OnUnloaded;
        Gliding.Remove(glide);
        if (Gliding.Count == 0)
        {
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (Gliding.Find(g => g.Viewer == sender) is { } glide)
        {
            End(glide);
        }
    }

    private static void OnRendering(object? sender, EventArgs e)
    {
        foreach (Glide glide in Gliding.ToArray())
        {
            if (!glide.Step())
            {
                End(glide);
            }
        }
    }

    private sealed class Glide(ScrollViewer viewer)
    {
        private double _from = viewer.VerticalOffset;
        private double _target = viewer.VerticalOffset;
        private double _applied = viewer.VerticalOffset;
        private long _startedAt = Stopwatch.GetTimestamp();

        public ScrollViewer Viewer { get; } = viewer;

        public void Push(double distance)
        {
            _from = _applied;
            _target = SmoothScrollMath.Retarget(_target, distance, Viewer.ScrollableHeight);
            _startedAt = Stopwatch.GetTimestamp();
        }

        public bool Step()
        {
            if (Math.Abs(Viewer.VerticalOffset - _applied) > ExternalMoveTolerance)
            {
                return false;
            }

            TimeSpan elapsed = Stopwatch.GetElapsedTime(_startedAt);
            _applied = SmoothScrollMath.Offset(_from, _target, elapsed, Motion.Normal);
            Viewer.ScrollToVerticalOffset(_applied);
            return !SmoothScrollMath.IsFinished(elapsed, Motion.Normal);
        }
    }
}
