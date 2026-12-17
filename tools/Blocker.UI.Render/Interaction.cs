using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.UI.Behaviors;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;
using Blocker.UI.ViewModels;
using CommunityToolkit.Mvvm.Input;

namespace Blocker.UI.Render;

/// <summary>Executes scenario steps against the shown window.</summary>
internal static class Interaction
{
    /// <summary>Waits until pending dispatcher work (bindings, layout, async commands that already completed) has run.</summary>
    /// <param name="window">The shown window.</param>
    /// <returns>A task that completes when the UI is idle.</returns>
    public static async Task SettleAsync(Window window)
    {
        for (int i = 0; i < 3; i++)
        {
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    /// <summary>Scrolls every scroller of the window to its top; the navigation host keeps one scroller across pages, so an earlier shot would otherwise leave an offset behind.</summary>
    /// <param name="window">The shown window.</param>
    public static void ResetScroll(Window window)
    {
        foreach (ScrollViewer scroller in window.GetVisualDescendants().OfType<ScrollViewer>())
        {
            scroller.Offset = default;
        }
    }

    /// <summary>Sends a UI action through the command of the <see cref="UiNodeView"/> that shows the element, the path a real click takes.</summary>
    /// <param name="window">The shown window.</param>
    /// <param name="step">The step with the action.</param>
    /// <returns>A task that completes when the command and the refresh after it finished.</returns>
    public static async Task InvokeActionAsync(Window window, ScenarioStep step)
    {
        string id = step.Action!;
        UiAction action = CreateAction(id, step);
        string marker = $"\"{id}\"";
        foreach (UiNodeView view in window.GetVisualDescendants().OfType<UiNodeView>())
        {
            if (view.Node is null || !UiJson.Serialize(view.Node).Contains(marker, StringComparison.Ordinal))
            {
                continue;
            }

            if (UiNodeActions.GetCommand(view) is not { } command || UiNodeActions.GetContribution(view) is not { } contribution)
            {
                throw new InvalidOperationException($"The view showing '{id}' has no command; is the page shown?");
            }

            command.Execute(new ContributionAction(contribution, action));
            if (command is IAsyncRelayCommand { ExecutionTask: { } running })
            {
                await running;
            }

            await SettleAsync(window);
            return;
        }

        throw new InvalidOperationException($"No visible UI node view contains an element with id '{id}'.");
    }

    /// <summary>Injects a real left click at window coordinates.</summary>
    /// <param name="window">The shown window.</param>
    /// <param name="x">X in device-independent pixels from the window's top-left corner.</param>
    /// <param name="y">Y in device-independent pixels from the window's top-left corner.</param>
    /// <param name="frame">Called while the button is held, to capture the pressed state.</param>
    /// <returns>A task that completes when the click was processed.</returns>
    public static async Task ClickAsync(Window window, double x, double y, Func<Task>? frame = null)
    {
        await MoveAsync(window, x, y);
        window.MouseDown(new Point(x, y), MouseButton.Left);
        await PauseAsync(window);
        await (frame?.Invoke() ?? Task.CompletedTask);
        window.MouseUp(new Point(x, y), MouseButton.Left);
        await PauseAsync(window);
        await SettleAsync(window);
    }

    /// <summary>Injects a real press, move and release.</summary>
    /// <param name="window">The shown window.</param>
    /// <param name="from">Start in window coordinates.</param>
    /// <param name="to">End in window coordinates.</param>
    /// <param name="frame">Called after the press and after every intermediate move, to capture the drag as it happens.</param>
    /// <param name="rightButton">Drags with the right button instead of the left one.</param>
    /// <returns>A task that completes when the drag was processed.</returns>
    public static async Task DragAsync(Window window, double[] from, double[] to, Func<Task>? frame = null, bool rightButton = false)
    {
        MouseButton button = rightButton ? MouseButton.Right : MouseButton.Left;
        await MoveAsync(window, from[0], from[1]);
        window.MouseDown(new Point(from[0], from[1]), button);
        await PauseAsync(window);
        await (frame?.Invoke() ?? Task.CompletedTask);
        const int Steps = 8;
        RawInputModifiers held = rightButton ? RawInputModifiers.RightMouseButton : RawInputModifiers.LeftMouseButton;
        for (int i = 1; i <= Steps; i++)
        {
            Point point = new(from[0] + ((to[0] - from[0]) * i / Steps), from[1] + ((to[1] - from[1]) * i / Steps));
            window.MouseMove(point, held);
            await PauseAsync(window);
            await (frame?.Invoke() ?? Task.CompletedTask);
        }

        window.MouseUp(new Point(to[0], to[1]), button);
        await PauseAsync(window);
        await SettleAsync(window);
    }

    /// <summary>Moves the pointer without pressing, so hover states show.</summary>
    /// <param name="window">The shown window.</param>
    /// <param name="x">X in device-independent pixels from the window's top-left corner.</param>
    /// <param name="y">Y in device-independent pixels from the window's top-left corner.</param>
    /// <returns>A task that completes when the move was processed.</returns>
    public static async Task HoverAsync(Window window, double x, double y)
    {
        await MoveAsync(window, x, y);
        await SettleAsync(window);
    }

    /// <summary>Injects a real mouse wheel notch at window coordinates, the path a physical wheel takes.</summary>
    /// <param name="window">The shown window.</param>
    /// <param name="x">X in device-independent pixels from the window's top-left corner.</param>
    /// <param name="y">Y in device-independent pixels from the window's top-left corner.</param>
    /// <param name="delta">Wheel delta; 120 is one notch up (content moves down), -120 one notch down.</param>
    /// <returns>A task that completes when the wheel was processed.</returns>
    public static async Task WheelAsync(Window window, double x, double y, int delta)
    {
        await MoveAsync(window, x, y);
        window.MouseWheel(new Point(x, y), new Vector(0, delta / 120.0));
        await PauseAsync(window);
        await SettleAsync(window);
    }

    private static async Task MoveAsync(Window window, double x, double y)
    {
        window.MouseMove(new Point(x, y));
        await PauseAsync(window);
    }

    private static async Task PauseAsync(Window window)
    {
        await Task.Delay(25);
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Input);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static UiAction CreateAction(string id, ScenarioStep step)
    {
        string kind = step.Kind ?? (step.Args is null ? (step.Value is null ? "click" : "toggle") : "submit");
        return kind switch
        {
            "toggle" => UiAction.Toggle(id, !string.Equals(step.Value, "false", StringComparison.OrdinalIgnoreCase)),
            "submit" => UiAction.Submit(id, (step.Args ?? []).ToDictionary(p => p.Key, p => p.Value.ValueKind == System.Text.Json.JsonValueKind.String ? p.Value.GetString()! : p.Value.GetRawText())),
            _ => step.Args is null
                ? UiAction.Click(id)
                : new UiAction(id, UiActionKind.Click, null, step.Args.ToDictionary(p => p.Key, p => p.Value.GetString() ?? p.Value.GetRawText())),
        };
    }
}
