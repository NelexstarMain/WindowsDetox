using Blocker.Contracts;
using Blocker.Core.Ipc;
using Blocker.UI.Agent;
using Blocker.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Blocker.UI;

/// <summary>Builds the generic host for the window mode and for <c>--agent</c> mode.</summary>
internal static class AppHost
{
    /// <summary>Creates the host. Nothing starts until <see cref="IHost.StartAsync"/>.</summary>
    /// <param name="options">Command-line options.</param>
    /// <returns>The host.</returns>
    public static IHost Build(StartupOptions options)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        IServiceCollection services = builder.Services;

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IUiDispatcher, AvaloniaUiDispatcher>();
        services.AddSingleton(sp => new IpcClient(IpcPipeNames.Service, sp.GetRequiredService<ILogger<IpcClient>>()));
        services.AddSingleton<ServiceConnection>();
        services.AddSingleton<IServiceConnection>(sp => sp.GetRequiredService<ServiceConnection>());
        services.AddHostedService(sp => sp.GetRequiredService<ServiceConnection>());

        if (options.IsAgent)
        {
            AddAgent(services);
        }
        else
        {
            services.AddShell();
        }

        return builder.Build();
    }

    private static void AddAgent(IServiceCollection services)
    {
        services.AddSingleton<IToastPresenter, ToastPresenter>();
        services.AddSingleton<IMainWindowLauncher, MainWindowLauncher>();
        services.AddSingleton<TrayService>();
        services.AddHostedService(sp => sp.GetRequiredService<TrayService>());
        services.AddSingleton<AgentService>();
        services.AddSingleton<IConnectionInitializer>(sp => sp.GetRequiredService<AgentService>());
        services.AddHostedService(sp => sp.GetRequiredService<AgentService>());
    }
}
