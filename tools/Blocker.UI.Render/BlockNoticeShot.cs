using Avalonia;
using Avalonia.Controls;
using Blocker.Contracts;
using Blocker.Sdk.Session;
using Blocker.Stub;
using Blocker.UI.Sdk;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Render;

/// <summary>The real block notice window of the stub over a fake service, shown at the top-left corner of the screen.</summary>
internal static class BlockNoticeShot
{
    public const string Target = "stub:blockNotice";

    public static Window Create()
    {
        Application.Current!.Resources["ExeIcon"] = new ExecutableIconConverter();
        Application.Current.Resources["HasText"] = new HasTextToVisibilityConverter();
        var viewModel = new BlockScreenViewModel(
            new FakeStubService(),
            new StubArguments(@"C:\Program Files\JetBrains\PyCharm\bin\pycharm64.exe", "AppScheduledBlock", "render"),
            new FakeStubTicker(),
            new FakeTimeProvider(ScenarioRunner.Now));
        _ = viewModel.InitializeCommand.ExecuteAsync(null);
        return new BlockWindow(viewModel) { Position = new PixelPoint(0, 0) };
    }

    private sealed class FakeStubTicker : IStubTicker
    {
        public event EventHandler? Tick
        {
            add { }
            remove { }
        }
    }

    private sealed class FakeStubService : IStubService
    {
        private static readonly SessionStatusDto Status = new(SessionPhase.Active, Guid.NewGuid(), 4320, null, 2, 2, 600);

        public event EventHandler<SessionSnapshot>? SessionChanged
        {
            add { }
            remove { }
        }

        public ValueTask<BlockInfoResponse> GetBlockInfoAsync(string blockId, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new BlockInfoResponse("pycharm64.exe", Status));

        public ValueTask<EmergencyPassResponse> UseEmergencyPassAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<GetContributionsResponse> GetContributionsAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(new GetContributionsResponse(UiSlot.BlockScreen, []));

        public ValueTask SendActionAsync(string pluginId, string contributionId, UiAction action, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
