using System.Text.Json;
using System.Text.Json.Serialization;
using Blocker.Plugin.Testing;
using Blocker.Sdk.Storage;

namespace Blocker.SDK.Tests;

public sealed class VersionedJsonDocumentTests
{
    private const string Key = "data";
    private const string UnreadableKey = "data-unreadable";

    private readonly InMemoryPluginStorage _storage = new();

    private static VersionedJsonDocumentOptions<Sample> Options(string? versionProperty = null, Func<string, string>? format = null, int maxUnreadable = 64 * 1024) =>
        new()
        {
            Key = Key,
            UnreadableKey = UnreadableKey,
            CurrentVersion = Sample.CurrentVersion,
            VersionOf = s => s.Version,
            Json = new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault },
            VersionProperty = versionProperty,
            FormatUnreadableCopy = format,
            MaxUnreadableChars = maxUnreadable,
        };

    private VersionedJsonDocument<Sample> Create(string? versionProperty = null, Func<string, string>? format = null, int maxUnreadable = 64 * 1024) =>
        new(_storage, Options(versionProperty, format, maxUnreadable));

    [Fact]
    public async Task Missing_document_loads_as_nothing_and_stays_writable()
    {
        VersionedJsonDocument<Sample> document = Create();

        VersionedJsonLoad<Sample> load = await document.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Null(load.Value);
        Assert.False(load.ReadOnly);
        Assert.False(load.Unreadable);
        Assert.Null(load.Problem);
        Assert.False(document.ReadOnly);
    }

    [Fact]
    public async Task Saved_document_loads_back_unchanged()
    {
        VersionedJsonDocument<Sample> document = Create();
        string json = document.Serialize(new Sample { Version = Sample.CurrentVersion, Name = "forest" });

        Assert.True(await document.WriteAsync(json, TestContext.Current.CancellationToken));
        VersionedJsonLoad<Sample> load = await Create().LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal("forest", load.Value?.Name);
        Assert.False(load.ReadOnly);
        Assert.Null(load.Problem);
        Assert.Equal("""{"v":1,"name":"forest"}""", await _storage.ReadAsync(Key, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Newer_version_is_returned_read_only_and_never_overwritten()
    {
        const string stored = """{"v":2,"name":"from the future"}""";
        await _storage.WriteAsync(Key, stored, TestContext.Current.CancellationToken);
        VersionedJsonDocument<Sample> document = Create();

        VersionedJsonLoad<Sample> load = await document.LoadAsync(TestContext.Current.CancellationToken);
        bool written = await document.WriteAsync("""{"v":1}""", TestContext.Current.CancellationToken);

        Assert.True(load.ReadOnly);
        Assert.True(document.ReadOnly);
        Assert.NotNull(load.Problem);
        Assert.Equal("from the future", load.Value?.Name);
        Assert.False(written);
        Assert.Equal(stored, await _storage.ReadAsync(Key, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Corrupt_json_starts_empty_and_keeps_a_copy_under_the_unreadable_key()
    {
        await _storage.WriteAsync(Key, "{ not json", TestContext.Current.CancellationToken);
        VersionedJsonDocument<Sample> document = Create();

        VersionedJsonLoad<Sample> load = await document.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Null(load.Value);
        Assert.True(load.Unreadable);
        Assert.False(load.ReadOnly);
        Assert.NotNull(load.Problem);
        Assert.Equal("{ not json", await _storage.ReadAsync(UnreadableKey, TestContext.Current.CancellationToken));
        Assert.True(await document.WriteAsync("""{"v":1}""", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Only_the_first_unreadable_copy_is_kept_and_it_is_truncated()
    {
        await _storage.WriteAsync(Key, "{ first and long", TestContext.Current.CancellationToken);
        _ = await Create(maxUnreadable: 7).LoadAsync(TestContext.Current.CancellationToken);
        await _storage.WriteAsync(Key, "{ second", TestContext.Current.CancellationToken);

        _ = await Create(maxUnreadable: 7).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal("{ first", await _storage.ReadAsync(UnreadableKey, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Custom_copy_format_replaces_the_earlier_copy_every_time()
    {
        await _storage.WriteAsync(Key, "{ one", TestContext.Current.CancellationToken);
        _ = await Create(format: raw => "1\n" + raw).LoadAsync(TestContext.Current.CancellationToken);
        await _storage.WriteAsync(Key, "{ two", TestContext.Current.CancellationToken);

        _ = await Create(format: raw => "2\n" + raw).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal("2\n{ two", await _storage.ReadAsync(UnreadableKey, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Literal_null_document_is_unreadable()
    {
        await _storage.WriteAsync(Key, "null", TestContext.Current.CancellationToken);

        VersionedJsonLoad<Sample> load = await Create().LoadAsync(TestContext.Current.CancellationToken);

        Assert.True(load.Unreadable);
        Assert.Null(load.Value);
    }

    [Fact]
    public async Task Unparsable_document_with_a_newer_version_property_is_read_only_and_not_copied()
    {
        const string stored = """{"v":9,"name":42}""";
        await _storage.WriteAsync(Key, stored, TestContext.Current.CancellationToken);
        VersionedJsonDocument<Sample> document = Create(versionProperty: "v");

        VersionedJsonLoad<Sample> load = await document.LoadAsync(TestContext.Current.CancellationToken);

        Assert.True(load.ReadOnly);
        Assert.False(load.Unreadable);
        Assert.Null(load.Value);
        Assert.Null(await _storage.ReadAsync(UnreadableKey, TestContext.Current.CancellationToken));
        Assert.False(await document.WriteAsync("""{"v":1}""", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Failure_to_keep_the_copy_is_reported_and_loading_still_succeeds()
    {
        InMemoryPluginStorage tiny = new(quotaBytes: 64);
        await tiny.WriteAsync(Key, "{ " + new string('x', 30), TestContext.Current.CancellationToken);
        VersionedJsonDocument<Sample> document = new(tiny, Options());

        VersionedJsonLoad<Sample> load = await document.LoadAsync(TestContext.Current.CancellationToken);

        Assert.True(load.Unreadable);
        Assert.NotNull(load.KeepFailure);
    }

    [Fact]
    public async Task Storage_failure_while_writing_surfaces_to_the_caller()
    {
        VersionedJsonDocument<Sample> document = new(new InMemoryPluginStorage(quotaBytes: 16), Options());

        _ = await Assert.ThrowsAsync<PluginStorageException>(async () =>
            await document.WriteAsync(new string('x', 100), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Storage_failure_while_reading_surfaces_to_the_caller()
    {
        VersionedJsonDocument<Sample> document = new(new ThrowingStorage(), Options());

        _ = await Assert.ThrowsAsync<PluginStorageException>(async () => await document.LoadAsync(TestContext.Current.CancellationToken));
    }

    private sealed class Sample
    {
        public const int CurrentVersion = 1;

        [JsonPropertyName("v")]
        public int Version { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }

    private sealed class ThrowingStorage : IPluginStorage
    {
        public long QuotaBytes => 0;

        public ValueTask<string?> ReadAsync(string key, CancellationToken cancellationToken = default) => throw new PluginStorageException("read failed");

        public ValueTask WriteAsync(string key, string value, CancellationToken cancellationToken = default) => throw new PluginStorageException("write failed");

        public ValueTask<bool> DeleteAsync(string key, CancellationToken cancellationToken = default) => throw new PluginStorageException("delete failed");

        public ValueTask<IReadOnlyList<string>> ListKeysAsync(string? prefix = null, CancellationToken cancellationToken = default) => throw new PluginStorageException("list failed");
    }
}
