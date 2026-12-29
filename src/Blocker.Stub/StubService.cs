using Avalonia.Threading;
using Blocker.Contracts;
using Blocker.Core.Ipc;

namespace Blocker.Stub;

/// <summary>The stub's view of the Blocker service.</summary>
internal interface IStubService
{
    /// <summary>Asks what was blocked and how far the block is.</summary>
    /// <param name="blockId">Identifier of the block.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>What was blocked and when the block ends.</returns>
    ValueTask<BlockInfoResponse> GetBlockInfoAsync(string blockId, CancellationToken cancellationToken);
}

/// <summary>A steady tick on the UI thread.</summary>
internal interface IStubTicker
{
    /// <summary>Raised about four times per second.</summary>
    event EventHandler? Tick;
}

/// <summary>Ticker backed by a <see cref="DispatcherTimer"/>; create it on the UI thread.</summary>
internal sealed class DispatcherStubTicker : IStubTicker
{
    private readonly DispatcherTimer _timer;

    /// <summary>Creates and starts the ticker.</summary>
    public DispatcherStubTicker()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => Tick?.Invoke(this, EventArgs.Empty);
        _timer.Start();
    }

    /// <inheritdoc />
    public event EventHandler? Tick;
}

/// <summary><see cref="IStubService"/> over the service pipe. Short-lived: one connection for the life of the window.</summary>
/// <param name="client">Client of the service pipe.</param>
internal sealed class IpcStubService(IpcClient client) : IStubService, IAsyncDisposable
{
    /// <inheritdoc />
    public ValueTask<BlockInfoResponse> GetBlockInfoAsync(string blockId, CancellationToken cancellationToken) =>
        client.InvokeAsync<BlockInfoRequest, BlockInfoResponse>(IpcMethods.StubGetBlockInfo, new BlockInfoRequest(blockId), cancellationToken);

    /// <inheritdoc />
    public ValueTask DisposeAsync() => client.DisposeAsync();
}
