using System.Diagnostics;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Forms;
using Blocker.HumanTest.Core;

namespace Blocker.HumanTest;

internal sealed partial class UiaDesktop(string appPath, string outputDirectory) : IDesktop, IDisposable
{
    private const int MouseLeftDown = 0x0002;
    private const int MouseLeftUp = 0x0004;
    private static readonly TimeSpan LaunchTimeout = TimeSpan.FromSeconds(45);

    private Process? _process;

    public void Launch()
    {
        _process = Process.Start(new ProcessStartInfo(appPath) { UseShellExecute = true })
            ?? throw new InvalidOperationException($"{appPath} did not start");
        Stopwatch elapsed = Stopwatch.StartNew();
        while (Windows().Count == 0)
        {
            if (elapsed.Elapsed > LaunchTimeout || _process.HasExited)
            {
                throw new InvalidOperationException($"no window from {Path.GetFileName(appPath)} within {LaunchTimeout.TotalSeconds} s");
            }

            Thread.Sleep(250);
        }

        FitOnScreen(Windows().MaxBy(w => w.Current.BoundingRectangle.Width * w.Current.BoundingRectangle.Height)!);
    }

    public bool TryClick(string name)
    {
        AutomationElement? element = FindAll(name).FirstOrDefault(e => e.Current.Name == name && IsShown(e));
        if (element is null)
        {
            return false;
        }

        System.Windows.Rect bounds = element.Current.BoundingRectangle;
        System.Windows.Point center = new(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));
        if (!Screen.PrimaryScreen!.Bounds.Contains((int)center.X, (int)center.Y) || !Windows().Any(w => w.Current.BoundingRectangle.Contains(center)))
        {
            return TryInvoke(element);
        }

        BringToFront(element);
        SetCursorPos((int)center.X, (int)center.Y);
        mouse_event(MouseLeftDown, 0, 0, 0, IntPtr.Zero);
        mouse_event(MouseLeftUp, 0, 0, 0, IntPtr.Zero);
        Thread.Sleep(300);
        return true;
    }

    public bool TryType(string field, string text)
    {
        AutomationElement? box = Windows()
            .SelectMany(w => w.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit)).Cast<AutomationElement>())
            .FirstOrDefault(e => e.Current.Name == field || e.Current.HelpText == field || e.Current.AutomationId == field);
        if (box is null)
        {
            return false;
        }

        BringToFront(box);
        box.SetFocus();
        SendKeys.SendWait("^a");
        SendKeys.SendWait(EscapeForSendKeys(text));
        Thread.Sleep(200);
        return true;
    }

    public void PressKey(string key)
    {
        SendKeys.SendWait(key.ToUpperInvariant() switch
        {
            "ENTER" => "{ENTER}",
            "ESCAPE" or "ESC" => "{ESC}",
            "TAB" => "{TAB}",
            "SPACE" => " ",
            "BACKSPACE" => "{BACKSPACE}",
            "DELETE" => "{DELETE}",
            "UP" or "DOWN" or "LEFT" or "RIGHT" or "HOME" or "END" or "F1" or "F5" => $"{{{key.ToUpperInvariant()}}}",
            _ => key,
        });
        Thread.Sleep(300);
    }

    public bool HasText(string text) =>
        FindAll(text).Any(e => IsShown(e) && e.Current.Name.Contains(text, StringComparison.Ordinal));

    public void Screenshot(string name)
    {
        AutomationElement window = Windows().FirstOrDefault() ?? throw new InvalidOperationException("no app window to capture");
        System.Windows.Rect bounds = window.Current.BoundingRectangle;
        using Bitmap image = new((int)bounds.Width, (int)bounds.Height);
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.CopyFromScreen((int)bounds.X, (int)bounds.Y, 0, 0, image.Size);
        }

        Directory.CreateDirectory(outputDirectory);
        image.Save(Path.Combine(outputDirectory, $"{name}.png"), ImageFormat.Png);
    }

    public string Describe()
    {
        List<AutomationElement> windows = Windows();
        IEnumerable<string> frames = windows.Select(w => $"\"{w.Current.Name}\" {w.Current.BoundingRectangle}");
        IEnumerable<string> names = windows
            .SelectMany(w => w.FindAll(TreeScope.Descendants, Condition.TrueCondition).Cast<AutomationElement>())
            .Where(e => IsShown(e) && !string.IsNullOrWhiteSpace(e.Current.Name))
            .Select(e => e.Current.Name.Trim())
            .Distinct(StringComparer.Ordinal)
            .Take(60);
        return $"windows: {string.Join("; ", frames)} | screen: {Screen.PrimaryScreen!.Bounds} | on screen: {string.Join(", ", names)}";
    }

    public void Dispose()
    {
        if (_process is { HasExited: false })
        {
            _process.Kill(entireProcessTree: true);
        }

        _process?.Dispose();
    }

    private List<AutomationElement> Windows()
    {
        if (_process is null)
        {
            return [];
        }

        int[] processIds = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(appPath)).Select(p => p.Id).Append(_process.Id).ToArray();
        return AutomationElement.RootElement.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>()
            .Where(w => processIds.Contains(w.Current.ProcessId))
            .ToList();
    }

    private IEnumerable<AutomationElement> FindAll(string text) =>
        Windows().SelectMany(w => w.FindAll(TreeScope.Subtree, Condition.TrueCondition).Cast<AutomationElement>())
            .Where(e => e.Current.Name.Contains(text, StringComparison.Ordinal));

    private static bool IsShown(AutomationElement element) => element.Current.BoundingRectangle is { IsEmpty: false, Width: > 0 };

    private static void FitOnScreen(AutomationElement window)
    {
        Rectangle area = Screen.PrimaryScreen!.WorkingArea;
        MoveWindow(window.Current.NativeWindowHandle, area.X, area.Y, Math.Min(1000, area.Width), Math.Min(660, area.Height), repaint: true);
        Thread.Sleep(1000);
    }

    private static bool TryInvoke(AutomationElement element)
    {
        if (element.TryGetCurrentPattern(InvokePattern.Pattern, out object invoke))
        {
            ((InvokePattern)invoke).Invoke();
            return true;
        }

        if (element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out object selection))
        {
            ((SelectionItemPattern)selection).Select();
            return true;
        }

        if (element.TryGetCurrentPattern(TogglePattern.Pattern, out object toggle))
        {
            ((TogglePattern)toggle).Toggle();
            return true;
        }

        return false;
    }

    private static void BringToFront(AutomationElement element)
    {
        AutomationElement? window = element;
        while (window is not null && window.Current.ControlType != ControlType.Window)
        {
            window = TreeWalker.ControlViewWalker.GetParent(window);
        }

        if (window is not null && window.Current.NativeWindowHandle != 0)
        {
            SetForegroundWindow(window.Current.NativeWindowHandle);
        }
    }

    private static string EscapeForSendKeys(string text) =>
        string.Concat(text.Select(c => "+^%~(){}[]".Contains(c, StringComparison.Ordinal) ? $"{{{c}}}" : c.ToString()));

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetCursorPos(int x, int y);

    [LibraryImport("user32.dll")]
    private static partial void mouse_event(int flags, int x, int y, int data, IntPtr extraInfo);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool MoveWindow(nint window, int x, int y, int width, int height, [MarshalAs(UnmanagedType.Bool)] bool repaint);
}
