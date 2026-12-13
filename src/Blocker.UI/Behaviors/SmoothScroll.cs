using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
using Blocker.UI.Controls;

namespace Blocker.UI.Behaviors;

/// <summary>
/// Turns the mouse wheel into a short glide: every notch moves the target of the vertical offset and the offset eases towards it over
/// <see cref="Motion.Normal"/>, so quick notches accumulate instead of jumping. It only takes over for scrollers that just moved on a
/// wheel turn and only while Windows allows motion; a wheel the scroller cannot use is left to Avalonia's scroll chaining. A turn is
/// recognised after the scroller applied it: the jump is undone and replaced by the glide within the same dispatch, so no frame shows it.
/// The frame loop runs only while a glide is in flight.
/// </summary>
internal static partial class SmoothScroll
{
    // A glide that finds the offset moved by something else (scrollbar drag, ScrollToTop, resize) gives way.
    private const double ExternalMoveTolerance = 1;
    private const int NotchDelta = 120;
    private const int DefaultWheelLines = 3;
    private const uint GetWheelScrollLines = 0x0068;
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(8);

    private static readonly List<Glide> Gliding = [];
    private static DispatcherTimer? _timer;
    private static (ScrollViewer Viewer, Vector Before)? _lastMove;
    private static bool _applying;

    /// <summary>Registers the class handlers once for the process.</summary>
    public static void Register()
    {
        ScrollViewer.OffsetProperty.Changed.AddClassHandler<ScrollViewer>(OnOffsetChanged);
        InputElement.PointerWheelChangedEvent.AddClassHandler<ScrollViewer>(OnPointerWheel, handledEventsToo: true);
    }

    private static int WheelLines =>
        OperatingSystem.IsWindows() && SystemParametersInfo(GetWheelScrollLines, 0, out int lines, 0) != 0 ? lines : DefaultWheelLines;

    private static bool CanGlide(ScrollViewer viewer, KeyModifiers modifiers) =>
        Motion.Enabled
        && modifiers == KeyModifiers.None
        && viewer.VerticalScrollBarVisibility != ScrollBarVisibility.Disabled
        && viewer.ScrollBarMaximum.Y > 0
        && WheelLines > 0;

    private static void OnOffsetChanged(ScrollViewer viewer, AvaloniaPropertyChangedEventArgs e)
    {
        if (_applying || e.OldValue is not Vector before)
        {
            return;
        }

        _lastMove = (viewer, before);
        Dispatcher.UIThread.Post(static () => _lastMove = null, DispatcherPriority.Send);
    }

    private static void OnPointerWheel(ScrollViewer viewer, PointerWheelEventArgs e)
    {
        if (_lastMove is not { } move || move.Viewer != viewer || !CanGlide(viewer, e.KeyModifiers))
        {
            return;
        }

        _lastMove = null;
        int delta = (int)Math.Round(e.Delta.Y * NotchDelta);
        if (delta == 0)
        {
            return;
        }

        Glide glide = Gliding.Find(g => g.Viewer == viewer) ?? Begin(viewer, move.Before.Y);
        Move(viewer, glide.Applied);
        glide.Push(SmoothScrollMath.Distance(delta, WheelLines));
    }

    private static void Move(ScrollViewer viewer, double verticalOffset)
    {
        _applying = true;
        try
        {
            viewer.Offset = new Vector(viewer.Offset.X, verticalOffset);
        }
        finally
        {
            _applying = false;
        }
    }

    private static Glide Begin(ScrollViewer viewer, double offset)
    {
        Glide glide = new(viewer, offset);
        viewer.DetachedFromVisualTree += OnDetached;
        Gliding.Add(glide);
        if (Gliding.Count == 1)
        {
            _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = FrameInterval };
            _timer.Tick += OnFrame;
            _timer.Start();
        }

        return glide;
    }

    private static void End(Glide glide)
    {
        glide.Viewer.DetachedFromVisualTree -= OnDetached;
        _ = Gliding.Remove(glide);
        if (Gliding.Count == 0 && _timer is not null)
        {
            _timer.Stop();
            _timer.Tick -= OnFrame;
            _timer = null;
        }
    }

    private static void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (Gliding.Find(g => g.Viewer == sender) is { } glide)
        {
            End(glide);
        }
    }

    private static void OnFrame(object? sender, EventArgs e)
    {
        foreach (Glide glide in Gliding.ToArray())
        {
            if (!glide.Step())
            {
                End(glide);
            }
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SystemParametersInfo(uint action, uint parameter, out int value, uint flags);

    private sealed class Glide(ScrollViewer viewer, double offset)
    {
        private double _from = offset;
        private double _target = offset;
        private long _startedAt = Stopwatch.GetTimestamp();

        public ScrollViewer Viewer { get; } = viewer;

        public double Applied { get; private set; } = offset;

        public void Push(double distance)
        {
            _from = Applied;
            _target = SmoothScrollMath.Retarget(_target, distance, Viewer.ScrollBarMaximum.Y);
            _startedAt = Stopwatch.GetTimestamp();
        }

        public bool Step()
        {
            if (Math.Abs(Viewer.Offset.Y - Applied) > ExternalMoveTolerance)
            {
                return false;
            }

            TimeSpan elapsed = Stopwatch.GetElapsedTime(_startedAt);
            Applied = SmoothScrollMath.Offset(_from, _target, elapsed, Motion.Normal);
            Move(Viewer, Applied);
            return !SmoothScrollMath.IsFinished(elapsed, Motion.Normal);
        }
    }
}
