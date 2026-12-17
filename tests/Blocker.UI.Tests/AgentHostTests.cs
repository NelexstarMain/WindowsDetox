using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Blocker.UI.Tests;

[Trait("Category", "WindowsOnly")]
public sealed class AgentHostTests
{
    private static readonly TimeSpan ResolveDeadline = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task The_agent_host_can_create_all_of_its_hosted_services()
    {
        IHost host = AppHost.Build(new StartupOptions(IsAgent: true));

        Task<int> resolving = Task.Run(() => host.Services.GetServices<IHostedService>().Count());
        Exception? failure = await Record.ExceptionAsync(() => resolving.WaitAsync(ResolveDeadline, TestContext.Current.CancellationToken));

        Assert.True(failure is null, $"creating the agent's hosted services failed within {ResolveDeadline.TotalSeconds} s ({failure?.GetType().Name}), so the agent never connects or reports the foreground window");
        Assert.True(await resolving > 0);
        host.Dispose();
    }
}
