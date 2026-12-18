using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.UI.Controls.Services;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class AppLimitsRealWindowTests
{
    private static readonly AllowlistEntryDto Discord = new("Discord", @"C:\d.exe", "dd", null);
    private static readonly string[] Days = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

    [Theory]
    [InlineData(900)]
    [InlineData(930)]
    public async Task Weekday_headers_are_shown_in_full_in_the_real_window(double windowWidth)
    {
        List<string> problems = await HeadlessUi.RunAsync(async () =>
        {
            (Window window, AppLimitsPage page) = await OpenAsync(windowWidth, poolTab: false);
            List<string> found = [];
            foreach (string day in Days)
            {
                TextBlock label = page.GetVisualDescendants().OfType<TextBlock>().Single(t => t.IsEffectivelyVisible && t.Text == day);
                if (label.DesiredSize.Width > label.Bounds.Width + 0.5 || label.TextLayout.TextLines.Count != 1 || label.TextLayout.TextLines[0].HasCollapsed)
                {
                    found.Add($"{day} desired {label.DesiredSize.Width} arranged {label.Bounds.Width}");
                }
            }

            window.Close();
            return found;
        });

        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }

    [Theory]
    [InlineData(900, false)]
    [InlineData(930, false)]
    [InlineData(900, true)]
    [InlineData(930, true)]
    public async Task Editor_controls_stay_inside_the_card_and_do_not_overlap_in_the_real_window(double windowWidth, bool poolTab)
    {
        string[] buttons = ["Remove block", "Work hours (Mon–Fri 9–17)", "Evenings (18–23)", "Clear"];
        string[] segments = ["Block", "Time pool", "Off", "Every day", "Each day", "Per week"];

        (Rect card, List<(string Name, Rect Bounds)> controls) = await HeadlessUi.RunAsync(async () =>
        {
            (Window window, AppLimitsPage page) = await OpenAsync(windowWidth, poolTab);
            Border cardBorder = page.GetVisualDescendants().OfType<Border>().Where(b => b.IsEffectivelyVisible && b.Bounds.Width > 200 && b.Bounds.X > 200).OrderByDescending(b => b.Bounds.X).First();
            Rect cardBounds = new(cardBorder.TranslatePoint(default, page) ?? default, cardBorder.Bounds.Size);
            List<(string, Rect)> found = [];
            foreach (Button b in page.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.Content is string t && buttons.Contains(t)))
            {
                found.Add(((string)b.Content!, new Rect(b.TranslatePoint(default, page) ?? default, b.Bounds.Size)));
            }

            foreach (ListBoxItem i in page.GetVisualDescendants().OfType<ListBoxItem>().Where(i => i.IsEffectivelyVisible && i.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault()?.Text is { } t && segments.Contains(t)))
            {
                found.Add((i.GetVisualDescendants().OfType<TextBlock>().First().Text!, new Rect(i.TranslatePoint(default, page) ?? default, i.Bounds.Size)));
            }

            window.Close();
            return (cardBounds, found);
        });

        Assert.True(controls.Count >= (poolTab ? 4 : 6), $"found only {controls.Count} controls");
        Assert.All(controls, c => Assert.True(card.Contains(c.Bounds.TopLeft) && card.Contains(c.Bounds.BottomRight - new Point(0.5, 0.5)), $"{c.Name} {c.Bounds} is not inside the card {card}"));
        for (int i = 0; i < controls.Count; i++)
        {
            for (int j = i + 1; j < controls.Count; j++)
            {
                Rect overlap = controls[i].Bounds.Intersect(controls[j].Bounds);
                Assert.False(overlap.Width > 0.5 && overlap.Height > 0.5, $"{controls[i].Name} overlaps {controls[j].Name}");
            }
        }
    }

    private static async Task<(Window Window, AppLimitsPage Page)> OpenAsync(double windowWidth, bool poolTab)
    {
        FakeServiceConnection connection = new();
        connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse(
            [new InstalledAppDto("Discord", Discord.ExecutablePath, "dd", null, null, AppSourceDto.StartMenu)]));
        connection.On<AppRulesDto>(IpcMethods.AppRulesGet, () => new AppRulesDto(
            [new AppRuleDto(Discord, [new WeeklyRangeDto(0, 540, 1020)], new AppBudgetDto(AppBudgetMode.None, 0, null, 0))]));
        connection.On<AppRulesStatusResponse>(IpcMethods.AppRulesStatus, () => new AppRulesStatusResponse([]));
        FakeTimeProvider time = new(new DateTimeOffset(2026, 11, 23, 10, 30, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        FakeSnackbarService snackbar = new();
        AppLimitsViewModel vm = new(connection, snackbar, new FakeDialogService(), time);
        await vm.RefreshAsync(CancellationToken.None);
        vm.SelectedItem = vm.Items.Single(i => i.App.DisplayName == "Discord");

        ServiceCollection services = new();
        services.AddSingleton(new AppLimitsPage(vm));
        PluginsViewModel plugins = new(connection, new FakeDialogService(), new FakeAppDialogs(), new FakeFileDialogs(), snackbar);
        ShellViewModel shell = new(connection, plugins, snackbar, time);
        Navigator navigator = new();
        MainWindow window = new(shell, new UpdatesViewModel(connection, snackbar), new BlockerDialogService(),
            new BlockerSnackbarService(), navigator, new DiPageProvider(services.BuildServiceProvider()))
        {
            Width = windowWidth,
            Height = 600,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        navigator.GoTo(AppPage.AppLimits);
        HeadlessUi.Layout(window, windowWidth, 600);
        AppLimitsPage page = services.BuildServiceProvider().GetRequiredService<AppLimitsPage>();
        if (poolTab)
        {
            page.FindControl<ListBoxItem>("PoolTab")!.IsSelected = true;
        }

        HeadlessUi.Layout(window, windowWidth, 600);
        return (window, page);
    }
}
