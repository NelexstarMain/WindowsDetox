using Blocker.UI.Services;

namespace Blocker.UI.Tests;

/// <summary>Layout store that never touches the disk.</summary>
internal sealed class InMemoryWidgetLayoutStore : IWidgetLayoutStore
{
    public IReadOnlyList<WidgetPlacement>? Saved { get; set; }

    public int SaveCount { get; private set; }

    public Exception? FailWith { get; set; }

    public IReadOnlyList<WidgetPlacement>? Load() => Saved;

    public void Save(IReadOnlyList<WidgetPlacement> layout)
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }

        Saved = layout;
        SaveCount++;
    }
}

public sealed class WidgetLayoutStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "widget-store-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_dir, "nested", "widgets.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Missing_file_means_first_run()
    {
        Assert.Null(new WidgetLayoutStore(FilePath).Load());
    }

    [Fact]
    public void Saved_layout_round_trips_in_order_and_creates_the_directory()
    {
        WidgetLayoutStore store = new(FilePath);
        WidgetPlacement[] layout = [new("b/two", 8, 0, 8, 12), new("a/one", 0, 0, 8, 4)];

        store.Save(layout);

        Assert.Equal(layout, new WidgetLayoutStore(FilePath).Load());
        string json = File.ReadAllText(FilePath);
        Assert.Contains("\"width\": 8", json, StringComparison.Ordinal);
        Assert.Contains("\"height\": 12", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Saving_again_replaces_the_previous_layout()
    {
        WidgetLayoutStore store = new(FilePath);
        store.Save([new("a/one", 0, 0, 8, 4), new("a/two", 8, 0, 8, 4)]);

        store.Save([new("a/two", 0, 0, 16, 4)]);

        Assert.Equal([new WidgetPlacement("a/two", 0, 0, 16, 4)], store.Load());
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(FilePath)!, "*.tmp"));
    }

    [Fact]
    public void An_empty_layout_is_kept_distinct_from_a_missing_file()
    {
        WidgetLayoutStore store = new(FilePath);

        store.Save([]);

        Assert.Empty(store.Load()!);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("{\"widgets\": []}")]
    [InlineData("[{\"key\":\"a/one\",\"size\":\"Gigantic\"}]")]
    public void Unreadable_file_is_treated_as_first_run_and_kept_as_a_bad_copy(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);
        WidgetLayoutStore store = new(FilePath);

        Assert.Null(store.Load());
        store.Save([new("a/one", 0, 0, 8, 4)]);

        Assert.Equal(content, File.ReadAllText(FilePath + ".bad"));
        Assert.Equal([new WidgetPlacement("a/one", 0, 0, 8, 4)], store.Load());
    }

    [Fact]
    public void One_invalid_element_is_skipped_and_the_rest_of_the_layout_survives()
    {
        const string content = """[{"key":"a/one"},{"key":"b/two","size":"Gigantic"},5,{"key":"c/three","cols":"wide"},{"key":"d/four","cols":2}]""";
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);

        Assert.Equal([new WidgetPlacement("a/one", 0, 0, 8, 4), new WidgetPlacement("d/four", 0, 4, 16, 4)], new WidgetLayoutStore(FilePath).Load());
        Assert.Equal(content, File.ReadAllText(FilePath + ".bad"));
    }

    [Fact]
    public void A_readable_file_leaves_no_bad_copy()
    {
        WidgetLayoutStore store = new(FilePath);
        store.Save([new("a/one", 0, 0, 8, 4)]);

        store.Load();

        Assert.False(File.Exists(FilePath + ".bad"));
    }

    [Fact]
    public void A_failed_save_leaves_no_temp_file_behind()
    {
        Directory.CreateDirectory(FilePath);   // the final move cannot replace a directory

        Assert.ThrowsAny<Exception>(() => new WidgetLayoutStore(FilePath).Save([new("a/two", 0, 0, 8, 4)]));

        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(FilePath)!, "*.tmp"));
    }

    [Fact]
    public void A_leftover_temp_file_from_a_crash_does_not_block_saving()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath + ".tmp", "half written");
        WidgetLayoutStore store = new(FilePath);

        store.Save([new("a/one", 0, 0, 8, 4)]);

        Assert.Equal([new WidgetPlacement("a/one", 0, 0, 8, 4)], store.Load());
    }

    [Fact]
    public void Blank_and_duplicate_keys_are_dropped_on_load()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """[{"key":"a/one"},{"key":" "},{"key":"a/one","cols":2},{"key":"a/two","cols":2,"rows":2}]""");

        Assert.Equal([new WidgetPlacement("a/one", 0, 0, 8, 4), new WidgetPlacement("a/two", 0, 4, 16, 8)], new WidgetLayoutStore(FilePath).Load());
    }

    [Fact]
    public void Files_from_before_spans_existed_read_small_as_half_the_board_wide_and_wide_as_all_of_it()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """[{"key":"a/one","size":"Small"},{"key":"a/two","size":"Wide"},{"key":"a/three","size":"wide"},{"key":"a/four"}]""");

        Assert.Equal(
            [new WidgetPlacement("a/one", 0, 0, 8, 4), new WidgetPlacement("a/two", 0, 4, 16, 4), new WidgetPlacement("a/three", 0, 8, 16, 4), new WidgetPlacement("a/four", 8, 0, 8, 4)],
            new WidgetLayoutStore(FilePath).Load());
    }

    [Fact]
    public void Explicit_old_spans_win_over_a_legacy_size_and_are_limited_to_the_old_grid()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """[{"key":"a/one","size":"Wide","cols":1,"rows":2},{"key":"a/two","cols":9,"rows":9},{"key":"a/three","cols":0,"rows":-1}]""");

        Assert.Equal(
            [new WidgetPlacement("a/one", 0, 0, 8, 8), new WidgetPlacement("a/two", 0, 8, 16, 12), new WidgetPlacement("a/three", 8, 0, 8, 4)],
            new WidgetLayoutStore(FilePath).Load());
    }
}
