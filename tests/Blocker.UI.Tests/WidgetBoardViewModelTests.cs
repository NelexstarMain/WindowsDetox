using Blocker.Contracts;
using Blocker.UI.Sdk;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;

namespace Blocker.UI.Tests;

public sealed class WidgetBoardViewModelTests
{
    private readonly InMemoryWidgetLayoutStore _store = new();
    private readonly Navigator _navigator = new();
    private readonly List<string> _opened = [];

    public WidgetBoardViewModelTests() => _navigator.PluginPageRequested += (_, pluginId) => _opened.Add(pluginId);

    private static ContributionViewModel Widget(string plugin, string id, string? icon = null, string? title = null, UiNode? tree = null)
    {
        UiContributionDto dto = new(plugin, id, title ?? plugin, UiJson.Serialize(tree ?? Ui.Card(Ui.Text(id))), icon);
        Assert.True(ContributionViewModel.TryCreate(dto, out ContributionViewModel? widget));
        return widget;
    }

    private static UiNode Tall() => Ui.Card(
        Ui.Stat("Today", "0 / 3 tasks", "3 to go"),
        Ui.Progress(0, 3),
        Ui.Toggle("t-1", "a", false),
        Ui.Toggle("t-2", "b", false),
        Ui.Toggle("t-3", "c", false));

    private WidgetBoardViewModel Create(params ContributionViewModel[] available)
    {
        WidgetBoardViewModel board = new(_store, _navigator);
        board.Update(available);
        return board;
    }

    private static string[] Keys(WidgetBoardViewModel board) => [.. board.Items.Select(i => i.Contribution.Key)];

    [Fact]
    public void First_run_shows_every_available_widget_without_saving()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1"), Widget("b", "2"));

        Assert.Equal(["a/1", "b/2"], Keys(board));
        Assert.All(board.Items, i => Assert.Equal((8, 4), (i.Cols, i.Rows)));
        Assert.Equal(0, _store.SaveCount);
        Assert.False(board.ShowEmptyState);
    }

    [Fact]
    public void First_run_follows_widgets_that_appear_later()
    {
        WidgetBoardViewModel board = new(_store, _navigator);
        board.Update([]);
        Assert.False(board.HasAvailable);
        Assert.False(board.ShowEmptyState);

        board.Update([Widget("a", "1")]);

        Assert.Equal(["a/1"], Keys(board));
    }

    [Fact]
    public void Widgets_start_with_as_many_rows_as_their_content_needs()
    {
        ContributionViewModel small = Widget("a", "1", tree: Ui.Card(Ui.Stat("Focus today", "30 min", "Last 7 days: 30 min")));
        ContributionViewModel tall = Widget("b", "2", tree: Tall());

        WidgetItemViewModel alone = Create(small).Items[0];
        Assert.Equal((8, 4), (alone.Cols, alone.Rows));
        WidgetBoardViewModel board = Create(tall);

        Assert.Equal((8, 8), (board.Items[0].Cols, board.Items[0].Rows));
        Assert.Equal("8 × 8", board.Items[0].SpanLabel);
    }

    [Fact]
    public void Content_that_nearly_fits_one_row_starts_one_row_high()
    {
        // A stat, a progress bar and a caption (the Goals widget with no tasks) fit a row once the faded bottom edge is allowed for.
        ContributionViewModel goals = Widget("a", "1", tree: Ui.Card(Ui.Stat("Today", "0 / 3 tasks", "3 to go"), Ui.Progress(0, 3), Ui.Text("Add tasks on the Goals page", UiTextStyle.Caption)));

        WidgetBoardViewModel board = Create(goals);

        Assert.Equal((8, 4), (board.Items[0].Cols, board.Items[0].Rows));
    }

    [Fact]
    public void Saved_layout_decides_which_widgets_show_and_in_which_order_and_size()
    {
        _store.Saved = [new("b/2", 0, 0, 16, 12), new("a/1", 0, 12, 8, 4)];

        WidgetBoardViewModel board = Create(Widget("a", "1"), Widget("b", "2"), Widget("c", "3"));

        Assert.Equal(["b/2", "a/1"], Keys(board));
        Assert.Equal([(16, 12), (8, 4)], board.Items.Select(i => (i.Cols, i.Rows)));
        Assert.Equal("16 × 12", board.Items[0].SpanLabel);
    }

    [Fact]
    public void Widgets_of_missing_plugins_are_skipped_but_kept_in_the_saved_layout()
    {
        _store.Saved = [new("gone/1", 0, 0, 8, 8), new("a/1", 8, 0, 8, 4)];
        ContributionViewModel a2 = Widget("a", "2");
        WidgetBoardViewModel board = Create(Widget("a", "1"), a2);

        Assert.Equal(["a/1"], Keys(board));

        Assert.True(board.Add(a2));

        Assert.Equal(["a/1", "a/2"], Keys(board));
        Assert.Equal([new WidgetPlacement("a/1", 8, 0, 8, 4), new WidgetPlacement("a/2", 0, 0, 8, 4), new WidgetPlacement("gone/1", 0, 0, 8, 8)], _store.Saved);
    }

    [Fact]
    public void A_widget_that_returns_reappears_where_it_was_saved()
    {
        _store.Saved = [new("a/1", 0, 0, 8, 4), new("b/2", 0, 4, 16, 4)];
        ContributionViewModel a1 = Widget("a", "1");
        WidgetBoardViewModel board = Create(a1);
        Assert.Equal(["a/1"], Keys(board));

        board.Update([a1, Widget("b", "2")]);

        Assert.Equal(["a/1", "b/2"], Keys(board));
        Assert.Equal((0, 4, 16, 4), (board.Items[1].Column, board.Items[1].Row, board.Items[1].Cols, board.Items[1].Rows));
    }

    [Fact]
    public void Remove_hides_the_widget_and_saves()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1"), Widget("b", "2"));

        board.RemoveCommand.Execute(board.Items[0]);

        Assert.Equal(["b/2"], Keys(board));
        Assert.Equal([new WidgetPlacement("b/2", 8, 0, 8, 4)], _store.Saved);
        Assert.Equal(1, _store.SaveCount);
    }

    [Fact]
    public void Removed_widget_stays_removed_when_the_widgets_refresh()
    {
        ContributionViewModel a1 = Widget("a", "1");
        ContributionViewModel b2 = Widget("b", "2");
        WidgetBoardViewModel board = Create(a1, b2);
        board.RemoveCommand.Execute(board.Items[0]);

        board.Update([a1, b2]);

        Assert.Equal(["b/2"], Keys(board));
    }

    [Fact]
    public void Removing_every_widget_shows_the_empty_state()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1"));

        board.RemoveCommand.Execute(board.Items[0]);

        Assert.False(board.HasItems);
        Assert.True(board.ShowEmptyState);
        Assert.Empty(_store.Saved!);
    }

    [Fact]
    public void Move_to_the_same_place_or_of_an_unknown_widget_does_nothing()
    {
        ContributionViewModel a1 = Widget("a", "1");
        WidgetBoardViewModel board = Create(a1, Widget("b", "2"));
        WidgetItemViewModel stranger = new(Widget("c", "3"), new GridSlot(0, 0, 8, 4));

        Assert.False(board.Move(board.Items[0], 0, 0));
        Assert.False(board.Move(stranger, 0, 0));

        Assert.Equal(["a/1", "b/2"], Keys(board));
        Assert.Equal(0, _store.SaveCount);
    }

    [Fact]
    public void Moving_keeps_every_widgets_size()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1"), Widget("b", "2"));
        board.Resize(board.Items[0], 12, 8);

        board.Move(board.Items[0], 4, 0);

        Assert.Equal([new WidgetPlacement("a/1", 4, 0, 12, 8), new WidgetPlacement("b/2", 8, 8, 8, 4)], _store.Saved);
    }

    [Fact]
    public void Resize_changes_the_size_and_saves()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1"));
        WidgetItemViewModel item = board.Items[0];

        Assert.True(board.Resize(item, 12, 8));

        Assert.Equal((12, 8), (item.Cols, item.Rows));
        Assert.Equal("12 × 8", item.SpanLabel);
        Assert.Equal([new WidgetPlacement("a/1", 0, 0, 12, 8)], _store.Saved);
    }

    [Theory]
    [InlineData(0, 0, 4, 4)]
    [InlineData(99, 99, 16, 40)]
    [InlineData(-3, 6, 4, 6)]
    public void Resize_limits_the_size_to_the_board(int cols, int rows, int expectedCols, int expectedRows)
    {
        WidgetBoardViewModel board = Create(Widget("a", "1", tree: Tall()));

        board.Resize(board.Items[0], cols, rows);

        Assert.Equal((expectedCols, expectedRows), (board.Items[0].Cols, board.Items[0].Rows));
    }

    [Fact]
    public void Resizing_to_the_current_size_or_an_unknown_widget_does_nothing()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1"));

        Assert.False(board.Resize(board.Items[0], 8, 4));
        Assert.False(board.Resize(new WidgetItemViewModel(Widget("c", "3"), new GridSlot(0, 0, 8, 4)), 12, 8));

        Assert.Equal(0, _store.SaveCount);
    }

    [Fact]
    public void Size_survives_a_refresh()
    {
        ContributionViewModel a1 = Widget("a", "1");
        WidgetBoardViewModel board = Create(a1);
        board.Resize(board.Items[0], 12, 8);

        board.Update([a1]);

        Assert.Equal((12, 8), (board.Items[0].Cols, board.Items[0].Rows));
    }

    [Fact]
    public void Refresh_keeps_the_same_item_instances()
    {
        ContributionViewModel a1 = Widget("a", "1");
        WidgetBoardViewModel board = Create(a1);
        WidgetItemViewModel item = board.Items[0];

        board.Update([a1]);

        Assert.Same(item, Assert.Single(board.Items));
    }

    [Fact]
    public void Add_appends_a_widget_once_with_its_default_span_and_ignores_unknown_ones()
    {
        ContributionViewModel a1 = Widget("a", "1");
        ContributionViewModel b2 = Widget("b", "2", tree: Tall());
        _store.Saved = [new("a/1", 0, 0, 16, 4)];
        WidgetBoardViewModel board = Create(a1, b2);

        Assert.True(board.Add(b2));
        Assert.False(board.Add(b2));
        Assert.False(board.Add(Widget("c", "3")));

        Assert.Equal(["a/1", "b/2"], Keys(board));
        Assert.Equal([new WidgetPlacement("a/1", 0, 0, 16, 4), new WidgetPlacement("b/2", 0, 4, 8, 8)], _store.Saved);
        Assert.Equal(1, _store.SaveCount);
    }

    [Fact]
    public void Layout_is_loaded_once_and_the_first_change_materializes_the_first_run_layout()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1"), Widget("b", "2"));

        board.Resize(board.Items[1], 8, 8);

        Assert.Equal([new WidgetPlacement("a/1", 0, 0, 8, 4), new WidgetPlacement("b/2", 8, 0, 8, 8)], _store.Saved);
    }

    [Fact]
    public void Edit_mode_applies_to_existing_and_new_items()
    {
        ContributionViewModel a1 = Widget("a", "1");
        ContributionViewModel b2 = Widget("b", "2");
        _store.Saved = [new("a/1", 0, 0, 8, 4)];
        WidgetBoardViewModel board = Create(a1, b2);

        board.ToggleEditCommand.Execute(null);
        board.Add(b2);

        Assert.True(board.IsEditing);
        Assert.All(board.Items, i => Assert.True(i.IsEditing));

        board.ToggleEditCommand.Execute(null);
        Assert.All(board.Items, i => Assert.False(i.IsEditing));
    }

    [Fact]
    public void Save_failure_is_reported_and_the_board_keeps_working()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1"), Widget("b", "2"));
        _store.FailWith = new IOException("disk full");

        board.RemoveCommand.Execute(board.Items[0]);

        Assert.Equal(["b/2"], Keys(board));
        Assert.Contains("disk full", board.LayoutError, StringComparison.Ordinal);

        _store.FailWith = null;
        board.Resize(board.Items[0], 8, 6);
        Assert.Null(board.LayoutError);
    }

    [Fact]
    public void Opening_a_widget_asks_the_shell_for_its_plugin_page()
    {
        WidgetBoardViewModel board = Create(Widget("goals", "widget"), Widget("insights", "widget"));

        board.OpenCommand.Execute(board.Items[1]);

        Assert.Equal(["insights"], _opened);
    }

    [Fact]
    public void Opening_a_widget_does_nothing_in_edit_mode()
    {
        WidgetBoardViewModel board = Create(Widget("goals", "widget"));
        board.ToggleEditCommand.Execute(null);

        board.OpenCommand.Execute(board.Items[0]);
        board.OpenCommand.Execute(null);

        Assert.Empty(_opened);
    }

    [Fact]
    public void Items_expose_the_plugin_icon_and_follow_changes_to_it()
    {
        ContributionViewModel a1 = Widget("a", "1", "M0 0L1 1");
        ContributionViewModel b2 = Widget("b", "2");
        WidgetBoardViewModel board = Create(a1, b2);
        List<string?> changed = [];
        board.Items[1].PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.True(board.Items[0].HasIcon);
        Assert.False(board.Items[1].HasIcon);

        b2.Update(new UiContributionDto("b", "2", "b", UiJson.Serialize(Ui.Card(Ui.Text("2"))), "M0 0L2 2"), b2.Node);

        Assert.True(board.Items[1].HasIcon);
        Assert.Contains(nameof(WidgetItemViewModel.HasIcon), changed);
    }
}

public sealed class WidgetPickerViewModelTests
{
    private readonly InMemoryWidgetLayoutStore _store = new();

    private static ContributionViewModel Widget(string plugin, string id, string title, string? icon = null, UiNode? tree = null)
    {
        UiContributionDto dto = new(plugin, id, title, UiJson.Serialize(tree ?? Ui.Card(Ui.Text(id))), icon);
        Assert.True(ContributionViewModel.TryCreate(dto, out ContributionViewModel? widget));
        return widget;
    }

    private WidgetBoardViewModel Create(params ContributionViewModel[] available)
    {
        WidgetBoardViewModel board = new(_store, new Navigator());
        board.Update(available);
        return board;
    }

    private static string[] Titles(WidgetPickerViewModel picker) => [.. picker.Groups.Select(g => g.Title)];

    [Fact]
    public void Picker_lists_one_rail_item_per_plugin_and_marks_added_widgets()
    {
        ContributionViewModel a1 = Widget("a", "1", "Alpha", "M0 0L1 1");
        ContributionViewModel b2 = Widget("b", "2", "Beta");
        ContributionViewModel a3 = Widget("a", "3", "Alpha");
        _store.Saved = [new("a/1", 0, 0, 8, 4)];
        WidgetBoardViewModel board = Create(a1, b2, a3);

        board.Picker.OpenCommand.Execute(null);

        Assert.True(board.Picker.IsOpen);
        Assert.Equal(["Alpha", "Beta"], Titles(board.Picker));
        WidgetPickerGroup groupA = board.Picker.Groups[0];
        Assert.True(groupA.HasIcon);
        Assert.False(board.Picker.Groups[1].HasIcon);
        Assert.Equal(["a/1", "a/3"], groupA.Entries.Select(e => e.Contribution.Key));
        Assert.True(groupA.Entries[0].IsAdded);
        Assert.False(groupA.Entries[1].IsAdded);
        Assert.False(board.Picker.HasFlyout);
    }

    [Fact]
    public void Previews_use_the_default_span_and_never_exceed_the_maximum_width()
    {
        ContributionViewModel small = Widget("a", "1", "Alpha", tree: Ui.Card(Ui.Stat("Focus today", "30 min")));
        ContributionViewModel tall = Widget("b", "2", "Beta", tree: Ui.Card(
            Ui.Stat("Today", "0 / 3 tasks", "3 to go"),
            Ui.Progress(0, 3),
            Ui.Toggle("t-1", "a", false),
            Ui.Toggle("t-2", "b", false),
            Ui.Toggle("t-3", "c", false)));
        WidgetBoardViewModel board = Create(small, tall);

        board.Picker.OpenCommand.Execute(null);

        WidgetPickerEntry first = board.Picker.Groups[0].Entries[0];
        WidgetPickerEntry second = board.Picker.Groups[1].Entries[0];
        Assert.Equal(["1 × 1", "1 × 2"], [first.SpanLabel, second.SpanLabel]);
        Assert.Equal((WidgetSpans.SlotWidth(1), WidgetSpans.SlotHeight(2)), (second.SlotWidth, second.SlotHeight));
        Assert.All([first, second], e => Assert.True(e.PreviewWidth <= WidgetPickerEntry.MaxPreviewWidth + 0.001));
        Assert.Equal(first.PreviewWidth / first.PreviewHeight, first.SlotWidth / first.SlotHeight, 6);
    }

    [Fact]
    public void Hovering_a_plugin_shows_its_flyout_and_leaving_hides_it_but_keeps_what_it_showed()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1", "Alpha"), Widget("b", "2", "Beta"));
        WidgetPickerViewModel picker = board.Picker;
        picker.OpenCommand.Execute(null);
        WidgetPickerGroup alpha = picker.Groups[0];
        WidgetPickerGroup beta = picker.Groups[1];

        picker.HoveredGroup = alpha;
        Assert.True(picker.HasFlyout);
        Assert.Same(alpha, picker.FlyoutGroup);
        Assert.Equal([true, false], [alpha.IsActive, beta.IsActive]);

        picker.HoveredGroup = beta;
        Assert.Same(beta, picker.FlyoutGroup);
        Assert.Equal([false, true], [alpha.IsActive, beta.IsActive]);

        picker.HoveredGroup = null;
        Assert.False(picker.HasFlyout);
        Assert.Same(beta, picker.FlyoutGroup);
        Assert.Equal([false, false], [alpha.IsActive, beta.IsActive]);
    }

    [Fact]
    public void A_pinned_plugin_keeps_the_flyout_open_and_hovering_another_one_takes_over_until_it_is_left()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1", "Alpha"), Widget("b", "2", "Beta"));
        WidgetPickerViewModel picker = board.Picker;
        picker.OpenCommand.Execute(null);
        WidgetPickerGroup alpha = picker.Groups[0];
        WidgetPickerGroup beta = picker.Groups[1];

        picker.SelectGroupCommand.Execute(alpha);
        Assert.Same(alpha, picker.SelectedGroup);
        Assert.True(picker.HasFlyout);

        picker.HoveredGroup = beta;
        Assert.Same(beta, picker.FlyoutGroup);

        picker.HoveredGroup = null;
        Assert.True(picker.HasFlyout);
        Assert.Same(alpha, picker.FlyoutGroup);

        picker.SelectGroupCommand.Execute(alpha);
        Assert.Null(picker.SelectedGroup);
        Assert.False(picker.HasFlyout);
    }

    [Fact]
    public void Closing_the_rail_clears_hover_and_pin_and_opening_starts_clean()
    {
        WidgetBoardViewModel board = Create(Widget("a", "1", "Alpha"));
        WidgetPickerViewModel picker = board.Picker;
        picker.OpenCommand.Execute(null);
        picker.HoveredGroup = picker.Groups[0];
        picker.SelectGroupCommand.Execute(picker.Groups[0]);

        picker.CloseCommand.Execute(null);

        Assert.False(picker.IsOpen);
        Assert.Null(picker.HoveredGroup);
        Assert.Null(picker.SelectedGroup);
        Assert.False(picker.HasFlyout);
        Assert.False(picker.Groups[0].IsActive);

        picker.OpenCommand.Execute(null);
        Assert.False(picker.HasFlyout);
    }

    [Fact]
    public void Picker_add_adds_the_widget_marks_it_added_and_stays_open()
    {
        ContributionViewModel a1 = Widget("a", "1", "Alpha");
        ContributionViewModel b2 = Widget("b", "2", "Beta");
        _store.Saved = [new("a/1", 0, 0, 8, 4)];
        WidgetBoardViewModel board = Create(a1, b2);
        board.Picker.OpenCommand.Execute(null);

        board.Picker.AddCommand.Execute(board.Picker.Groups[0].Entries[0]);
        Assert.Equal(["a/1"], board.Items.Select(i => i.Contribution.Key));

        WidgetPickerEntry entry = board.Picker.Groups[1].Entries[0];
        board.Picker.AddCommand.Execute(entry);

        Assert.True(board.Picker.IsOpen);
        Assert.Equal(["a/1", "b/2"], board.Items.Select(i => i.Contribution.Key));
        Assert.True(entry.IsAdded);
    }

    [Fact]
    public void Picker_keeps_entries_and_the_hovered_plugin_across_refreshes_and_follows_removals()
    {
        ContributionViewModel a1 = Widget("a", "1", "Alpha");
        ContributionViewModel b2 = Widget("b", "2", "Beta");
        WidgetBoardViewModel board = Create(a1, b2);
        board.Picker.OpenCommand.Execute(null);
        board.Picker.HoveredGroup = board.Picker.Groups[1];
        WidgetPickerEntry entry = board.Picker.Groups[0].Entries[0];
        Assert.True(entry.IsAdded);

        board.Update([a1, b2, Widget("c", "3", "Gamma")]);

        Assert.Same(entry, board.Picker.Groups[0].Entries[0]);
        Assert.Equal(["Alpha", "Beta", "Gamma"], Titles(board.Picker));
        Assert.Equal("Beta", board.Picker.HoveredGroup?.Title);
        Assert.True(board.Picker.HasFlyout);

        board.Update([a1, Widget("c", "3", "Gamma")]);
        Assert.Null(board.Picker.HoveredGroup);
        Assert.False(board.Picker.HasFlyout);

        board.RemoveCommand.Execute(board.Items[0]);
        Assert.False(entry.IsAdded);

        board.Picker.CloseCommand.Execute(null);
        Assert.False(board.Picker.IsOpen);
    }
}
