using Blocker.Contracts;
using Blocker.Core.Ipc;

namespace Blocker.Core.ServiceHost;

// The update methods. Every caller with the user role may ask: the service downloads, verifies and starts the installer itself, and what it
// installs is only ever the newest official release.
internal sealed partial class ServiceIpcHandlers
{
    private ValueTask<UpdateStatusDto> GetUpdateStatusAsync(IpcRequestContext context, EmptyDto request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(deps.Updates.Status);

    private ValueTask<UpdateStatusDto> CheckForUpdatesAsync(IpcRequestContext context, EmptyDto request, CancellationToken cancellationToken) =>
        deps.Updates.CheckAsync(cancellationToken);

    private ValueTask<OperationResponse> InstallUpdateAsync(IpcRequestContext context, EmptyDto request, CancellationToken cancellationToken)
    {
        RequireNoSession();
        return deps.Updates.InstallAsync(cancellationToken);
    }
}
