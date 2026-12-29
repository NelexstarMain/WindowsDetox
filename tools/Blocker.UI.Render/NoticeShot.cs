using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.Media;
using Blocker.UI.Controls;
using Blocker.UI.Controls.Notices;
using Blocker.UI.Controls.Services;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Render;

/// <summary>
/// One notice alone in a small window: <c>notice:info|success|warning|error|countdown|milestone|long|title|moons</c>. It lies in the bottom
/// right corner of a landscape as large as the main window; <c>:dark</c> shows it over a dark desktop instead, <c>:2x</c> renders at double
/// scale. Its lifetime follows the filmed time and closing it plays its departure.
/// </summary>
internal sealed class NoticeShot
{
    private const string Prefix = "notice:";

    private readonly FakeTimeProvider _time = new(ScenarioRunner.Now);
    private readonly NoticeCard? _card;
    private readonly bool _double;
    private TimeSpan _filmed = MotionFrames.Now;

    private NoticeShot(Scenario shot)
    {
        string[] parts = shot.Target[Prefix.Length..].Split(':');
        _double = parts.Contains("2x");
        Panel root = new() { ClipToBounds = true };
        if (!parts.Contains("dark"))
        {
            root.Children.Add(new GlassLandscape { Width = 1280, Height = 832, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom });
        }

        if (parts[0] == "moons")
        {
            root.Children.Add(Moons());
        }
        else
        {
            _card = new NoticeCard(Describe(parts[0]), _time) { Margin = new Thickness(40), VerticalAlignment = VerticalAlignment.Top };
            _card.Finished += (_, _) => _ = _card.LeaveAsync();
            root.Children.Add(_card);
        }

        Window = new Window
        {
            Width = shot.Size is { Length: 2 } ? shot.Size[0] : 460,
            Height = shot.Size is { Length: 2 } ? shot.Size[1] : 200,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Position = new PixelPoint(0, 0),
            ShowInTaskbar = false,
            WindowDecorations = WindowDecorations.None,
            Background = new SolidColorBrush(Color.FromRgb(0x17, 0x1A, 0x1E)),
            Content = root,
        };
    }

    public Window Window { get; }

    public static bool TryParse(Scenario shot, out NoticeShot notice)
    {
        bool matches = shot.Target.StartsWith(Prefix, StringComparison.Ordinal);
        notice = matches ? new NoticeShot(shot) : null!;
        return matches;
    }

    public void Arrive()
    {
        if (_double)
        {
            Window.SetRenderScaling(2);
        }

        _ = _card?.ArriveAsync();
    }

    public void LetLifetimePass()
    {
        TimeSpan now = MotionFrames.Now;
        _time.Advance(now - _filmed);
        _filmed = now;
    }

    private static Notice Describe(string variant)
    {
        TimeSpan lifetime = TimeSpan.FromSeconds(6);
        return variant switch
        {
            "info" => new Notice("Pass already running", "An emergency pass is already active.", NotificationSeverity.Info, lifetime),
            "success" => new Notice("Set saved", "Deep work", NotificationSeverity.Success, lifetime),
            "warning" => new Notice("Emergency pass started", "Blocking is paused. Pause ends automatically.", NotificationSeverity.Warning, lifetime),
            "error" => new Notice("Could not save the setting", "The service did not answer in time. Try again in a moment.", NotificationSeverity.Error, lifetime),
            "countdown" => new Notice("Pass ends soon", "Blocking resumes in a minute.", NotificationSeverity.Warning, TimeSpan.FromSeconds(60)) { ShowsCountdown = true, IsMilestone = true },
            "milestone" => new Notice("Session ended", "Everything is unlocked again.", NotificationSeverity.Success, lifetime) { IsMilestone = true },
            "title" => new Notice("Allowlist saved", string.Empty, NotificationSeverity.Info, lifetime),
            "long" => new Notice(
                "Session started with reduced protection",
                "The browser extension did not answer, so web pages are only filtered by address. Restart the browser to turn full protection on again, or keep going: apps on your list stay blocked until the session ends.",
                NotificationSeverity.Warning,
                lifetime),
            _ => throw new InvalidOperationException($"Unknown notice '{variant}'."),
        };
    }

    private static Border Moons()
    {
        StackPanel rows = new() { Spacing = 10 };
        foreach (NotificationSeverity severity in Enum.GetValues<NotificationSeverity>())
        {
            StackPanel row = new() { Orientation = Orientation.Horizontal, Spacing = 10 };
            foreach (double phase in new[] { 1, 0.85, 0.65, 0.5, 0.3, 0.12, 0 })
            {
                row.Children.Add(new MoonPhase { Severity = severity, Phase = phase });
            }

            rows.Children.Add(row);
        }

        Border pane = new() { Padding = new Thickness(14), Margin = new Thickness(20), CornerRadius = new CornerRadius(16), Child = rows };
        Glass.SetMaterial(pane, GlassMaterial.Paper);
        return pane;
    }
}
