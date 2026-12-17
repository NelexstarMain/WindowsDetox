using System.Net.Http;
using Blocker.Core.Feedback;
using Blocker.Core.ServiceHost;
using Blocker.UI.Controls.Services;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Blocker.UI;

/// <summary>Registers the shell shared by every platform head (ADR 0007).</summary>
internal static class ShellServices
{
    /// <summary>Registers the shell for a platform head without an engine: system clock, Avalonia dispatcher, empty configuration and the
    /// <see cref="PreviewServiceConnection"/> (ADR 0009).</summary>
    /// <param name="services">The head's service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddPreviewShell(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IUiDispatcher, AvaloniaUiDispatcher>();
        services.AddSingleton<IServiceConnection, PreviewServiceConnection>();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        return services.AddShell();
    }

    private static string ConfiguredRelayUrl(IServiceProvider services) =>
        services.GetRequiredService<IConfiguration>()[IssueRelayDefaults.ConfigurationKey] is { Length: > 0 } configured
            ? configured
            : IssueRelayDefaults.Url;

    /// <summary>Registers the pages, view models and window-mode services of the shell. The head adds <see cref="IServiceConnection"/>,
    /// <see cref="IUiDispatcher"/> and <see cref="TimeProvider"/>.</summary>
    /// <param name="services">The head's service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddShell(this IServiceCollection services)
    {
        services.AddSingleton<IUiTicker, DispatcherUiTicker>();
        services.AddSingleton<INavigator, Navigator>();
        services.AddSingleton<IFileDialogs, FileDialogs>();

        services.AddSingleton<IDialogService>(_ => new BlockerDialogService());
        services.AddSingleton<ISnackbarService>(sp => new BlockerSnackbarService(sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IAppDialogs, AppDialogs>();
        services.AddSingleton<DiPageProvider>();

        services.AddSingleton<IIssueRelay>(sp => new IssueRelayClient(new HttpClient(), ConfiguredRelayUrl(sp), IssueRelayDefaults.Timeout));
        services.AddSingleton<IWindowCapture, WindowCapture>();
        services.AddSingleton(_ => ReportEnvironment.Detect());
        services.AddSingleton<IDiagnosticLogSource>(_ => new DiagnosticLogCollector(
            new System.IO.Abstractions.FileSystem(),
            BlockerPaths.ForCurrentInstallation().LogsDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.UserName));
        services.AddSingleton<ReportProblemViewModel>();
        services.AddSingleton<IReportProblemWindow, ReportProblemWindowHost>();

        services.AddSingleton<AllowlistViewModel>();
        services.AddSingleton<IAllowlistSelection>(sp => sp.GetRequiredService<AllowlistViewModel>());
        services.AddSingleton<IWidgetLayoutStore>(_ => new WidgetLayoutStore(WidgetLayoutStore.DefaultPath));
        services.AddSingleton<WidgetBoardViewModel>();
        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<AppSetsViewModel>();
        services.AddSingleton<SetupViewModel>();
        services.AddSingleton<AppLimitsViewModel>();
        services.AddSingleton<PluginsViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<UpdatesViewModel>();
        services.AddSingleton<ShellViewModel>();

        services.AddSingleton<DashboardPage>();
        services.AddSingleton<SetupPage>();
        services.AddSingleton<AppLimitsPage>();
        services.AddSingleton<PluginsPage>();
        services.AddSingleton<SettingsPage>();
        services.AddSingleton<PluginPage>();
        services.AddSingleton<ShellView>();
        services.AddSingleton<MainWindow>();
        return services;
    }
}
