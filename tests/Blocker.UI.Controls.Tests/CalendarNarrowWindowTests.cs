using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using Blocker.Plugin.Testing;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;
using CalendarPlanner;
using CalendarMode = CalendarPlanner.CalendarMode;

namespace Blocker.UI.Controls.Tests;

public sealed class CalendarNarrowWindowTests
{
    private const double PageWidthAt900pxWindow = 660;
    private const double PageHeight = 900;
    private static readonly int Tuesday = new DateOnly(2026, 10, 27).DayNumber;

    [Fact]
    public async Task Overlapping_week_view_chip_titles_are_not_broken_inside_a_word_at_a_900_px_window()
    {
        UiPage page = await BuildPageAsync(CalendarMode.Week);
        double titleHeight = 0;
        double oneLineHeight = 0;

        await HeadlessUi.RunAsync(() =>
        {
            Show(page);
            TextBlock[] titles = [.. Host.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Text == "Deep work" && t.IsEffectivelyVisible)];
            TextBlock title = titles.OrderByDescending(t => t.Bounds.Height).First();
            titleHeight = title.Bounds.Height;
            var sample = new TextBlock { Text = "Deep", FontSize = title.FontSize, FontWeight = title.FontWeight, FontFamily = title.FontFamily };
            sample.Measure(Size.Infinity);
            oneLineHeight = sample.DesiredSize.Height;
        });

        Assert.True(titleHeight <= oneLineHeight * 1.5, $"The chip title 'Deep work' is {titleHeight} px tall; one line is {oneLineHeight} px, so it wrapped inside a word.");
    }

    [Fact]
    public async Task Toolbar_date_label_is_fully_visible_or_ends_with_an_ellipsis_at_a_900_px_window()
    {
        UiPage page = await BuildPageAsync(CalendarMode.Day);
        double visibleWidth = 0;
        double naturalWidth = 0;
        TextTrimming trimming = TextTrimming.None;

        await HeadlessUi.RunAsync(() =>
        {
            Show(page);
            TextBlock label = Host.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "Tuesday 27 October 2026");
            label.Measure(Size.Infinity);
            naturalWidth = label.DesiredSize.Width;
            double clipRight = label.GetVisualAncestors().OfType<Control>().Where(c => c.ClipToBounds).Select(c => c.TranslatePoint(new Point(c.Bounds.Width, 0), Host)!.Value.X).DefaultIfEmpty(PageWidthAt900pxWindow).Min();
            double labelLeft = label.TranslatePoint(default, Host)!.Value.X;
            visibleWidth = Math.Min(label.Bounds.Width, clipRight - labelLeft);
            trimming = label.TextTrimming;
        });

        Assert.True(visibleWidth >= naturalWidth - 0.5 || trimming != TextTrimming.None, $"The date label shows {visibleWidth} of {naturalWidth} px and is clipped without an ellipsis.");
    }

    private static UiNodeView? _host;

    private static UiNodeView Host => _host!;

    private static void Show(UiPage page)
    {
        _host = new UiNodeView { Node = page };
        HeadlessUi.Layout(_host, PageWidthAt900pxWindow, PageHeight);
    }

    private static async Task<UiPage> BuildPageAsync(CalendarMode mode)
    {
        var ctx = new FakePluginContext("com.windowsdetox.calendar");
        var store = new CalendarStore(ctx.Storage, ctx.Time, ctx.Logger);
        await store.LoadAsync(TestContext.Current.CancellationToken);
        await store.AddAsync(new CalendarEntry { Kind = EntryKind.Session, Title = "Deep work", StartDay = Tuesday, StartMinute = 600, Duration = 60 }, TestContext.Current.CancellationToken);
        await store.AddAsync(new CalendarEntry { Kind = EntryKind.Session, Title = "Deep work", StartDay = Tuesday, StartMinute = 610, Duration = 60 }, TestContext.Current.CancellationToken);
        var state = new CalendarUiState(ctx.Time);
        state.Show(mode, Tuesday);
        return CalendarPage.Build(CalendarView.Of(store), state, false);
    }
}
