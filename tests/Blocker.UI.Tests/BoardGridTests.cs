using Blocker.UI.ViewModels;
using Blocker.UI.Views;

namespace Blocker.UI.Tests;

public sealed class BoardGridTests
{
    private static BoardGrid Board(params (string Id, GridSlot Slot)[] items) => new(items);

    private static GridSlot Slot(int column, int row, int cols, int rows) => new(column, row, cols, rows);

    [Fact]
    public void The_board_is_sixteen_columns_wide()
    {
        Assert.Equal(16, BoardGrid.Columns);
    }

    [Fact]
    public void A_saved_widget_far_below_an_empty_board_is_kept_within_one_widget_height_of_the_top()
    {
        BoardGrid board = Board();

        GridSlot placed = board.AddAt("b", Slot(0, 1_000_000, 8, 4));

        Assert.Equal(Slot(0, BoardGrid.MaxRows, 8, 4), placed);
    }

    [Fact]
    public void A_saved_widget_far_below_the_others_is_kept_within_one_widget_height_of_them()
    {
        BoardGrid board = Board(("a", Slot(0, 0, 16, 4)));

        GridSlot placed = board.AddAt("b", Slot(0, 1_000_000, 8, 4));

        Assert.Equal(Slot(0, 4 + BoardGrid.MaxRows, 8, 4), placed);
    }

    [Fact]
    public void A_widget_moves_freely_to_any_free_cell()
    {
        BoardGrid board = Board(("a", Slot(0, 0, 8, 4)));

        GridSlot placed = board.Move("a", 5, 0);

        Assert.Equal(Slot(5, 0, 8, 4), placed);
        Assert.Equal(Slot(5, 0, 8, 4), board.SlotOf("a"));
    }

    [Fact]
    public void A_widget_cannot_leave_the_sixteen_columns_or_the_top_edge()
    {
        BoardGrid board = Board(("a", Slot(0, 0, 8, 4)));

        Assert.Equal(Slot(8, 0, 8, 4), board.Move("a", 20, 0));
        Assert.Equal(Slot(0, 0, 8, 4), board.Move("a", -3, -3));
    }

    [Fact]
    public void A_widget_dropped_far_below_the_others_is_kept_within_one_widget_height_of_them()
    {
        BoardGrid board = Board(("a", Slot(0, 0, 8, 4)), ("b", Slot(8, 0, 8, 6)));

        Assert.Equal(Slot(0, 6 + BoardGrid.MaxRows, 8, 4), board.Move("a", 0, 999));
    }

    [Fact]
    public void A_widget_dropped_on_another_pushes_it_to_the_nearest_free_place_with_its_own_size()
    {
        BoardGrid board = Board(("a", Slot(0, 0, 8, 4)), ("b", Slot(8, 0, 8, 4)));

        board.Move("a", 6, 0);

        Assert.Equal(Slot(6, 0, 8, 4), board.SlotOf("a"));
        Assert.Equal(Slot(8, 4, 8, 4), board.SlotOf("b"));
    }

    [Fact]
    public void A_displaced_widget_prefers_the_smaller_row_and_then_the_smaller_column_among_equally_near_places()
    {
        BoardGrid board = Board(("a", Slot(0, 0, 4, 4)), ("b", Slot(8, 0, 4, 4)));

        board.Move("a", 8, 0);

        Assert.Equal(Slot(8, 0, 4, 4), board.SlotOf("a"));
        Assert.Equal(Slot(4, 0, 4, 4), board.SlotOf("b"));
    }

    [Fact]
    public void A_displaced_widget_never_leaves_the_sixteen_columns()
    {
        BoardGrid board = Board(("a", Slot(0, 0, 4, 4)), ("b", Slot(12, 0, 4, 4)));

        board.Move("a", 12, 0);

        Assert.Equal(Slot(8, 0, 4, 4), board.SlotOf("b"));
    }

    [Fact]
    public void Widgets_that_are_not_in_the_way_stay_where_they_are()
    {
        BoardGrid board = Board(("a", Slot(0, 0, 4, 4)), ("b", Slot(8, 0, 4, 4)), ("c", Slot(0, 8, 8, 4)));

        board.Move("a", 8, 0);

        Assert.Equal(Slot(0, 8, 8, 4), board.SlotOf("c"));
    }

    [Fact]
    public void Resizing_grows_the_widget_and_pushes_the_ones_it_covers()
    {
        BoardGrid board = Board(("a", Slot(0, 0, 8, 4)), ("b", Slot(8, 0, 8, 4)));

        GridSlot resized = board.Resize("a", 12, 8);

        Assert.Equal(Slot(0, 0, 12, 8), resized);
        Assert.Equal(Slot(8, 8, 8, 4), board.SlotOf("b"));
    }

    [Theory]
    [InlineData(1, 1, 4, 4)]
    [InlineData(-5, 0, 4, 4)]
    [InlineData(99, 99, 6, 40)]
    public void Resizing_is_limited_to_the_smallest_and_largest_size_and_to_the_board_edge(int cols, int rows, int expectedCols, int expectedRows)
    {
        BoardGrid board = Board(("a", Slot(10, 0, 6, 8)));

        GridSlot resized = board.Resize("a", cols, rows);

        Assert.Equal(Slot(10, 0, expectedCols, expectedRows), resized);
    }

    [Fact]
    public void Overlapping_or_out_of_range_input_is_repaired_without_losing_a_widget()
    {
        BoardGrid board = Board(("a", Slot(14, 0, 8, 4)), ("b", Slot(14, 0, 8, 4)), ("c", Slot(-4, -4, 2, 2)));

        Assert.Equal(["a", "b", "c"], board.Placements.Select(p => p.Id));
        Assert.Equal(Slot(8, 0, 8, 4), board.SlotOf("a"));
        Assert.Equal(Slot(8, 4, 8, 4), board.SlotOf("b"));
        Assert.Equal(Slot(0, 0, 4, 4), board.SlotOf("c"));
    }

    [Fact]
    public void A_new_widget_takes_the_first_free_place_in_reading_order_without_moving_the_others()
    {
        BoardGrid board = Board(("a", Slot(0, 0, 8, 4)));

        Assert.Equal(Slot(8, 0, 8, 4), board.Add("b", 8, 4));
        Assert.Equal(Slot(0, 4, 8, 4), board.Add("c", 8, 4));
        Assert.Equal(Slot(0, 0, 8, 4), board.SlotOf("a"));
    }

    [Fact]
    public void A_removed_widget_leaves_a_free_place()
    {
        BoardGrid board = Board(("a", Slot(0, 0, 8, 4)), ("b", Slot(8, 0, 8, 4)));

        Assert.True(board.Remove("a"));
        Assert.False(board.Remove("a"));

        Assert.Equal(Slot(0, 0, 8, 4), board.Add("c", 8, 4));
    }

    [Fact]
    public void The_row_count_is_the_lowest_edge_of_any_widget()
    {
        Assert.Equal(0, Board().RowCount);
        Assert.Equal(10, Board(("a", Slot(0, 0, 8, 4)), ("b", Slot(8, 6, 8, 4))).RowCount);
    }

    [Fact]
    public void A_preview_on_a_clone_leaves_the_original_untouched()
    {
        BoardGrid board = Board(("a", Slot(0, 0, 8, 4)), ("b", Slot(8, 0, 8, 4)));

        BoardGrid preview = board.Clone();
        preview.Move("a", 6, 0);

        Assert.Equal(Slot(0, 0, 8, 4), board.SlotOf("a"));
        Assert.Equal(Slot(8, 0, 8, 4), board.SlotOf("b"));
    }

    [Fact]
    public void Legacy_spans_become_cells_so_the_default_dashboard_looks_the_same()
    {
        BoardGrid board = BoardGrid.FromLegacy([("a", 1, 1), ("b", 1, 1), ("c", 2, 1)]);

        Assert.Equal(
            [("a", Slot(0, 0, 8, 4)), ("b", Slot(8, 0, 8, 4)), ("c", Slot(0, 4, 16, 4))],
            board.Placements);
    }

    [Fact]
    public void Legacy_widgets_with_free_space_below_still_stretch_to_a_flush_bottom()
    {
        BoardGrid board = BoardGrid.FromLegacy([("a", 1, 1), ("b", 1, 2)]);

        Assert.Equal([("a", Slot(0, 0, 8, 8)), ("b", Slot(8, 0, 8, 8))], board.Placements);
    }

    [Fact]
    public void Four_rows_of_the_grid_are_exactly_one_legacy_row_and_eight_columns_one_legacy_column()
    {
        const double board = 1000;
        double cell = WidgetGridLayout.CellWidth(board);

        Assert.Equal(WidgetSpans.CellHeight, WidgetGridLayout.Height(4), 6);
        Assert.Equal(WidgetSpans.SlotHeight(3), WidgetGridLayout.Height(12), 6);
        Assert.Equal((board - WidgetSpans.Gap) / 2, (8 * cell) + (7 * WidgetSpans.Gap), 6);
    }
}
