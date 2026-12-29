using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Blocker.UI.Controls;

namespace Blocker.UI.Agent;

/// <summary>
/// The transparent always-on-top window that holds every toast. It has a fixed size, so nothing jumps while the deck fans out, and never
/// takes the focus. Windows gives a transparent window all clicks inside its rectangle, so it lets them through while the pointer is not
/// over the deck.
/// </summary>
internal sealed partial class ToastWindow : Window
{
    /// <summary>Title of the block notice window, which another process opens in the same corner.</summary>
    public const string BlockNoticeTitle = "Blocked by WindowsDetox";

    private const int ExtendedStyle = -20;
    private const nint Transparent = 0x20;
    private const nint Layered = 0x80000;
    private const nint NoActivate = 0x8000000;

    private readonly double _fullHeight;
    private double _lift;

    /// <summary>Creates the window.</summary>
    public ToastWindow()
    {
        InitializeComponent();
        _fullHeight = Height;
    }

    /// <summary>Puts the window into the bottom-right corner of the primary work area; call again when that may have changed.</summary>
    public void PlaceBottomRight()
    {
        if (Screens.Primary is not { } screen)
        {
            return;
        }

        (PixelPoint position, double height) = Place(screen.WorkingArea, screen.Scaling, Width, _fullHeight);
        if (Height != height)
        {
            Height = height;
        }

        if (Position != position)
        {
            Position = position;
        }
    }

    /// <summary>Keeps the deck above the block notice while that is on screen, so neither covers the other.</summary>
    /// <param name="animated">Whether the deck glides there; it starts there when the window opens.</param>
    public void ClearBlockNotice(bool animated)
    {
        if (OperatingSystem.IsWindows())
        {
            nint notice = FindWindow(null, BlockNoticeTitle);
            Rect32 bounds = default;
            bool shown = notice != 0 && IsWindowVisible(notice) && GetWindowRect(notice, out bounds) && Screens.Primary is not null;
            MakeRoom(shown ? (bounds.Bottom - bounds.Top) / Screens.Primary!.Scaling : 0, animated);
        }
    }

    /// <summary>Lifts the deck above something of that height in the corner; zero puts it back.</summary>
    /// <param name="height">Height in device-independent pixels.</param>
    /// <param name="animated">Whether the deck glides.</param>
    public void MakeRoom(double height, bool animated)
    {
        double lift = height > 0 ? Deck.Margin.Bottom - height : 0;
        if (lift == _lift)
        {
            return;
        }

        _lift = lift;
        var shift = (TranslateTransform)Deck.RenderTransform!;
        if (animated)
        {
            _ = Motion.Follow(shift, TranslateTransform.YProperty, lift, MotionSpring.Fluid);
        }
        else
        {
            shift.Y = lift;
        }
    }

    /// <summary>Lets clicks reach the windows behind unless the pointer is over the deck.</summary>
    public void PassClicksThrough()
    {
        if (!OperatingSystem.IsWindows() || TryGetPlatformHandle() is not { HandleDescriptor: "HWND" } handle || !GetCursorPos(out Point32 cursor))
        {
            return;
        }

        bool overDeck = new PixelRect(Deck.PointToScreen(default), Deck.PointToScreen(new Avalonia.Point(Deck.Bounds.Width, Deck.Bounds.Height)))
            .Contains(new PixelPoint(cursor.X, cursor.Y));
        nint style = GetWindowLongPtr(handle.Handle, ExtendedStyle);
        nint wanted = (style | Layered | NoActivate) & ~Transparent;
        if (!overDeck)
        {
            wanted |= Transparent;
        }

        if (wanted != style)
        {
            _ = SetWindowLongPtr(handle.Handle, ExtendedStyle, wanted);
        }
    }

    /// <summary>Where the window goes: flush with the bottom-right corner of the work area and no taller than it.</summary>
    /// <param name="workArea">Work area in physical pixels.</param>
    /// <param name="scaling">Physical pixels per device-independent pixel.</param>
    /// <param name="width">Window width in device-independent pixels.</param>
    /// <param name="height">Wanted height in device-independent pixels.</param>
    /// <returns>Position in physical pixels and height in device-independent pixels.</returns>
    public static (PixelPoint Position, double Height) Place(PixelRect workArea, double scaling, double width, double height)
    {
        double fitted = Math.Min(height, workArea.Height / scaling);
        PixelSize size = PixelSize.FromSize(new Size(width, fitted), scaling);
        return (new PixelPoint(workArea.Right - size.Width, workArea.Bottom - size.Height), fitted);
    }

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial nint GetWindowLongPtr(nint window, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static partial nint SetWindowLongPtr(nint window, int index, nint value);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindow(string? className, string title);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out Rect32 bounds);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Point32 point);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
