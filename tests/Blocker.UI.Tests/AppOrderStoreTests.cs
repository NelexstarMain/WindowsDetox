using Blocker.UI.Services;

namespace Blocker.UI.Tests;

internal sealed class InMemoryAppOrderStore : IAppOrderStore
{
    public IReadOnlyList<string>? Saved { get; set; }

    public int SaveCount { get; private set; }

    public IReadOnlyList<string> Load() => Saved ?? [];

    public void Save(IReadOnlyList<string> keys)
    {
        Saved = keys;
        SaveCount++;
    }
}

public sealed class AppOrderStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "app-order-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_dir, "app-order.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void A_missing_file_loads_as_an_empty_order() =>
        Assert.Empty(new AppOrderStore(FilePath).Load());

    [Fact]
    public void A_saved_order_loads_back_unchanged()
    {
        AppOrderStore store = new(FilePath);

        store.Save(["b", "a", "c"]);

        Assert.Equal(["b", "a", "c"], new AppOrderStore(FilePath).Load());
    }

    [Fact]
    public void A_corrupt_file_loads_as_an_empty_order()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "{ not a list");

        Assert.Empty(new AppOrderStore(FilePath).Load());
    }
}
