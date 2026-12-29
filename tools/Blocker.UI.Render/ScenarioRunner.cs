using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Blocker.Core.Feedback;
using Blocker.UI.Agent;
using Blocker.UI.Controls;
using Blocker.UI.Controls.Notices;
using Blocker.UI.Controls.Services;
using Blocker.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Render;

/// <summary>Builds the shell once and renders every scenario in the same process.</summary>
internal sealed class ScenarioRunner
{
    private const string SkeletonTarget = "skeleton:";

    /// <summary>The frozen "now" of every render: Monday 23 November 2026, 10:30, UTC being the local time zone.</summary>
    public static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 30, 0, TimeSpan.Zero);

    private readonly RunOptions _options;
    private PluginWorld? _world;
    private LayoutAudit? _audit;
    private IDisposable? _held;
    private StubServiceConnection? _connection;
    private NoticeDeck? _deck;

    public ScenarioRunner(RunOptions options) => _options = options;

    /// <summary>Renders the selected scenarios.</summary>
    /// <param name="log">Receives one line per shot and a summary.</param>
    /// <returns>The number of failed shots.</returns>
    public async Task<int> RunAsync(Action<string> log)
    {
        Stopwatch total = Stopwatch.StartNew();
        ScenarioFile file = ScenarioFile.Load(_options.ScenarioPath);
        Scenario[] shots = [.. file.Shots.Where(s => _options.Only.Count == 0 || _options.Only.Contains(s.Name))];
        foreach (string missing in _options.Only.Where(n => file.Shots.All(s => s.Name != n)))
        {
            log($"unknown shot '{missing}'");
        }

        _ = Directory.CreateDirectory(_options.OutputDirectory);
        _audit = new LayoutAudit(_options.OutputDirectory);
        string pluginsDirectory = Path.Combine(AppContext.BaseDirectory, "plugins");
        var time = new FakeTimeProvider(Now);
        _world = await PluginWorld.CreateAsync(pluginsDirectory, Now, CancellationToken.None);
        var connection = new StubServiceConnection(() => _world!);
        _connection = connection;
        RenderShell shell = RenderShell.Create(connection, time);
        Window window = shell.Window;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Position = new PixelPoint(0, 0);
        window.ShowInTaskbar = false;
        window.Show();
        await Interaction.SettleAsync(window);
        log($"startup {total.ElapsedMilliseconds} ms (shell and plugins ready)");

        int failed = 0;
        foreach (Scenario shot in shots)
        {
            Stopwatch watch = Stopwatch.StartNew();
            Motion.Override = shot.Motion;
            try
            {
                _world = await PluginWorld.CreateAsync(pluginsDirectory, Now, CancellationToken.None);
                connection.SetSession(shot.Session ?? "idle");
                connection.SetUpdate(shot.Update ?? "none");
                connection.ScanDelay = TimeSpan.FromMilliseconds(shot.ScanDelay);
                await shell.RefreshPluginsAsync();
                _held = shot.Filmed ? MotionFrames.Hold() : null;
                if (shot.Target.StartsWith(BlockNoticeShot.Target, StringComparison.Ordinal))
                {
                    await RenderBlockNoticeAsync(shot);
                    log($"{shot.Name,-24} {watch.ElapsedMilliseconds,5} ms");
                    continue;
                }

                if (NoticeShot.TryParse(shot, out NoticeShot notice))
                {
                    await RenderNoticeAsync(shot, notice);
                    log($"{shot.Name,-24} {watch.ElapsedMilliseconds,5} ms");
                    continue;
                }

                if (ReportProblemShot.TryParse(shot.Target, out string reportVariant))
                {
                    await RenderReportProblemAsync(shell, shot, reportVariant);
                    log($"{shot.Name,-24} {watch.ElapsedMilliseconds,5} ms");
                    continue;
                }

                if (shot.Target.StartsWith("dialog:", StringComparison.Ordinal))
                {
                    await RenderDialogAsync(shell, shot, shot.Target["dialog:".Length..]);
                    log($"{shot.Name,-24} {watch.ElapsedMilliseconds,5} ms");
                    continue;
                }

                if (shot.Target.StartsWith("snackbar:", StringComparison.Ordinal))
                {
                    await RenderSnackbarAsync(shell, shot, shot.Target["snackbar:".Length..]);
                    log($"{shot.Name,-24} {watch.ElapsedMilliseconds,5} ms");
                    continue;
                }

                if (shot.Target.StartsWith("toast:", StringComparison.Ordinal))
                {
                    await RenderToastAsync(shot, shot.Target["toast:".Length..]);
                    log($"{shot.Name,-24} {watch.ElapsedMilliseconds,5} ms");
                    continue;
                }

                if (shot.Target.StartsWith(SkeletonTarget, StringComparison.Ordinal))
                {
                    await RenderSkeletonAsync(shot, shot.Target[SkeletonTarget.Length..]);
                    log($"{shot.Name,-24} {watch.ElapsedMilliseconds,5} ms");
                    continue;
                }

                if (shot.Target.StartsWith(ControlShot.Prefix, StringComparison.Ordinal))
                {
                    await RenderControlAsync(shot, shot.Target[ControlShot.Prefix.Length..]);
                    log($"{shot.Name,-24} {watch.ElapsedMilliseconds,5} ms");
                    continue;
                }

                if (shot.Target == ComponentSheet.Target)
                {
                    await RenderComponentSheetAsync(shot);
                    log($"{shot.Name,-24} {watch.ElapsedMilliseconds,5} ms");
                    continue;
                }

                if (ForestGallery.TryParse(shot.Target, out int galleryTurns, out double galleryHeight, out int galleryColumns, out string[] galleryIds))
                {
                    await RenderForestGalleryAsync(shot, galleryTurns, galleryHeight, galleryColumns, galleryIds);
                    log($"{shot.Name,-24} {watch.ElapsedMilliseconds,5} ms");
                    continue;
                }

                if (shot.Target == IconSheet.Target)
                {
                    await RenderIconSheetAsync(shot);
                    log($"{shot.Name,-24} {watch.ElapsedMilliseconds,5} ms");
                    continue;
                }

                SizeWindow(window, shot.Size);
                await NavigateAsync(shell, shot.Target);
                Func<Task>? frame = shot.Animate ? StartFrames(window, shot.Name) : null;
                await (frame?.Invoke() ?? Task.CompletedTask);
                foreach (ScenarioStep step in shot.Steps ?? [])
                {
                    await ExecuteAsync(window, step, frame);
                    await (frame?.Invoke() ?? Task.CompletedTask);
                }

                await Interaction.SettleAsync(window);
                await SaveSettledAsync(window, shot.Name);
                log($"{shot.Name,-24} {watch.ElapsedMilliseconds,5} ms");
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or InvalidDataException or ArgumentException)
            {
                failed++;
                log($"{shot.Name,-24} FAILED: {ex.Message}");
            }
            finally
            {
                LetTimeRun();
            }
        }

        log($"total {total.ElapsedMilliseconds} ms for {shots.Length - failed} shots ({failed} failed)");
        window.Close();
        return failed;
    }

    private static void SizeWindow(Window window, int[]? size)
    {
        window.Width = size is { Length: 2 } ? size[0] : 1100;
        window.Height = size is { Length: 2 } ? size[1] : 700;
    }

    private async Task RenderControlAsync(Scenario shot, string control)
    {
        Window host = ControlShot.Create(control, shot.Size);
        host.Show();
        await Interaction.SettleAsync(host);
        Func<Task>? frame = shot.Animate ? StartFrames(host, shot.Name) : null;
        await (frame?.Invoke() ?? Task.CompletedTask);
        foreach (ScenarioStep step in shot.Steps ?? [])
        {
            await ExecuteAsync(host, step, frame);
        }

        await SaveSettledAsync(host, shot.Name);
        host.Close();
    }

    // The loading placeholder of the app lists, alone on the canvas colour, so its shimmer can be filmed without a slow scan.
    private async Task RenderSkeletonAsync(Scenario shot, string shape)
    {
        var host = new Window
        {
            Width = shot.Size is { Length: 2 } ? shot.Size[0] : 600,
            Height = shot.Size is { Length: 2 } ? shot.Size[1] : 300,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Position = new PixelPoint(0, 0),
            ShowInTaskbar = false,
            WindowDecorations = WindowDecorations.None,
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x0E, 0x10)),
            Content = new SkeletonPlaceholder { Shape = Enum.Parse<SkeletonShape>(shape, ignoreCase: true), Margin = new Thickness(24) },
        };
        host.Show();
        await Interaction.SettleAsync(host);
        Func<Task>? frame = shot.Animate ? StartFrames(host, shot.Name) : null;
        await (frame?.Invoke() ?? Task.CompletedTask);
        foreach (ScenarioStep step in shot.Steps ?? [])
        {
            await ExecuteAsync(host, step, frame);
        }

        await SaveSettledAsync(host, shot.Name);
        host.Close();
    }

    // The Focus Forest model sheet is not a plugin page: it is drawn in a window of its own so that every model can be reviewed at once.
    private async Task RenderForestGalleryAsync(Scenario shot, int turns, double height, int columns, string[] ids)
    {
        var gallery = new Window
        {
            Width = shot.Size is { Length: 2 } ? shot.Size[0] : 1900,
            Height = shot.Size is { Length: 2 } ? shot.Size[1] : 1800,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Position = new PixelPoint(0, 0),
            ShowInTaskbar = false,
            Background = Brushes.White,
            Content = new Blocker.UI.Controls.Rendering.UiNodeView { Node = ForestGallery.Build(turns, height, columns, ids) },
        };
        gallery.Show();
        await Interaction.SettleAsync(gallery);
        await SaveSettledAsync(gallery, shot.Name);
        gallery.Close();
    }

    private async Task RenderComponentSheetAsync(Scenario shot)
    {
        var sheet = new ComponentSheet(shot.Size is { Length: 2 } ? shot.Size[0] : 1600, shot.Size is { Length: 2 } ? shot.Size[1] : 2500);
        sheet.Window.Show();
        await Interaction.SettleAsync(sheet.Window);
        sheet.Finish();
        await Interaction.SettleAsync(sheet.Window);
        await SaveSettledAsync(sheet.Window, shot.Name);
        sheet.Window.Close();
    }

    private async Task RenderIconSheetAsync(Scenario shot)
    {
        var sheet = new Window
        {
            Width = shot.Size is { Length: 2 } ? shot.Size[0] : 1400,
            Height = shot.Size is { Length: 2 } ? shot.Size[1] : 1000,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Position = new PixelPoint(0, 0),
            ShowInTaskbar = false,
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x0F, 0x0C)),
            Content = IconSheet.Build(),
        };
        sheet.Show();
        await Interaction.SettleAsync(sheet);
        await SaveSettledAsync(sheet, shot.Name);
        sheet.Close();
    }

    private async Task RenderDialogAsync(RenderShell shell, Scenario shot, string variant)
    {
        SizeWindow(shell.Window, shot.Size);
        await NavigateAsync(shell, "main:dashboard");
        using CancellationTokenSource cancel = new();
        IDialogService dialogs = shell.Services.GetRequiredService<IDialogService>();
        IAppDialogs appDialogs = shell.Services.GetRequiredService<IAppDialogs>();
        Task shown = variant switch
        {
            "confirm" => dialogs.ConfirmAsync("End the session early?", "Blocking stops right away and today's streak ends. You can start a new session whenever you are ready.", "End session", "Keep going", cancel.Token),
            "message" => dialogs.ShowMessageAsync("Nothing to restore", "There is no earlier layout saved for this page yet.", "Got it", cancel.Token),
            "breakglass" => appDialogs.ShowBreakGlassCodeAsync("K7QM-2XRD-9TBN-4WPA", cancel.Token),
            "prompt" => appDialogs.PromptBreakGlassCodeAsync(cancel.Token),
            _ => throw new InvalidOperationException($"Unknown dialog '{variant}'."),
        };
        await Interaction.SettleAsync(shell.Window);
        Func<Task>? frame = shot.Animate ? StartFrames(shell.Window, shot.Name) : null;
        await (frame?.Invoke() ?? Task.CompletedTask);
        foreach (ScenarioStep step in shot.Steps ?? [])
        {
            await ExecuteAsync(shell.Window, step, frame);
            await (frame?.Invoke() ?? Task.CompletedTask);
        }

        await Interaction.SettleAsync(shell.Window);
        await SaveSettledAsync(shell.Window, shot.Name);
        cancel.Cancel();
        _ = await Task.WhenAny(shown);
        await Interaction.SettleAsync(shell.Window);
    }

    private async Task RenderSnackbarAsync(RenderShell shell, Scenario shot, string variant)
    {
        SizeWindow(shell.Window, shot.Size);
        await NavigateAsync(shell, "main:dashboard");
        await Interaction.HoverAsync(shell.Window, 1, 1);
        _deck = shell.Window.FindControl<NoticeDeck>("RootSnackbar")!;
        await RenderDeckAsync(shell.Window, shot, variant);
        foreach (NoticeCard card in _deck.Cards)
        {
            card.Dismiss();
        }

        await Interaction.HoverAsync(shell.Window, 1, 1);
        await Task.Delay(Motion.Turn);
        await Interaction.SettleAsync(shell.Window);
    }

    // The desktop toasts, over a plain light or dark backdrop that stands in for whatever is behind the transparent window.
    private async Task RenderToastAsync(Scenario shot, string variant)
    {
        string[] parts = variant.Split(':');
        var toast = new ToastWindow { Position = new PixelPoint(0, 0) };
        toast.Background = new SolidColorBrush(parts is [_, "dark"] ? Color.FromRgb(0x16, 0x1B, 0x22) : Color.FromRgb(0xE9, 0xEC, 0xEF));
        if (shot.Size is { Length: 2 })
        {
            (toast.Width, toast.Height) = (shot.Size[0], shot.Size[1]);
        }

        toast.Show();
        await Interaction.SettleAsync(toast);
        _deck = toast.Deck;
        await RenderDeckAsync(toast, shot, parts[0]);
        toast.Close();
    }

    private async Task RenderDeckAsync(Window window, Scenario shot, string variant)
    {
        Func<Task>? frame = shot.Animate ? StartFrames(window, shot.Name) : null;
        await (frame?.Invoke() ?? Task.CompletedTask);
        foreach (string name in variant switch
        {
            "stack" => ["plugin", "protection", "saved", "error", "session"],
            "mixed" => ["error", "countdown", "saved"],
            "duplicate" => ["saved", "plugin"],
            "single" => ["session"],
            _ => new[] { variant },
        })
        {
            ShowSample(name);
        }

        await Interaction.SettleAsync(window);
        await (frame?.Invoke() ?? Task.CompletedTask);
        foreach (ScenarioStep step in shot.Steps ?? [])
        {
            await ExecuteAsync(window, step, frame);
            await (frame?.Invoke() ?? Task.CompletedTask);
        }

        await Interaction.SettleAsync(window);
        await SaveSettledAsync(window, shot.Name);
    }

    private void ShowSample(string name)
    {
        TimeSpan lifetime = TimeSpan.FromMinutes(1);
        Notice notice = name switch
        {
            "success" => new("Session completed", "Nice work. 25 minutes of focus are on today's streak.", NotificationSeverity.Success, lifetime),
            "error" => new("Could not save the setting", "The Blocker service did not answer in time. Try again in a moment.", NotificationSeverity.Error, lifetime),
            "saved" => new("Saved", "Your allowlist was updated.", NotificationSeverity.Success, lifetime),
            "plugin" => new("Calendar", "Deep work starts in 5 minutes.", NotificationSeverity.Info, lifetime),
            "protection" => new("Protection degraded", "The website filter is restarting.", NotificationSeverity.Warning, lifetime),
            "session" => new("Session ended", "Everything is unblocked again.", NotificationSeverity.Info, lifetime) { IsMilestone = true },
            "countdown" => new("Emergency pass ending", "Save your work.", NotificationSeverity.Warning, TimeSpan.FromSeconds(42)) { ShowsCountdown = true, IsMilestone = true },
            _ => throw new InvalidOperationException($"Unknown notice '{name}'."),
        };
        _ = _deck!.Show(notice, RenderShell.SnackbarClock);
    }

    private async Task RenderReportProblemAsync(RenderShell shell, Scenario shot, string variant)
    {
        Window report = ReportProblemShot.Create(shell.Services.GetRequiredService<IIssueRelay>(), variant);
        report.Show();
        await Interaction.SettleAsync(report);
        await SaveSettledAsync(report, shot.Name);
        report.Close();
    }

    private async Task RenderNoticeAsync(Scenario shot, NoticeShot notice)
    {
        notice.Window.Show();
        await Interaction.SettleAsync(notice.Window);
        notice.Arrive();
        Func<Task>? save = shot.Animate ? StartFrames(notice.Window, shot.Name) : null;
        Func<Task> frame = async () =>
        {
            notice.LetLifetimePass();
            await (save?.Invoke() ?? Task.CompletedTask);
        };
        await frame();
        foreach (ScenarioStep step in shot.Steps ?? [])
        {
            await ExecuteAsync(notice.Window, step, frame);
        }

        await SaveSettledAsync(notice.Window, shot.Name);
        notice.Window.Close();
    }

    // Unless its arrival is filmed, the notice first passes through arrival and announcement, so the steps start from its rest.
    private async Task RenderBlockNoticeAsync(Scenario shot)
    {
        BlockNoticeShot notice = BlockNoticeShot.Create(shot.Target);
        Window window = notice.Window;
        window.Show();
        await Interaction.SettleAsync(window);
        if (!shot.Filmed)
        {
            using IDisposable held = MotionFrames.Hold();
            for (int i = 0; i < 90; i++)
            {
                MotionFrames.Advance(TimeSpan.FromMilliseconds(50));
                notice.Pass(TimeSpan.FromMilliseconds(50));
                await Interaction.SettleAsync(window);
            }
        }

        Func<Task>? save = shot.Animate ? StartFrames(window, shot.Name) : null;
        TimeSpan last = MotionFrames.Now;
        Func<Task> frame = async () =>
        {
            notice.Pass(MotionFrames.Now - last);
            last = MotionFrames.Now;
            await Interaction.SettleAsync(window);
            await (window.IsVisible && save is not null ? save() : Task.CompletedTask);
        };
        await frame();
        foreach (ScenarioStep step in shot.Steps ?? [])
        {
            if (window.IsVisible)
            {
                await ExecuteAsync(window, step, frame);
                await frame();
            }
        }

        if (window.IsVisible)
        {
            await Interaction.SettleAsync(window);
            await SaveSettledAsync(window, shot.Name);
            Motion.Override = false;
            window.Close();
        }
    }

    private async Task NavigateAsync(RenderShell shell, string target)
    {
        string[] parts = target.Split(':', 2);
        INavigator navigator = shell.Navigator;
        if (parts is ["plugin", var name])
        {
            LoadedPlugin plugin = _world!.Plugins.FirstOrDefault(p => p.Id.EndsWith("." + name, StringComparison.OrdinalIgnoreCase) || p.Folder.Equals(name, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"Unknown plugin '{name}'.");
            navigator.GoToPluginPage(plugin.Id);
        }
        else if (parts is ["main", var page] && Enum.TryParse(page, ignoreCase: true, out AppPage appPage))
        {
            navigator.GoTo(appPage);
        }
        else
        {
            throw new InvalidOperationException($"Unknown target '{target}'.");
        }

        await Interaction.SettleAsync(shell.Window);
        Interaction.ResetScroll(shell.Window);
        await Interaction.SettleAsync(shell.Window);
    }

    private Func<Task> StartFrames(Window window, string name)
    {
        string directory = Path.Combine(_options.OutputDirectory, "anim", name);
        Directory.CreateDirectory(directory);
        int index = 0;
        return async () =>
        {
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Render);
            Save(window, Path.Combine(directory, $"{index++:D3}.png"));
        };
    }

    private void LetTimeRun()
    {
        _held?.Dispose();
        _held = null;
    }

    private async Task FilmAsync(int span, int every, Func<Task>? frame)
    {
        _held ??= MotionFrames.Hold();
        for (int passed = 0; passed < span; passed += every)
        {
            for (int part = 0; part < 4; part++)
            {
                MotionFrames.Advance(TimeSpan.FromMilliseconds(every / 4d));
            }

            await (frame?.Invoke() ?? Task.CompletedTask);
        }
    }

    private async Task ExecuteAsync(Window window, ScenarioStep step, Func<Task>? frame)
    {
        if (step.Action?.Split(':') is ["notice", var sample])
        {
            ShowSample(sample);
            await Interaction.SettleAsync(window);
        }
        else if (step.Action?.Split(':') is ["dismiss", var index])
        {
            _deck!.Cards[int.Parse(index, System.Globalization.CultureInfo.InvariantCulture)].Dismiss();
            await Interaction.SettleAsync(window);
        }
        else if (step.Action is not null)
        {
            await Interaction.InvokeActionAsync(window, step);
        }
        else if (step.Click is { Length: 2 } click)
        {
            await Interaction.ClickAsync(window, click[0], click[1], frame);
        }
        else if (step.Drag is [{ Length: 2 } from, { Length: 2 } to])
        {
            await Interaction.DragAsync(window, from, to, frame);
        }
        else if (step.RightDrag is [{ Length: 2 } rightFrom, { Length: 2 } rightTo])
        {
            await Interaction.DragAsync(window, rightFrom, rightTo, frame, rightButton: true);
        }
        else if (step.Move is { Length: 2 } move)
        {
            await Interaction.HoverAsync(window, move[0], move[1]);
        }
        else if (step.Wheel is { Length: 3 } wheel)
        {
            await Interaction.WheelAsync(window, wheel[0], wheel[1], (int)wheel[2]);
        }
        else if (step.Session is { } session)
        {
            _connection!.SetSession(session);
        }
        else if (step.Wait is { } wait)
        {
            await Task.Delay(wait);
            await Interaction.SettleAsync(window);
        }
        else if (step.Record is { } record)
        {
            Stopwatch clock = Stopwatch.StartNew();
            while (frame is not null && clock.ElapsedMilliseconds < record)
            {
                await frame();
            }
        }
        else if (step.Film is { } film)
        {
            await FilmAsync(film, step.Every, frame);
        }
        else
        {
            throw new InvalidOperationException("A step needs one of action, click, drag, rightDrag, move, wheel, session, wait, record or film.");
        }
    }

    // Entrance and state animations run on the real clock, so a still waits until the longest of them (a scene turn) has landed.
    private async Task SaveSettledAsync(Window window, string name)
    {
        LetTimeRun();
        using (MotionFrames.Hold())
        {
            MotionFrames.Advance(TimeSpan.FromSeconds(3));
        }

        await Task.Delay(Motion.Turn + TimeSpan.FromMilliseconds(80));
        await Interaction.SettleAsync(window);
        _audit?.Run(window, name);
        Save(window, Path.Combine(_options.OutputDirectory, name + ".png"));
    }

    private static void Save(Window window, string path)
    {
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("The window produced no frame.");
        frame.Save(path, PngBitmapEncoderOptions.Default);
    }
}
