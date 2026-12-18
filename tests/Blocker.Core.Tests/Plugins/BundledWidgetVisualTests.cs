using Blocker.Core.Plugins;
using Blocker.Plugin.Testing.Runner;

namespace Blocker.Core.Tests.Plugins;

/// <summary>
/// Pins that every bundled dashboard widget draws its data visually (progress, charts, scenes) and never as text:
/// no stat tile (the heavy number font), no text containing a digit, no bar or line chart (they draw axis numbers), no donut centre value. Each widget is rendered with non-zero sample data
/// by a test that is compiled and run inside the plugin package, like the plugin's own tests.
/// </summary>
public sealed class BundledWidgetVisualTests
{
    private const string Template = """
        using Blocker.Plugin.Testing;
        using Blocker.Sdk;
        using Blocker.Sdk.Events;
        using Blocker.UI.Sdk;
        using Xunit;

        namespace __NAMESPACE__;

        public sealed class WidgetVisualTests
        {
            private static IEnumerable<UiNode> Walk(UiNode node)
            {
                yield return node;
                IReadOnlyList<UiNode> children = node switch
                {
                    UiPage page => page.Children,
                    UiStack stack => stack.Children,
                    UiGrid grid => grid.Children,
                    UiCard card => card.Children,
                    _ => Array.Empty<UiNode>(),
                };
                foreach (UiNode inner in children.SelectMany(Walk))
                {
                    yield return inner;
                }
            }

            __ARRANGE__

            [Fact]
            public async Task Widgets_draw_their_data_visually_without_stat_numbers_or_digit_text()
            {
                foreach (UiCard card in await RenderWidgetsAsync())
                {
                    UiNode[] nodes = [.. Walk(card)];
                    string[] shown =
                    [
                        .. nodes.OfType<UiText>().Select(t => t.Text).Where(text => text.Any(char.IsDigit)),
                        .. nodes.OfType<UiStatTile>().Select(t => "stat tile " + t.Label + ": " + t.Value),
                        .. nodes.OfType<UiBarChart>().Select(_ => "bar chart (draws axis numbers)"),
                        .. nodes.OfType<UiLineChart>().Select(_ => "line chart (draws axis numbers)"),
                        .. nodes.OfType<UiDonutChart>().Where(d => !string.IsNullOrEmpty(d.CenterValue)).Select(d => "donut centre value " + d.CenterValue),
                    ];
                    Assert.True(shown.Length == 0, "Widget shows data as text: " + string.Join(" | ", shown));
                    Assert.Contains(nodes, n => n is UiProgress or UiDonutChart or UiHeatmap or UiScene or UiMonthGrid);
                }
            }
        }
        """;

    private const string GoalsArrange = """
        private static async Task<UiCard[]> RenderWidgetsAsync()
        {
            var ctx = new FakePluginContext("com.windowsdetox.goals", Enum.GetValues<PluginCapability>());
            await new GoalsTasks.GoalsPlugin().InitializeAsync(ctx, CancellationToken.None);
            foreach (string text in new[] { "a", "b", "c", "d", "e" })
            {
                await ctx.SendActionAsync(
                    ctx.GetExtension<IUiPagePlugin>(),
                    UiAction.Submit(GoalsTasks.GoalsPage.AddFormId, new Dictionary<string, string> { [GoalsTasks.GoalsPage.AddFieldId] = text }),
                    CancellationToken.None);
            }

            return [Assert.IsType<UiCard>(await ctx.RenderAsync(ctx.GetExtension<IDashboardWidgetPlugin>(), CancellationToken.None))];
        }
        """;

    private const string InsightsArrange = """
        private static async Task<UiCard[]> RenderWidgetsAsync()
        {
            var ctx = new FakePluginContext("com.windowsdetox.insights", Enum.GetValues<PluginCapability>());
            await new FocusInsights.InsightsPlugin().InitializeAsync(ctx, CancellationToken.None);
            Guid id = Guid.NewGuid();
            await ctx.PublishAsync(new SessionStarted(id, TimeSpan.FromMinutes(30), ctx.FakeTime.GetUtcNow()), CancellationToken.None);
            ctx.FakeTime.Advance(TimeSpan.FromMinutes(30));
            await ctx.PublishAsync(new SessionEnded(id, SessionEndReason.Expired, ctx.FakeTime.GetUtcNow()), CancellationToken.None);
            return [Assert.IsType<UiCard>(await ctx.RenderAsync(ctx.GetExtension<IDashboardWidgetPlugin>(), CancellationToken.None))];
        }
        """;

    private const string ForestArrange = """
        private static async Task<UiCard[]> RenderWidgetsAsync()
        {
            var ctx = new FakePluginContext("com.windowsdetox.forest", Enum.GetValues<PluginCapability>());
            await new FocusForest.ForestPlugin().InitializeAsync(ctx, CancellationToken.None);
            Guid id = Guid.NewGuid();
            await ctx.PublishAsync(new SessionStarted(id, TimeSpan.FromMinutes(30), ctx.FakeTime.GetUtcNow()), CancellationToken.None);
            ctx.FakeTime.Advance(TimeSpan.FromMinutes(30));
            await ctx.PublishAsync(new SessionEnded(id, SessionEndReason.Expired, ctx.FakeTime.GetUtcNow()), CancellationToken.None);
            return [Assert.IsType<UiCard>(await ctx.RenderAsync(ctx.GetExtension<IDashboardWidgetPlugin>(), CancellationToken.None))];
        }
        """;

    private const string CalendarArrange = """
        private static async Task<UiCard[]> RenderWidgetsAsync()
        {
            var rig = await Rig.CreateAsync();
            _ = await rig.AddSessionTodayAsync("Deep work", 10 * 60);
            return [await rig.WidgetAsync(), await rig.CompactAsync()];
        }
        """;

    private static string RepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !File.Exists(Path.Combine(directory, "WindowsDetox.slnx")))
        {
            directory = Path.GetDirectoryName(directory);
        }

        return directory ?? throw new InvalidOperationException("WindowsDetox.slnx was not found above the test output directory.");
    }

    private const string CalendarWidgetCountSource = """
        using Blocker.Plugin.Testing;
        using Blocker.Sdk;
        using Blocker.UI.Sdk;
        using Xunit;

        namespace CalendarPlanner.Tests;

        public sealed class WidgetCountTests
        {
            [Fact]
            public async Task Calendar_offers_one_dashboard_widget()
            {
                FakePluginContext ctx = await Kit.StartPluginAsync();

                Assert.Single(ctx.RegisteredExtensions.OfType<IDashboardWidgetPlugin>());
            }
        }
        """;

    private static async Task AssertWidgetsAreVisualAsync(string folder, string testNamespace, string arrange)
    {
        string source = Template.Replace("__NAMESPACE__", testNamespace, StringComparison.Ordinal).Replace("__ARRANGE__", arrange, StringComparison.Ordinal);
        (string Name, string Text)[] files =
        [
            .. Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "plugins", folder))
                .Where(f => Path.GetExtension(f) is ".cs" or ".json" or ".md")
                .Order(StringComparer.Ordinal)
                .Select(f => (Path.GetFileName(f), File.ReadAllText(f))),
            ("WidgetVisualTests.cs", source),
        ];
        using MemoryStream zip = PluginTestSupport.Zip(files);

        PluginInstallReport report = await PluginInstallPipeline.EvaluateAsync(zip, TestContext.Current.CancellationToken);

        PluginTestResult? result = report.TestReport?.Results.SingleOrDefault(r => r.DisplayName.Contains("Widgets_draw_their_data_visually", StringComparison.Ordinal));
        Assert.True(result is not null, string.Join(Environment.NewLine, report.Errors));
        Assert.True(result.Outcome == PluginTestOutcome.Passed, result.Message);
    }

    [Fact]
    public async Task Calendar_offers_one_dashboard_widget()
    {
        (string Name, string Text)[] files =
        [
            .. Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "plugins", "Calendar"))
                .Where(f => Path.GetExtension(f) is ".cs" or ".json" or ".md")
                .Order(StringComparer.Ordinal)
                .Select(f => (Path.GetFileName(f), File.ReadAllText(f))),
            ("WidgetCountTests.cs", CalendarWidgetCountSource),
        ];
        using MemoryStream zip = PluginTestSupport.Zip(files);

        PluginInstallReport report = await PluginInstallPipeline.EvaluateAsync(zip, TestContext.Current.CancellationToken);

        PluginTestResult? result = report.TestReport?.Results.SingleOrDefault(r => r.DisplayName.Contains("Calendar_offers_one_dashboard_widget", StringComparison.Ordinal));
        Assert.True(result is not null, string.Join(Environment.NewLine, report.Errors));
        Assert.True(result.Outcome == PluginTestOutcome.Passed, result.Message);
    }

    [Fact]
    public Task Goals_and_Tasks_widget_shows_no_data_text() => AssertWidgetsAreVisualAsync("GoalsTasks", "GoalsTasks.Tests", GoalsArrange);

    [Fact]
    public Task Focus_Insights_widget_shows_no_data_text() => AssertWidgetsAreVisualAsync("FocusInsights", "FocusInsights.Tests", InsightsArrange);

    [Fact]
    public Task Focus_Forest_widget_shows_no_data_text() => AssertWidgetsAreVisualAsync("FocusForest", "FocusForest.Tests", ForestArrange);

    [Fact]
    public Task Calendar_widgets_show_no_data_text() => AssertWidgetsAreVisualAsync("Calendar", "CalendarPlanner.Tests", CalendarArrange);
}
