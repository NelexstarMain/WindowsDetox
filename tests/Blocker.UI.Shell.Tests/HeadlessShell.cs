using Avalonia;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;

namespace Blocker.UI.Shell.Tests;

public sealed class ShellTestApp : Application
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<ShellTestApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new StyleInclude(new Uri("avares://Blocker.UI.Controls")) { Source = new Uri("avares://Blocker.UI.Controls/Themes/Blocker.axaml") });
        Styles.Add(new StyleInclude(new Uri("avares://Blocker.UI.Shell")) { Source = new Uri("avares://Blocker.UI.Shell/Resources/Shared.axaml") });
    }
}

internal static class HeadlessShell
{
    private static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(ShellTestApp));

    public static Task<T> RunAsync<T>(Func<Task<T>> func) => Session.Dispatch(func, TestContext.Current.CancellationToken);
}
