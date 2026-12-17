extern alias StubApp;

using Avalonia;
using Blocker.Contracts;
using Blocker.Sdk.Session;
using StubApp::Blocker.Stub;
using Blocker.UI.Sdk;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class BlockWindowTests
{
    [Fact]
    public async Task Block_notice_window_loads_with_its_glass_shadow()
    {
        var shown = await HeadlessUi.RunAsync(() =>
        {
            Application.Current!.Resources["ExeIcon"] = new ExecutableIconConverter();
            var viewModel = new BlockScreenViewModel(
                new FakeStubService(),
                new StubArguments(@"C:\Apps\game.exe", "AppScheduledBlock", "test"),
                new FakeStubTicker(),
                new FakeTimeProvider());
            var window = new BlockWindow(viewModel);
            window.Show();
            return window.IsVisible;
        });

        Assert.True(shown);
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
        public event EventHandler<SessionSnapshot>? SessionChanged
        {
            add { }
            remove { }
        }

        public ValueTask<BlockInfoResponse> GetBlockInfoAsync(string blockId, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new BlockInfoResponse("game.exe", new SessionStatusDto(SessionPhase.Active, Guid.NewGuid(), 4320, null, 2, 2, 600)));

        public ValueTask<EmergencyPassResponse> UseEmergencyPassAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<GetContributionsResponse> GetContributionsAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(new GetContributionsResponse(UiSlot.BlockScreen, []));

        public ValueTask SendActionAsync(string pluginId, string contributionId, UiAction action, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
