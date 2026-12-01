using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Blocker.UsageProbe;

/// <summary>Puts a process's window in front and generates real input, as a person using the app would.</summary>
internal static partial class ForegroundWindow
{
    private const int MouseMove = 0x0001;
    private const byte VkMenu = 0x12;
    private const int KeyUp = 0x0002;
    private const int ShowRestore = 9;

    public static bool WaitForWindow(Process process, TimeSpan timeout)
    {
        for (Stopwatch elapsed = Stopwatch.StartNew(); elapsed.Elapsed < timeout && !process.HasExited; Thread.Sleep(250))
        {
            process.Refresh();
            if (process.MainWindowHandle != 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Brings the window of <paramref name="process"/> to the front when it is not; returns whether it is in front afterwards.</summary>
    public static bool Bring(Process process)
    {
        process.Refresh();
        if (process.HasExited || process.MainWindowHandle == 0)
        {
            return false;
        }

        if (IsInFront(process))
        {
            return true;
        }

        keybd_event(VkMenu, 0, 0, 0);
        keybd_event(VkMenu, 0, KeyUp, 0);
        _ = ShowWindow(process.MainWindowHandle, ShowRestore);
        _ = SetForegroundWindow(process.MainWindowHandle);
        Thread.Sleep(300);
        return IsInFront(process);
    }

    public static void GenerateInput()
    {
        mouse_event(MouseMove, 1, 0, 0, 0);
        mouse_event(MouseMove, -1, 0, 0, 0);
    }

    public static string DescribeForeground()
    {
        _ = GetWindowThreadProcessId(GetForegroundWindow(), out uint processId);
        try
        {
            using Process foreground = Process.GetProcessById((int)processId);
            return $"{foreground.ProcessName}({processId})";
        }
        catch (ArgumentException)
        {
            return $"gone({processId})";
        }
    }

    private static bool IsInFront(Process process)
    {
        _ = GetWindowThreadProcessId(GetForegroundWindow(), out uint processId);
        return processId == process.Id;
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint window, int command);

    [LibraryImport("user32.dll")]
    private static partial void keybd_event(byte key, byte scan, int flags, nint extraInfo);

    [LibraryImport("user32.dll")]
    private static partial void mouse_event(int flags, int x, int y, int data, nint extraInfo);
}
