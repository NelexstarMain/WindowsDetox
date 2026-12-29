using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Threading;
using Blocker.UI.Controls;

namespace Blocker.UI.Tests;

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
        Styles.Add(new StyleInclude(new Uri("avares://Blocker.UI"))
        {
            Source = new Uri("avares://Blocker.UI/Resources/Shared.axaml"),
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

    public static void Layout(Control view, double width = 1400, double height = 1000)
    {
        if (TopLevel.GetTopLevel(view) is null)
        {
            new Window { Width = width, Height = height, Content = view }.Show();
        }

        Dispatcher.UIThread.RunJobs();
        view.UpdateLayout();
        using (MotionFrames.Hold())
        {
            MotionFrames.Advance(TimeSpan.FromSeconds(3));
            Dispatcher.UIThread.RunJobs();
            MotionFrames.Advance(TimeSpan.FromSeconds(3));
        }

        view.UpdateLayout();
    }
}
