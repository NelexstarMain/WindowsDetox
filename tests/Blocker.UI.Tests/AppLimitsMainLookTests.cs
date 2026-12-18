using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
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

public sealed class AppLimitsMainLookTests
{
    private const double MinimumGap = 8;
    private static readonly AllowlistEntryDto Discord = new("Discord", @"C:\d.exe", "dd", null);
    private static readonly string[] Days = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];
    private static readonly string[] PoolLabels = ["Off", "Every day", "Each day", "Per week"];
    private static readonly string[] AppNames = ["Discord", "Microsoft Edge", "Microsoft Excel"];

    [Theory]
    [InlineData(1100)]
    [InlineData(1280)]
    public async Task Remove_block_is_right_aligned_on_the_row_of_the_tabs_at_default_widths(double windowWidth)
    {
        (Rect remove, Rect editorContent, Rect tabs) = await HeadlessUi.RunAsync(async () =>
        {
            (Window window, AppLimitsPage page) = await OpenAsync(windowWidth, poolTab: false);
            Button button = page.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.Content as string == "Remove block");
            Control toolbar = button.GetVisualAncestors().OfType<Grid>().First();
            Control tabList = page.FindControl<ListBox>("EditorTabs")!;
            (Rect, Rect, Rect) result = (BoundsIn(page, button), BoundsIn(page, toolbar), BoundsIn(page, tabList));
            window.Close();
            return result;
        });

        Assert.True(Math.Abs(remove.Right - editorContent.Right) <= 1, $"Remove block {remove} is not right-aligned to the editor content {editorContent}");
        Assert.True(remove.Top < tabs.Bottom && remove.Bottom > tabs.Top, $"Remove block {remove} is not on the row of the tabs {tabs}");
    }

    [Theory]
    [InlineData(900)]
    [InlineData(930)]
    [InlineData(1100)]
    [InlineData(1280)]
    public async Task Time_pool_mode_segments_are_one_row_at_control_height(double windowWidth)
    {
        List<Rect> segments = await HeadlessUi.RunAsync(async () =>
        {
            (Window window, AppLimitsPage page) = await OpenAsync(windowWidth, poolTab: true);
            List<Rect> found = page.GetVisualDescendants().OfType<ListBoxItem>()
                .Where(i => i.IsEffectivelyVisible && i.Content is string t && PoolLabels.Contains(t))
                .Select(i => BoundsIn(page, i)).ToList();
            double tabHeight = page.FindControl<ListBoxItem>("PoolTab")!.Bounds.Height;
            found.Add(new Rect(0, 0, 0, tabHeight));
            window.Close();
            return found;
        });

        Rect controlHeight = segments[^1];
        segments.RemoveAt(segments.Count - 1);
        Assert.Equal(PoolLabels.Length, segments.Count);
        Assert.All(segments, s => Assert.True(Math.Abs(s.Top - segments[0].Top) <= 0.5, $"segments are not on one row: {string.Join(" ", segments)}"));
        Assert.All(segments, s => Assert.True(s.Height <= controlHeight.Height + 0.5, $"segment {s} is taller than a control ({controlHeight.Height})"));
    }

    [Theory]
    [InlineData(900, false)]
    [InlineData(930, false)]
    [InlineData(900, true)]
    [InlineData(930, true)]
    public async Task Neighbouring_controls_keep_a_gap_at_minimum_widths(double windowWidth, bool poolTab)
    {
        string[] buttons = ["Remove block", "Work hours (Mon–Fri 9–17)", "Evenings (18–23)", "Clear"];

        List<(string Name, Rect Bounds, Control Group)> controls = await HeadlessUi.RunAsync(async () =>
        {
            (Window window, AppLimitsPage page) = await OpenAsync(windowWidth, poolTab);
            List<(string, Rect, Control)> found = [];
            foreach (Button b in page.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.Content is string t && buttons.Contains(t)))
            {
                found.Add(((string)b.Content!, BoundsIn(page, b), b));
            }

            foreach (ListBoxItem i in page.GetVisualDescendants().OfType<ListBoxItem>().Where(i => i.IsEffectivelyVisible && i.GetVisualAncestors().OfType<ListBox>().FirstOrDefault() is { } list
                         && (list.Name == "EditorTabs" || PoolLabels.Contains(i.Content as string ?? ""))))
            {
                found.Add((i.Content as string ?? i.Name ?? "tab", BoundsIn(page, i), i.GetVisualAncestors().OfType<ListBox>().First()));
            }

            window.Close();
            return found;
        });

        Assert.True(controls.Count >= 6, $"found only {controls.Count} controls");
        for (int i = 0; i < controls.Count; i++)
        {
            for (int j = i + 1; j < controls.Count; j++)
            {
                if (ReferenceEquals(controls[i].Group, controls[j].Group))
                {
                    continue;
                }

                double gapX = Math.Max(controls[i].Bounds.Left - controls[j].Bounds.Right, controls[j].Bounds.Left - controls[i].Bounds.Right);
                double gapY = Math.Max(controls[i].Bounds.Top - controls[j].Bounds.Bottom, controls[j].Bounds.Top - controls[i].Bounds.Bottom);
                double gap = Math.Max(gapX, gapY);
                Assert.True(gap >= MinimumGap, $"{controls[i].Name} {controls[i].Bounds} and {controls[j].Name} {controls[j].Bounds} are only {gap} px apart");
            }
        }
    }

    [Theory]
    [InlineData(900)]
    [InlineData(930)]
    public async Task Weekday_headers_blocked_chip_pool_labels_and_app_names_are_not_trimmed(double windowWidth)
    {
        List<string> problems = await HeadlessUi.RunAsync(async () =>
        {
            List<string> found = [];
            foreach (bool poolTab in new[] { false, true })
            {
                (Window window, AppLimitsPage page) = await OpenAsync(windowWidth, poolTab);
                foreach (TextBlock label in page.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Text is { } text
                             && (text == "Blocked" || Days.Contains(text) || PoolLabels.Contains(text) || AppNames.Contains(text))))
                {
                    TextWrapping wrapping = label.TextWrapping;
                    TextTrimming trimming = label.TextTrimming;
                    label.TextWrapping = TextWrapping.NoWrap;
                    label.TextTrimming = TextTrimming.None;
                    label.Measure(Size.Infinity);
                    double naturalWidth = label.DesiredSize.Width;
                    label.TextWrapping = wrapping;
                    label.TextTrimming = trimming;
                    HeadlessUi.Layout(window, windowWidth, windowWidth >= 1100 ? 800 : 700);
                    bool trimmed = label.TextLayout.TextLines.Any(l => l.HasCollapsed) || label.TextLayout.TextLines.Count != 1;
                    if (trimmed || naturalWidth > label.Bounds.Width + 0.5)
                    {
                        found.Add($"'{label.Text}' needs {naturalWidth} but is arranged {label.Bounds.Width} (pool tab {poolTab})");
                    }
                }

                window.Close();
            }

            return found;
        });

        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }

    private static async Task<(Window Window, AppLimitsPage Page)> OpenAsync(double windowWidth, bool poolTab)
    {
        FakeServiceConnection connection = new();
        connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse(
        [
            new InstalledAppDto("Discord", Discord.ExecutablePath, "dd", null, null, AppSourceDto.StartMenu),
            new InstalledAppDto("Microsoft Edge", @"C:\edge.exe", "ee", null, null, AppSourceDto.StartMenu),
            new InstalledAppDto("Microsoft Excel", @"C:\excel.exe", "ex", null, null, AppSourceDto.StartMenu),
        ]));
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
            Height = windowWidth >= 1100 ? 800 : 700,
        };
        double height = window.Height;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        navigator.GoTo(AppPage.AppLimits);
        HeadlessUi.Layout(window, windowWidth, height);
        AppLimitsPage page = services.BuildServiceProvider().GetRequiredService<AppLimitsPage>();
        if (poolTab)
        {
            page.FindControl<ListBoxItem>("PoolTab")!.IsSelected = true;
        }

        HeadlessUi.Layout(window, windowWidth, height);
        return (window, page);
    }

    private static Rect BoundsIn(Visual root, Control control) =>
        new(control.TranslatePoint(default, root) ?? default, control.Bounds.Size);
}
