using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Blocker.Contracts;
using Blocker.Sdk.Session;
using Blocker.Stub;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Render;

/// <summary>
/// The real block notice window of the stub over a fake service. The target <c>stub:blockNotice</c> takes options, for example
/// <c>stub:blockNotice:icon,light,x150</c>: <c>icon</c> gives the app an icon, <c>long</c> a very long name,
/// <c>unreachable</c> a service that does not answer, <c>light</c> and <c>dark</c>
/// put a desktop behind the transparent window, <c>x150</c> and <c>x2</c> render at 150 % and 200 % scale.
/// </summary>
/// <param name="Window">The window, not shown yet.</param>
/// <param name="Pass">Lets the time of the notice pass, as its ticker would.</param>
internal sealed record BlockNoticeShot(Window Window, Action<TimeSpan> Pass)
{
    public const string Target = "stub:blockNotice";

    public static BlockNoticeShot Create(string target)
    {
        HashSet<string> options = [.. target[Target.Length..].TrimStart(':').Split(',', StringSplitOptions.RemoveEmptyEntries)];
        Application.Current!.Resources["ExeIcon"] = new FuncValueConverter<string?, IImage?>(_ => options.Contains("icon") ? AppIcon() : null);
        Application.Current.Resources["HasText"] = new HasTextToVisibilityConverter();
        var time = new FakeTimeProvider(ScenarioRunner.Now);
        var ticker = new FakeStubTicker();
        string file = options.Contains("long") ? "Extraordinarily Long Application Name Community Edition 2026.exe" : "pycharm64.exe";
        var viewModel = new BlockScreenViewModel(
            new FakeStubService(options.Contains("unreachable")),
            new StubArguments($@"C:\Program Files\JetBrains\PyCharm\bin\{file}", "AppScheduledBlock", "render"),
            ticker,
            time);
        _ = viewModel.InitializeCommand.ExecuteAsync(null);
        var window = new BlockWindow(viewModel) { Position = new PixelPoint(0, 0) };
        if (options.Contains("light") || options.Contains("dark"))
        {
            window.Background = new SolidColorBrush(options.Contains("light") ? Color.FromRgb(0xF6, 0xF7, 0xF8) : Color.FromRgb(0x17, 0x1A, 0x1D));
        }

        window.SetRenderScaling(options.Contains("x2") ? 2 : options.Contains("x150") ? 1.5 : 1);

        return new BlockNoticeShot(window, passed =>
        {
            time.Advance(passed);
            ticker.Raise();
        });
    }

    private static Bitmap AppIcon()
    {
        using var stream = new MemoryStream(Convert.FromBase64String(AppIcons.Png('P', 0x2E9E6B)));
        return new Bitmap(stream);
    }

    private sealed class FakeStubTicker : IStubTicker
    {
        public event EventHandler? Tick;

        public void Raise() => Tick?.Invoke(this, EventArgs.Empty);
    }

    private sealed class FakeStubService(bool unreachable) : IStubService
    {
        private static readonly SessionStatusDto Status = new(SessionPhase.Active, Guid.NewGuid(), 4320, null, 2, 2, 600);

        public event EventHandler<SessionSnapshot>? SessionChanged
        {
            add { }
            remove { }
        }

        public ValueTask<BlockInfoResponse> GetBlockInfoAsync(string blockId, CancellationToken cancellationToken) =>
            unreachable
                ? ValueTask.FromException<BlockInfoResponse>(new TimeoutException())
                : ValueTask.FromResult(new BlockInfoResponse("pycharm64.exe", Status));

        public ValueTask<EmergencyPassResponse> UseEmergencyPassAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(new EmergencyPassResponse(EmergencyPassOutcome.Started, new SessionStatusDto(SessionPhase.EmergencyPass, Status.SessionId, 4320, 300, 1, 2, 600)));
    }
}
