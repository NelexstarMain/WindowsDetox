using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.UI.Controls.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class AppLimitsNarrowLayoutTests
{
    private const double NavigationRailWidth = 240;
    private static readonly AllowlistEntryDto Discord = new("Discord", @"C:\d.exe", "dd", null);

    [Theory]
    [InlineData(900)]
    [InlineData(930)]
    [InlineData(1280)]
    public async Task Remove_block_button_stays_inside_the_page(double windowWidth)
    {
        double pageWidth = windowWidth - NavigationRailWidth;

        (Rect page, Rect button) = await HeadlessUi.RunAsync(async () =>
        {
            AppLimitsPage view = await CreatePageAsync(pageWidth, poolTab: false);
            Button remove = view.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.Content as string == "Remove block");
            return (new Rect(view.Bounds.Size), BoundsIn(view, remove));
        });

        Assert.True(page.Contains(button.TopLeft) && page.Contains(button.BottomRight - new Point(0.5, 0.5)), $"Remove block {button} is not inside the page {page}");
    }

    [Theory]
    [InlineData(900)]
    [InlineData(930)]
    [InlineData(1280)]
    public async Task Time_pool_mode_segments_stay_inside_the_page(double windowWidth)
    {
        double pageWidth = windowWidth - NavigationRailWidth;

        (Rect page, Rect perWeek) = await HeadlessUi.RunAsync(async () =>
        {
            AppLimitsPage view = await CreatePageAsync(pageWidth, poolTab: true);
            ListBoxItem segment = view.GetVisualDescendants().OfType<ListBoxItem>().Single(i => i.IsEffectivelyVisible && i.Content as string == "Per week");
            return (new Rect(view.Bounds.Size), BoundsIn(view, segment));
        });

        Assert.True(page.Contains(perWeek.TopLeft) && page.Contains(perWeek.BottomRight - new Point(0.5, 0.5)), $"Per week segment {perWeek} is not inside the page {page}");
    }

    [Theory]
    [InlineData(900)]
    [InlineData(930)]
    [InlineData(1280)]
    public async Task Weekday_headers_and_the_blocked_chip_render_on_one_line(double windowWidth)
    {
        double pageWidth = windowWidth - NavigationRailWidth;
        string[] days = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

        Dictionary<string, int> lineCounts = await HeadlessUi.RunAsync(async () =>
        {
            AppLimitsPage view = await CreatePageAsync(pageWidth, poolTab: false);
            return view.GetVisualDescendants().OfType<TextBlock>()
                .Where(t => t.IsEffectivelyVisible && t.Text is { } text && (text == "Blocked" || days.Contains(text)))
                .GroupBy(t => t.Text!)
                .ToDictionary(g => g.Key, g => g.Max(t => t.TextLayout.TextLines.Count));
        });

        Assert.Contains("Blocked", lineCounts.Keys);
        Assert.All(days, day => Assert.Contains(day, lineCounts.Keys));
        Assert.All(lineCounts, pair => Assert.True(pair.Value == 1, $"'{pair.Key}' wraps onto {pair.Value} lines at page width {pageWidth}"));
    }

    [Theory]
    [InlineData(900)]
    [InlineData(930)]
    [InlineData(1280)]
    public async Task Time_pool_mode_labels_are_shown_in_full_inside_their_segments(double windowWidth)
    {
        double pageWidth = windowWidth - NavigationRailWidth;
        string[] labels = ["Off", "Every day", "Each day", "Per week"];

        List<string> problems = await HeadlessUi.RunAsync(async () =>
        {
            AppLimitsPage view = await CreatePageAsync(pageWidth, poolTab: true);
            List<string> found = [];
            foreach (ListBoxItem item in view.GetVisualDescendants().OfType<ListBoxItem>().Where(i => i.IsEffectivelyVisible && i.Content is string text && labels.Contains(text)))
            {
                TextBlock label = item.GetVisualDescendants().OfType<TextBlock>().Single();
                Rect segment = BoundsIn(view, item);
                Rect text = BoundsIn(view, label);
                if (label.DesiredSize.Width > label.Bounds.Width + 0.5 || !segment.Contains(text.TopLeft) || !segment.Contains(text.BottomRight - new Point(0.5, 0.5)))
                {
                    found.Add($"{item.Content}: text {text} desired {label.DesiredSize.Width} segment {segment}");
                }
            }

            return found;
        });

        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }

    [Theory]
    [InlineData(900)]
    [InlineData(930)]
    public async Task Block_editor_controls_stay_inside_the_page_and_do_not_overlap(double windowWidth)
    {
        double pageWidth = windowWidth - NavigationRailWidth;
        string[] buttons = ["Remove block", "Work hours (Mon–Fri 9–17)", "Evenings (18–23)", "Clear"];

        List<(string Name, Rect Bounds)> controls = await HeadlessUi.RunAsync(async () =>
        {
            AppLimitsPage view = await CreatePageAsync(pageWidth, poolTab: false);
            List<(string, Rect)> found = [];
            found.AddRange(view.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.Content is string text && buttons.Contains(text)).Select(b => ((string)b.Content!, BoundsIn(view, b))));
            found.AddRange(view.FindControl<ListBox>("EditorTabs")!.GetVisualDescendants().OfType<ListBoxItem>().Select(i => (AutomationProperties.GetName(i) ?? "tab", BoundsIn(view, i))));
            return found;
        });

        Rect page = new(0, 0, pageWidth, 900);
        Assert.Equal(buttons.Length + 2, controls.Count);
        Assert.All(controls, c => Assert.True(page.Contains(c.Bounds.TopLeft) && page.Contains(c.Bounds.BottomRight - new Point(0.5, 0.5)), $"{c.Name} {c.Bounds} is not inside the page {page}"));
        for (int i = 0; i < controls.Count; i++)
        {
            for (int j = i + 1; j < controls.Count; j++)
            {
                Rect overlap = controls[i].Bounds.Intersect(controls[j].Bounds);
                Assert.False(overlap.Width > 0.5 && overlap.Height > 0.5, $"{controls[i].Name} {controls[i].Bounds} overlaps {controls[j].Name} {controls[j].Bounds}");
            }
        }
    }

    private static async Task<AppLimitsPage> CreatePageAsync(double pageWidth, bool poolTab)
    {
        FakeServiceConnection connection = new();
        connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse(
            [new InstalledAppDto("Discord", Discord.ExecutablePath, "dd", null, null, AppSourceDto.StartMenu)]));
        connection.On<AppRulesDto>(IpcMethods.AppRulesGet, () => new AppRulesDto(
            [new AppRuleDto(Discord, [new WeeklyRangeDto(0, 540, 1020)], new AppBudgetDto(AppBudgetMode.None, 0, null, 0))]));
        connection.On<AppRulesStatusResponse>(IpcMethods.AppRulesStatus, () => new AppRulesStatusResponse([]));
        FakeTimeProvider time = new(new DateTimeOffset(2026, 11, 23, 10, 30, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        AppLimitsViewModel vm = new(connection, new FakeSnackbarService(), new FakeDialogService(), time);
        await vm.RefreshAsync(CancellationToken.None);
        vm.SelectedItem = vm.Items.Single(i => i.App.DisplayName == "Discord");

        AppLimitsPage page = new(vm);
        HeadlessUi.Layout(page, pageWidth, 900);
        if (poolTab)
        {
            page.FindControl<ListBoxItem>("PoolTab")!.IsSelected = true;
            HeadlessUi.Layout(page, pageWidth, 900);
        }

        return page;
    }

    private static Rect BoundsIn(Visual root, Control control) =>
        new(control.TranslatePoint(default, root) ?? default, control.Bounds.Size);
}
