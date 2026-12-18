using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.Core.Feedback;
using Blocker.UI.Controls.Services;
using Blocker.UI.Services;
using Blocker.UI.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Render.Explore;

/// <summary>
/// One run of the real main window on fake data, with the input a person has (pointer, keyboard, wheel, window size, time) and nothing
/// that leaves the process: the service is <see cref="StubServiceConnection"/>, file pickers answer "cancelled" and the problem report is unavailable.
/// </summary>
internal sealed class ExploreSession : IDisposable
{
    private const int SettleTickMs = 10;
    private const int SettleCapMs = 150;

    private readonly PluginWorld _world;
    private readonly ExploreTrap _trap;

    private ExploreSession(PluginWorld world, StubServiceConnection connection, RenderShell shell, FakeTimeProvider time, ExploreTicker ticker, RecordingSnackbars snackbars, ExploreTrap trap)
    {
        _world = world;
        Connection = connection;
        Shell = shell;
        Time = time;
        Ticker = ticker;
        Snackbars = snackbars;
        _trap = trap;
    }

    public StubServiceConnection Connection { get; }

    public RenderShell Shell { get; }

    public FakeTimeProvider Time { get; }

    public ExploreTicker Ticker { get; }

    public RecordingSnackbars Snackbars { get; }

    public Window Window => Shell.Window;

    public IReadOnlyList<string> Errors => _trap.Errors;

    public void ClearErrors() => _trap.Clear();

    public static async Task<ExploreSession> CreateAsync(string pluginsDirectory)
    {
        ExploreTrap trap = new();
        FakeTimeProvider time = new(ScenarioRunner.Now);
        PluginWorld world = await PluginWorld.CreateAsync(pluginsDirectory, ScenarioRunner.Now, CancellationToken.None);
        StubServiceConnection connection = new(() => world) { Interactive = true };
        ExploreTicker ticker = new();
        RecordingSnackbars snackbars = new(new BlockerSnackbarService(time));
        RenderShell shell = RenderShell.Create(connection, time, ticker, new OfflineRelay(), snackbars);
        Window window = shell.Window;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Position = new PixelPoint(0, 0);
        window.ShowInTaskbar = false;
        window.Width = 1100;
        window.Height = 700;
        window.Show();
        ExploreSession session = new(world, connection, shell, time, ticker, snackbars, trap);
        await shell.RefreshPluginsAsync();
        await session.SettleAsync();
        return session;
    }

    public void Dispose()
    {
        Window.Close();
        _trap.Dispose();
        Shell.Services.Dispose();
    }

    public string CurrentPage() =>
        Window.GetVisualDescendants().OfType<RailItem>().FirstOrDefault(i => i.IsSelected)?.Label ?? "none";

    public DialogHost? OpenDialog() =>
        Window.GetVisualDescendants().OfType<DialogHost>().FirstOrDefault(d => d.IsOpen);

    public Control? DialogCard() => OpenDialog()?.GetVisualChildren().OfType<Border>().LastOrDefault();

    public async Task PumpAsync()
    {
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Input);
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
    }

    /// <summary>Waits, polling with a deadline, until entrance and exit animations stopped moving the tree.</summary>
    /// <returns>A task that completes when the window is still or the deadline passed.</returns>
    public async Task SettleAsync(int capMs = SettleCapMs)
    {
        Stopwatch clock = Stopwatch.StartNew();
        int previous = Signature();
        int stable = 0;
        while (clock.ElapsedMilliseconds < capMs && stable < 2)
        {
            await Task.Delay(SettleTickMs);
            await PumpAsync();
            int current = Signature();
            stable = current == previous ? stable + 1 : 0;
            previous = current;
        }

    }

    /// <summary>Lets real time pass while the dispatcher keeps running, so every entrance animation, including its stagger delays, has landed.</summary>
    /// <param name="milliseconds">How long.</param>
    /// <returns>A task that completes after that time.</returns>
    public async Task WaitAsync(int milliseconds)
    {
        Stopwatch clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < milliseconds)
        {
            await Task.Delay(SettleTickMs);
            await PumpAsync();
        }
    }

    public async Task ClickAsync(Point point, MouseButton button = MouseButton.Left)
    {
        Window.MouseDown(point, button);
        await PumpAsync();
        Window.MouseUp(point, button);
        await PumpAsync();
    }

    public async Task DragAsync(Point from, Point to)
    {
        Window.MouseMove(from);
        await PumpAsync();
        Window.MouseDown(from, MouseButton.Left);
        await PumpAsync();
        const int Steps = 6;
        for (int i = 1; i <= Steps; i++)
        {
            Window.MouseMove(new Point(from.X + ((to.X - from.X) * i / Steps), from.Y + ((to.Y - from.Y) * i / Steps)), RawInputModifiers.LeftMouseButton);
            await PumpAsync();
        }

        Window.MouseUp(to, MouseButton.Left);
        await PumpAsync();
    }

    public async Task HoverAsync(Point point)
    {
        Window.MouseMove(point);
        await PumpAsync();
    }

    public async Task WheelAsync(Point point, int notches)
    {
        Window.MouseMove(point);
        await PumpAsync();
        Window.MouseWheel(point, new Vector(0, notches));
        await PumpAsync();
    }

    public List<string> Hazards { get; } = [];

    /// <summary>Walks from the focused element up the way the app's own shortcut code does and reports a loop, which would freeze the app on the key.</summary>
    /// <returns>A description of the loop, or <see langword="null"/> when the chain ends.</returns>
    public string? FocusChainLoop()
    {
        StyledElement? focused = TopLevel.GetTopLevel(Window)?.FocusManager?.GetFocusedElement() as StyledElement;
        if (focused is TextBox or NumericUpDown or AutoCompleteBox or ComboBox { IsEditable: true })
        {
            return null;
        }

        HashSet<StyledElement> seen = [];
        string path = string.Empty;
        for (StyledElement? element = focused; element is not null; element = (element as Visual)?.GetVisualParent() as StyledElement ?? element.Parent)
        {
            path += element.GetType().Name + " > ";
            bool isRow = Blocker.UI.Controls.KeyShortcuts.GetIsScope(element) || (element is Control control && ItemsControl.ItemsControlFromItemContainer(control) is not null);
            if ((element is Button button && Blocker.UI.Controls.KeyShortcuts.GetIsDeleteButton(button)) || isRow)
            {
                return null;
            }

            if (!seen.Add(element))
            {
                return $"the parent chain of the focused element never ends: {path}";
            }
        }

        return null;
    }

    public async Task KeyAsync(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        if (key == PhysicalKey.Delete && modifiers == RawInputModifiers.None && FocusChainLoop() is { } loop)
        {
            Hazards.Add(loop);
            return;
        }

        Window.KeyPressQwerty(key, modifiers);
        await PumpAsync();
        Window.KeyReleaseQwerty(key, modifiers);
        await PumpAsync();
    }

    public async Task TypeAsync(string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        Window.KeyTextInput(text);
        await PumpAsync();
    }

    public async Task ResizeAsync(double width, double height)
    {
        Window.Width = width;
        Window.Height = height;
        await PumpAsync();
    }

    /// <summary>Lets time pass for the app and the stubbed service: clocks, snackbar lifetimes, session countdown and ticker.</summary>
    /// <param name="elapsed">How long.</param>
    /// <returns>A task that completes when the UI processed it.</returns>
    public async Task PassTimeAsync(TimeSpan elapsed)
    {
        Time.Advance(elapsed);
        Connection.AdvanceSession(elapsed);
        Ticker.Raise();
        await PumpAsync();
    }

    public async Task SaveScreenshotAsync(string path)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Render);
        Window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        using WriteableBitmap frame = Window.CaptureRenderedFrame() ?? throw new InvalidOperationException("The window produced no frame.");
        frame.Save(path, PngBitmapEncoderOptions.Default);
    }

    /// <summary>Collects garbage so that exceptions of tasks nobody awaited surface as unobserved now rather than at some later step.</summary>
    public static void FlushUnobserved()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    private int Signature()
    {
        HashCode hash = default;
        int count = 0;
        foreach (Visual visual in Window.GetVisualDescendants())
        {
            count++;
            if (visual.Opacity != 1 || visual.RenderTransform is not null)
            {
                hash.Add(Math.Round(visual.Opacity, 2));
                if (visual.RenderTransform?.Value is { } matrix)
                {
                    hash.Add(Math.Round(matrix.M31 * 2));
                    hash.Add(Math.Round(matrix.M32 * 2));
                    hash.Add(Math.Round(matrix.M11, 2));
                    hash.Add(Math.Round(matrix.M22, 2));
                }
            }
        }

        hash.Add(count);
        return hash.ToHashCode();
    }
}

/// <summary>Fires the ticker the dashboard counts down on, on demand.</summary>
internal sealed class ExploreTicker : IUiTicker
{
    public event EventHandler? Tick;

    public void Raise() => Tick?.Invoke(this, EventArgs.Empty);
}

/// <summary>Remembers every snackbar the app showed, then passes it on to the real one.</summary>
internal sealed class RecordingSnackbars : ISnackbarService
{
    private readonly ISnackbarService _inner;

    public RecordingSnackbars(ISnackbarService inner) => _inner = inner;

    public List<(string Title, string Message, NotificationSeverity Severity)> Shown { get; } = [];

    public void SetPresenter(SnackbarHost presenter) => _inner.SetPresenter(presenter);

    public void Show(string title, string message, NotificationSeverity severity = NotificationSeverity.Info, TimeSpan? timeout = null)
    {
        Shown.Add((title, message, severity));
        _inner.Show(title, message, severity, timeout);
    }
}

/// <summary>The problem report never leaves the process: reporting is unavailable, so the report window never opens.</summary>
internal sealed class OfflineRelay : IIssueRelay
{
    public bool IsConfigured => false;

    public Task<IssueRelayResult> SubmitAsync(ProblemReport report, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("The explorer never sends a report.");
}

/// <summary>Collects exceptions nobody handled: the dispatcher's and the task scheduler's.</summary>
internal sealed class ExploreTrap : IDisposable
{
    private readonly List<string> _errors = [];

    public ExploreTrap()
    {
        Dispatcher.UIThread.UnhandledException += OnDispatcher;
        TaskScheduler.UnobservedTaskException += OnTask;
    }

    public IReadOnlyList<string> Errors => _errors;

    public void Clear() => _errors.Clear();

    public void Dispose()
    {
        Dispatcher.UIThread.UnhandledException -= OnDispatcher;
        TaskScheduler.UnobservedTaskException -= OnTask;
    }

    private void OnDispatcher(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        _errors.Add("Unhandled UI exception: " + Format(e.Exception));
    }

    private void OnTask(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        if (e.Exception.ToString().Contains("Blocker.", StringComparison.Ordinal))
        {
            _errors.Add("Unobserved task exception: " + Format(e.Exception));
        }
    }

    private static string Format(Exception exception)
    {
        Exception root = exception is AggregateException { InnerException: { } inner } ? inner : exception;
        string where = (root.StackTrace ?? string.Empty).Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Contains("Blocker.", StringComparison.Ordinal)) ?? "no Blocker frame";
        return $"{root.GetType().Name}: {root.Message} | {where}";
    }
}
