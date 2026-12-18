using Blocker.Contracts;
using Blocker.UI.Sdk;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Tests;

public sealed class WidgetBoardPlacementTests
{
    private readonly InMemoryWidgetLayoutStore _store = new();
    private readonly Navigator _navigator = new();

    private static ContributionViewModel Widget(string plugin, string id, UiNode? tree = null)
    {
        UiContributionDto dto = new(plugin, id, plugin, UiJson.Serialize(tree ?? Ui.Card(Ui.Text(id))), null);
        Assert.True(ContributionViewModel.TryCreate(dto, out ContributionViewModel? widget));
        return widget;
    }

    private WidgetBoardViewModel Create(params ContributionViewModel[] available)
    {
        WidgetBoardViewModel board = new(_store, _navigator);
        board.Update(available);
        return board;
    }

    private static (int Column, int Row, int Cols, int Rows) Cells(WidgetItemViewModel item) => (item.Column, item.Row, item.Cols, item.Rows);

    [Fact]
    public void First_run_lays_the_widgets_out_like_the_old_two_column_board()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1"), Widget("b", "2"), Widget("c", "3"));

        Assert.Equal([(0, 0, 8, 4), (8, 0, 8, 8), (0, 4, 8, 4)], board.Items.Select(Cells));
        Assert.Equal(0, _store.SaveCount);
    }

    [Fact]
    public void Moving_a_widget_to_a_free_cell_saves_where_it_is()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1"), Widget("b", "2"));

        Assert.True(board.Move(board.Items[0], 4, 4));

        Assert.Equal((4, 4, 8, 4), Cells(board.Items[0]));
        Assert.Equal((8, 0, 8, 4), Cells(board.Items[1]));
        Assert.Equal([new WidgetPlacement("a/1", 4, 4, 8, 4), new WidgetPlacement("b/2", 8, 0, 8, 4)], _store.Saved);
        Assert.Equal(1, _store.SaveCount);
    }

    [Fact]
    public void Moving_a_widget_onto_another_displaces_the_other_one_and_saves_both()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1"), Widget("b", "2"));

        Assert.True(board.Move(board.Items[0], 6, 0));

        Assert.Equal([(6, 0, 8, 4), (8, 4, 8, 4)], board.Items.Select(Cells));
        Assert.Equal([new WidgetPlacement("a/1", 6, 0, 8, 4), new WidgetPlacement("b/2", 8, 4, 8, 4)], _store.Saved);
    }

    [Fact]
    public void Moving_to_the_place_it_already_has_changes_nothing()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1"));

        Assert.False(board.Move(board.Items[0], 0, 0));

        Assert.Equal(0, _store.SaveCount);
    }

    [Fact]
    public void Resizing_limits_the_size_displaces_the_widgets_in_the_way_and_saves()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1"), Widget("b", "2"));

        Assert.True(board.Resize(board.Items[0], 12, 8));
        Assert.True(board.Resize(board.Items[1], 99, 6));

        Assert.Equal([(0, 0, 12, 8), (8, 8, 8, 6)], board.Items.Select(Cells));
        Assert.Equal(2, _store.SaveCount);
    }

    [Fact]
    public void A_widget_that_has_not_been_saved_before_takes_the_first_free_place()
    {
        ContributionViewModel a1 = Widget("a", "1");
        ContributionViewModel b2 = Widget("b", "2");
        _store.Saved = [new WidgetPlacement("a/1", 0, 0, 12, 8)];
        WidgetBoardViewModel board = Create(a1, b2);

        Assert.True(board.Add(b2));

        Assert.Equal((0, 8, 8, 4), Cells(board.Items[1]));
    }

    [Fact]
    public void A_saved_widget_that_comes_back_never_pushes_the_ones_already_shown()
    {
        ContributionViewModel a1 = Widget("a", "1");
        _store.Saved = [new WidgetPlacement("a/1", 0, 0, 8, 4), new WidgetPlacement("b/2", 0, 0, 8, 4)];
        WidgetBoardViewModel board = Create(a1);

        board.Update([a1, Widget("b", "2")]);

        Assert.Equal([(0, 0, 8, 4), (0, 4, 8, 4)], board.Items.Select(Cells));
    }

    [Fact]
    public void Placements_of_missing_plugins_stay_in_the_saved_layout_where_they_were()
    {
        _store.Saved = [new WidgetPlacement("gone/1", 8, 8, 8, 4), new WidgetPlacement("a/1", 0, 0, 8, 4)];
        WidgetBoardViewModel board = Create(Widget("a", "1"));

        board.Move(board.Items[0], 2, 0);

        Assert.Equal([new WidgetPlacement("a/1", 2, 0, 8, 4), new WidgetPlacement("gone/1", 8, 8, 8, 4)], _store.Saved);
    }
}
