using Blocker.UI.Sdk;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;

namespace Blocker.UI.Tests;

public sealed class WidgetGridLayoutTests
{
    [Theory]
    [InlineData(100, 1)]
    [InlineData(260, 1)]
    [InlineData(615, 1)]
    [InlineData(616, 2)]
    [InlineData(931, 2)]
    [InlineData(932, 3)]
    [InlineData(1247, 3)]
    [InlineData(1248, 4)]
    [InlineData(5000, 4)]
    public void Column_count_follows_the_width(double width, int expected) =>
        Assert.Equal(expected, WidgetGridLayout.ColumnCount(width));

    [Fact]
    public void An_unbounded_width_gets_two_columns() =>
        Assert.Equal(2, WidgetGridLayout.ColumnCount(double.PositiveInfinity));

    [Fact]
    public void Cell_width_shares_the_width_after_the_gaps() =>
        Assert.Equal(260, WidgetGridLayout.CellWidth((2 * 260) + WidgetSpans.Gap, 2), 6);

    [Fact]
    public void Widgets_with_free_space_below_stretch_to_a_flush_bottom()
    {
        GridSlot[] slots = WidgetGridLayout.FillBottom(WidgetGridLayout.Pack([(1, 3), (1, 1), (1, 2)], 3));

        Assert.Equal([new GridSlot(0, 0, 1, 3), new GridSlot(1, 0, 1, 3), new GridSlot(2, 0, 1, 3)], slots);
    }

    [Fact]
    public void Widgets_with_a_neighbour_below_keep_their_height()
    {
        GridSlot[] slots = WidgetGridLayout.FillBottom([new GridSlot(0, 0, 1, 1), new GridSlot(0, 1, 1, 2), new GridSlot(1, 0, 1, 1)]);

        Assert.Equal([new GridSlot(0, 0, 1, 1), new GridSlot(0, 1, 1, 2), new GridSlot(1, 0, 1, 3)], slots);
    }

    [Fact]
    public void Single_cells_fill_rows_left_to_right()
    {
        GridSlot[] slots = WidgetGridLayout.Pack([(1, 1), (1, 1), (1, 1)], 2);

        Assert.Equal([new GridSlot(0, 0, 1, 1), new GridSlot(1, 0, 1, 1), new GridSlot(0, 1, 1, 1)], slots);
    }

    [Fact]
    public void Later_widgets_fill_gaps_left_by_earlier_ones()
    {
        // The wide widget does not fit beside the first one, so it starts the next row; the third widget takes the gap.
        GridSlot[] slots = WidgetGridLayout.Pack([(1, 1), (2, 1), (1, 1)], 2);

        Assert.Equal([new GridSlot(0, 0, 1, 1), new GridSlot(0, 1, 2, 1), new GridSlot(1, 0, 1, 1)], slots);
    }

    [Fact]
    public void Tall_widgets_block_the_rows_they_cover()
    {
        GridSlot[] slots = WidgetGridLayout.Pack([(1, 3), (1, 1), (1, 1), (1, 1), (1, 1)], 2);

        Assert.Equal(
            [new GridSlot(0, 0, 1, 3), new GridSlot(1, 0, 1, 1), new GridSlot(1, 1, 1, 1), new GridSlot(1, 2, 1, 1), new GridSlot(0, 3, 1, 1)],
            slots);
        Assert.Equal(4, WidgetGridLayout.RowCount(slots));
    }

    [Fact]
    public void Spans_wider_than_the_board_are_narrowed_to_it()
    {
        GridSlot[] slots = WidgetGridLayout.Pack([(2, 2), (2, 1)], 1);

        Assert.Equal([new GridSlot(0, 0, 1, 2), new GridSlot(0, 2, 1, 1)], slots);
    }

    [Fact]
    public void Nothing_to_pack_has_no_rows_and_no_height()
    {
        Assert.Empty(WidgetGridLayout.Pack([], 3));
        Assert.Equal(0, WidgetGridLayout.RowCount([]));
        Assert.Equal(0, WidgetGridLayout.Height(0));
    }

    [Fact]
    public void Height_is_the_rows_plus_the_gaps_between_them()
    {
        Assert.Equal(WidgetSpans.CellHeight, WidgetGridLayout.Height(1));
        Assert.Equal((3 * WidgetSpans.CellHeight) + (2 * WidgetSpans.Gap), WidgetGridLayout.Height(3));
    }

    [Theory]
    [InlineData(100, 60, 1, 1)]
    [InlineData(260, 140, 1, 1)]
    [InlineData(400, 140, 2, 1)]
    [InlineData(532, 416, 2, 2)]
    [InlineData(260, 620, 1, 3)]
    [InlineData(900, 900, 2, 3)]
    [InlineData(-20, -20, 1, 1)]
    public void A_dragged_size_snaps_to_the_nearest_whole_spans(double width, double height, int cols, int rows) =>
        Assert.Equal((cols, rows), WidgetGridLayout.SnapSpan(width, height, 260, 3));

    [Fact]
    public void A_dragged_width_never_exceeds_the_boards_columns() =>
        Assert.Equal((1, 1), WidgetGridLayout.SnapSpan(900, 100, 400, 1));
}

public sealed class WidgetSpansTests
{
    [Theory]
    [InlineData(1, 1, "1 × 1")]
    [InlineData(2, 3, "2 × 3")]
    public void Spans_are_labelled_columns_by_rows(int cols, int rows, string expected) =>
        Assert.Equal(expected, WidgetSpans.Label(cols, rows));

    [Fact]
    public void Slot_sizes_include_the_gaps_between_the_cells()
    {
        Assert.Equal(WidgetSpans.CellMinWidth, WidgetSpans.SlotWidth(1));
        Assert.Equal((2 * WidgetSpans.CellMinWidth) + WidgetSpans.Gap, WidgetSpans.SlotWidth(2));
        Assert.Equal((2 * WidgetSpans.CellHeight) + WidgetSpans.Gap, WidgetSpans.SlotHeight(2));
    }

    private static UiMonthCell[] Weeks(int weeks) => [.. Enumerable.Range(0, weeks * 7).Select(i => new UiMonthCell("d" + i, (i % 28) + 1))];

    private static readonly string[] Weekdays = ["Mo", "Tu", "We", "Th", "Fr", "Sa", "Su"];

    [Fact]
    public void A_single_tile_needs_one_row_and_a_widget_with_a_month_grid_grows_to_three()
    {
        UiCard tile = Ui.Card(Ui.Stat("Next session", "25 min", "Deep work, 15:30"));
        UiCard calendar = Ui.Card(
            Ui.Stat("Next session", "25 min", "Deep work, 15:30"),
            Ui.MonthGrid(Weekdays, Weeks(5), "November 2026", "p", "n", isCompact: true),
            Ui.Text("Today", UiTextStyle.Caption),
            Ui.Toggle("t", "10:00  Reply", false));

        Assert.Equal(1, WidgetSpans.DefaultRows(tile));
        Assert.Equal(3, WidgetSpans.DefaultRows(calendar));
    }

    [Fact]
    public void A_month_grid_is_taller_with_more_weeks_and_a_title()
    {
        UiNode[] tasks = [Ui.Checkbox("a", "Reply", false), Ui.Checkbox("b", "Review", false)];
        double bare4 = WidgetSpans.DefaultRows(Ui.Card([Ui.MonthGrid(Weekdays, Weeks(4)), .. tasks]));
        double titled6 = WidgetSpans.DefaultRows(Ui.Card([Ui.MonthGrid(Weekdays, Weeks(6), "T", "p", "n"), .. tasks]));

        Assert.True(titled6 > bare4);
    }

    [Fact]
    public void Widgets_flow_beside_and_below_the_session_card()
    {
        GridSlot[] slots = WidgetGridLayout.PackAround([(1, 2), (1, 2), (1, 2), (1, 2)], columns: 3, leadRows: 2);

        Assert.Equal([(2, 0), (0, 2), (1, 2), (2, 2)], slots.Select(slot => (slot.Column, slot.Row)));
    }

    [Fact]
    public void On_a_narrow_board_every_widget_is_below_the_session_card()
    {
        GridSlot[] slots = WidgetGridLayout.PackAround([(1, 1), (1, 1)], columns: 2, leadRows: 2);

        Assert.All(slots, slot => Assert.True(slot.Row >= 2));
    }

    [Theory]
    [InlineData(500, 1)]
    [InlineData(700, 2)]
    [InlineData(1000, 2)]
    public void The_session_card_is_as_wide_as_the_columns_it_covers(double width, int columns)
    {
        double cell = WidgetGridLayout.CellWidth(width, WidgetGridLayout.ColumnCount(width));

        Assert.Equal((columns * cell) + ((columns - 1) * WidgetSpans.Gap), WidgetGridLayout.LeadWidth(width), 6);
    }
}
