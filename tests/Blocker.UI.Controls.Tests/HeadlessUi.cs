using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Blocker.UI.Controls.Tests;

public sealed class TestApp : Application
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Light;
        Styles.Add(new StyleInclude(new Uri("avares://Blocker.UI.Controls"))
        {
            Source = new Uri("avares://Blocker.UI.Controls/Themes/Blocker.axaml"),
        });
    }
}

internal static class HeadlessUi
{
    private static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(TestApp));

    public static Task RunAsync(Action action) =>
        Session.Dispatch(action, TestContext.Current.CancellationToken);

    public static Task<T> RunAsync<T>(Func<T> func) =>
        Session.Dispatch(func, TestContext.Current.CancellationToken);

    public static Task<T> RunAsync<T>(Func<Task<T>> func) =>
        Session.Dispatch(func, TestContext.Current.CancellationToken);

    public static Task RunAsync(Func<Task> action) =>
        RunAsync(async () =>
        {
            await action();
            return true;
        });

    public static void Layout(Control view, double width = 600, double height = 400)
    {
        if (TopLevel.GetTopLevel(view) is null)
        {
            new Window { Width = width, Height = height, Content = view }.Show();
        }

        Dispatcher.UIThread.RunJobs();
        view.UpdateLayout();
    }
}
