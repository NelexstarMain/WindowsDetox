using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Blocker.UI.Controls;
using Blocker.UI.Views;

namespace Blocker.UI;

/// <summary>
/// Application entry. Hosts the generic host for the whole process lifetime. In window mode it shows <see cref="MainWindow"/>;
/// with <c>--agent</c> there is no window and the agent service drives everything.
/// </summary>
internal sealed class App : Application
{
    private static readonly TimeSpan HostStopTimeout = TimeSpan.FromSeconds(5);

    private IHost? _host;
    private Mutex? _agentLock;

    /// <inheritdoc />
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Exit += (_, _) => Stop();
            _ = StartAsync(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private async Task StartAsync(IClassicDesktopStyleApplicationLifetime desktop)
    {
        Motion.Apply(Resources);
        KeyShortcuts.Register();
        Behaviors.SmoothScroll.Register();
        StartupOptions options = StartupOptions.Parse(desktop.Args ?? []);

        if (options.IsAgent)
        {
            _agentLock = new Mutex(initiallyOwned: true, @"Local\WindowsDetox.Agent", out bool createdNew);
            if (!createdNew)
            {
                desktop.Shutdown();
                return;
            }
        }

        _host = AppHost.Build(options);
        await _host.StartAsync();

        if (!options.IsAgent)
        {
            EnsureAgentRunning();
            MainWindow window = _host.Services.GetRequiredService<MainWindow>();
            window.Closed += (_, _) => desktop.Shutdown();
            window.Activated += (_, _) => Motion.Apply(Resources);
            desktop.MainWindow = window;
            window.Show();
        }
    }

    /// <summary>Starts this executable with <c>--agent</c> when no agent runs in this session (for example right after installation).</summary>
    private static void EnsureAgentRunning()
    {
        if (Mutex.TryOpenExisting(@"Local\WindowsDetox.Agent", out Mutex? existing))
        {
            existing.Dispose();
            return;
        }

        if (Environment.ProcessPath is { } self)
        {
            using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(self, "--agent") { UseShellExecute = false });
        }
    }

    private void Stop()
    {
        if (_host is not null)
        {
            IHost host = _host;
            _ = Task.Run(() => host.StopAsync()).Wait(HostStopTimeout);
            host.Dispose();
        }

        _agentLock?.Dispose();
    }
}
