using Blocker.UI.Services;

namespace Blocker.UI.Tests;

public sealed class WidgetLayoutMigrationTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "widget-migration-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_dir, "widgets.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private IReadOnlyList<WidgetPlacement>? LoadFrom(string json)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, json);
        return new WidgetLayoutStore(FilePath).Load();
    }

    [Fact]
    public void A_layout_saved_with_spans_is_packed_into_cells_in_its_old_order()
    {
        IReadOnlyList<WidgetPlacement>? layout = LoadFrom("""[{"key":"a/1","cols":1,"rows":1},{"key":"b/2","cols":1,"rows":2},{"key":"c/3","cols":2,"rows":1}]""");

        Assert.Equal(
            [new WidgetPlacement("a/1", 0, 0, 8, 4), new WidgetPlacement("b/2", 8, 0, 8, 8), new WidgetPlacement("c/3", 0, 8, 16, 4)],
            layout);
    }

    [Fact]
    public void A_layout_from_before_spans_existed_is_migrated_too()
    {
        IReadOnlyList<WidgetPlacement>? layout = LoadFrom("""[{"key":"a/1","size":"Small"},{"key":"a/2","size":"Wide"},{"key":"a/3"}]""");

        Assert.Equal(
            [new WidgetPlacement("a/1", 0, 0, 8, 4), new WidgetPlacement("a/2", 0, 4, 16, 4), new WidgetPlacement("a/3", 8, 0, 8, 4)],
            layout);
    }

    [Fact]
    public void Migration_keeps_every_widget_even_when_the_old_file_was_long()
    {
        string json = "[" + string.Join(",", Enumerable.Range(0, 30).Select(i => $$"""{"key":"p/{{i}}","cols":{{(i % 2) + 1}},"rows":{{(i % 3) + 1}}}""")) + "]";

        IReadOnlyList<WidgetPlacement> layout = LoadFrom(json)!;

        Assert.Equal(Enumerable.Range(0, 30).Select(i => $"p/{i}"), layout.Select(p => p.Key));
        Assert.All(layout, p => Assert.True(p.Column >= 0 && p.Column + p.Cols <= 16 && p.Row >= 0));
    }

    [Fact]
    public void The_new_format_round_trips_with_cell_positions_and_sizes()
    {
        WidgetLayoutStore store = new(FilePath);
        WidgetPlacement[] layout = [new("b/2", 8, 6, 5, 7), new("a/1", 0, 0, 8, 4)];

        store.Save(layout);

        Assert.Equal(layout, new WidgetLayoutStore(FilePath).Load());
        string json = File.ReadAllText(FilePath);
        Assert.Contains("\"column\": 8", json, StringComparison.Ordinal);
        Assert.Contains("\"width\": 5", json, StringComparison.Ordinal);
        Assert.Contains("\"height\": 7", json, StringComparison.Ordinal);
    }

    [Fact]
    public void A_widget_without_a_position_in_a_new_file_takes_the_first_free_place()
    {
        IReadOnlyList<WidgetPlacement>? layout = LoadFrom("""[{"key":"a/1","column":0,"row":0,"width":8,"height":4},{"key":"b/2","cols":2,"rows":1}]""");

        Assert.Equal([new WidgetPlacement("a/1", 0, 0, 8, 4), new WidgetPlacement("b/2", 0, 4, 16, 4)], layout);
    }

    [Fact]
    public void Overlapping_or_out_of_range_cells_are_repaired_on_load()
    {
        IReadOnlyList<WidgetPlacement>? layout = LoadFrom("""[{"key":"a/1","column":14,"row":0,"width":8,"height":4},{"key":"b/2","column":14,"row":0,"width":8,"height":4}]""");

        Assert.Equal([new WidgetPlacement("a/1", 8, 0, 8, 4), new WidgetPlacement("b/2", 8, 4, 8, 4)], layout);
    }
}
