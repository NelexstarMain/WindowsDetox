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
/// Turns the mouse wheel into a short glide: every notch moves the target of the vertical offset and a <see cref="ScrollGlide"/> follows
/// it, so quick notches accumulate and keep their speed instead of jumping. It only takes over for scrollers that just moved on a
/// wheel turn and only while Windows allows motion; a wheel the scroller cannot use is left to Avalonia's scroll chaining. A turn is
/// recognised after the scroller applied it: the jump is undone and replaced by the glide within the same dispatch, so no frame shows it.
/// A glide lives only while it is in flight.
/// </summary>
internal static partial class SmoothScroll
{
    private const int NotchDelta = 120;
    private const int DefaultWheelLines = 3;
    private const uint GetWheelScrollLines = 0x0068;

    private static readonly Dictionary<ScrollViewer, ScrollGlide> Gliding = [];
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

        ScrollGlide glide = Gliding.GetValueOrDefault(viewer) ?? Begin(viewer, move.Before.Y);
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

    private static ScrollGlide Begin(ScrollViewer viewer, double offset)
    {
        ScrollGlide glide = new(viewer, offset, position => Move(viewer, position), () => End(viewer));
        viewer.DetachedFromVisualTree += OnDetached;
        Gliding[viewer] = glide;
        return glide;
    }

    private static void End(ScrollViewer viewer)
    {
        viewer.DetachedFromVisualTree -= OnDetached;
        _ = Gliding.Remove(viewer);
    }

    private static void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is ScrollViewer viewer && Gliding.GetValueOrDefault(viewer) is { } glide)
        {
            glide.Stop();
            End(viewer);
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SystemParametersInfo(uint action, uint parameter, out int value, uint flags);
}
