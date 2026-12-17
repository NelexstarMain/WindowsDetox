using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Blocker.UI.Controls;
using Blocker.UI.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Blocker.UI;

/// <summary>The application of a platform head off Windows (ADR 0007): the shell over the <see cref="Services.PreviewServiceConnection"/>
/// until the platform's engine exists.</summary>
internal sealed class HeadApp : Application
{
    private ServiceProvider? _services;

    /// <inheritdoc />
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        Motion.Apply(Resources);
        KeyShortcuts.Register();
        Behaviors.SmoothScroll.Register();
        _services = new ServiceCollection().AddLogging().AddPreviewShell().BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            MainWindow window = _services.GetRequiredService<MainWindow>();
            window.Title = "WindowsDetox (preview)";
            desktop.MainWindow = window;
            desktop.Exit += (_, _) => _services.Dispose();
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
        {
            singleView.MainView = _services.GetRequiredService<MainWindow>().DetachContent();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
