using Blocker.Platform.Windows.Changes;

namespace Blocker.Platform.Windows.Tests.Changes;

[Trait("Category", "WindowsOnly")]
public sealed class RegistryBrowserBlocklistTests
{
    private const string Chrome = @"SOFTWARE\Policies\Google\Chrome";
    private const string Edge = @"SOFTWARE\Policies\Microsoft\Edge";
    private const string Brave = @"SOFTWARE\Policies\BraveSoftware\Brave";
    private const string FirefoxRoot = @"SOFTWARE\Policies\Mozilla\Firefox";
    private const string FirefoxBlock = FirefoxRoot + @"\WebsiteFilter\Block";

    private readonly FakePolicyStore _store = new();

    private RegistryBrowserBlocklist Create() => new(_store, BrowserPolicyPlan.ChromiumRoots, BrowserPolicyPlan.FirefoxRoot);

    private string[] Values(string keyPath) =>
        [.. _store.ValueNames(keyPath).Order(StringComparer.Ordinal).Select(name => $"{name}={_store.Get(keyPath, name)!.Text}")];

    [Fact]
    public void Every_chromium_browser_gets_the_domains_as_numbered_values()
    {
        Create().Apply(["example.com", "news.example.org"]);

        foreach (string root in new[] { Chrome, Edge, Brave })
        {
            Assert.Equal(["1=example.com", "2=news.example.org"], Values(root + @"\URLBlocklist"));
        }
    }

    [Fact]
    public void Firefox_gets_a_match_pattern_for_the_domain_and_one_for_its_subdomains()
    {
        Create().Apply(["example.com", "news.example.org"]);

        Assert.Equal(
            ["1=*://example.com/*", "2=*://*.example.com/*", "3=*://news.example.org/*", "4=*://*.news.example.org/*"],
            Values(FirefoxBlock));
    }

    [Fact]
    public void A_shorter_list_removes_the_surplus_values_and_keeps_the_rest()
    {
        Create().Apply(["a.example.com", "b.example.com", "c.example.com"]);

        Create().Apply(["z.example.com"]);

        Assert.Equal(["1=z.example.com"], Values(Chrome + @"\URLBlocklist"));
        Assert.Equal(["1=*://z.example.com/*", "2=*://*.z.example.com/*"], Values(FirefoxBlock));
    }

    [Fact]
    public void Values_that_are_not_numbered_entries_are_left_alone()
    {
        string chromeList = Chrome + @"\URLBlocklist";
        _store.Seed(chromeList, "NOTE", PolicyValue.String("keep"));
        _store.Seed(chromeList, "7", PolicyValue.String("old.example.com"));

        Create().Apply(["example.com"]);

        Assert.Equal(["1=example.com", "NOTE=keep"], Values(chromeList));
    }

    [Fact]
    public void An_empty_list_removes_every_value_and_the_keys_that_became_empty()
    {
        Create().Apply(["example.com"]);

        Create().Apply([]);

        Assert.False(_store.KeyExists(Chrome + @"\URLBlocklist"));
        Assert.False(_store.KeyExists(Edge + @"\URLBlocklist"));
        Assert.False(_store.KeyExists(Brave + @"\URLBlocklist"));
        Assert.False(_store.KeyExists(FirefoxBlock));
        Assert.False(_store.KeyExists(FirefoxRoot + @"\WebsiteFilter"));
        Assert.True(_store.KeyExists(Chrome));
    }

    [Fact]
    public void An_empty_list_on_a_machine_without_any_policy_changes_nothing()
    {
        Create().Apply([]);

        Assert.False(_store.KeyExists(Chrome));
        Assert.False(_store.KeyExists(FirefoxRoot));
    }

    [Fact]
    public void The_values_of_a_session_plan_are_never_touched()
    {
        string firefoxProxy = FirefoxRoot + @"\Proxy";
        _store.Seed(Chrome, "ProxySettings", PolicyValue.String("{}"));
        _store.Seed(Chrome, "BlockerOwned.ProxySettings", PolicyValue.String("install-1"));
        _store.Seed(Chrome, "QuicAllowed", PolicyValue.DWord(0));
        _store.Seed(firefoxProxy, "Mode", PolicyValue.String("autoConfig"));
        _store.Seed(FirefoxRoot + @"\WebsiteFilter", "Exceptions", PolicyValue.String("keep"));

        Create().Apply(["example.com"]);
        Create().Apply([]);

        Assert.Equal("{}", _store.Get(Chrome, "ProxySettings")!.Text);
        Assert.Equal("install-1", _store.Get(Chrome, "BlockerOwned.ProxySettings")!.Text);
        Assert.Equal(0, _store.Get(Chrome, "QuicAllowed")!.Number);
        Assert.Equal("autoConfig", _store.Get(firefoxProxy, "Mode")!.Text);
        Assert.Equal("keep", _store.Get(FirefoxRoot + @"\WebsiteFilter", "Exceptions")!.Text);
    }

    [Fact]
    public void Applying_the_same_list_again_writes_nothing()
    {
        var store = new CountingPolicyStore(_store);
        var writer = new RegistryBrowserBlocklist(store, BrowserPolicyPlan.ChromiumRoots, BrowserPolicyPlan.FirefoxRoot);
        writer.Apply(["example.com"]);
        int writes = store.Writes;

        writer.Apply(["example.com"]);

        Assert.Equal(writes, store.Writes);
    }

    private sealed class CountingPolicyStore(FakePolicyStore inner) : IRegistryPolicyStore
    {
        public int Writes { get; private set; }

        public int CountExistingSegments(string keyPath) => inner.CountExistingSegments(keyPath);

        public PolicyValue? ReadValue(string keyPath, string name) => inner.ReadValue(keyPath, name);

        public IReadOnlyList<string> ValueNames(string keyPath) => inner.ValueNames(keyPath);

        public void WriteValue(string keyPath, string name, PolicyValue value)
        {
            Writes++;
            inner.WriteValue(keyPath, name, value);
        }

        public void DeleteValue(string keyPath, string name) => inner.DeleteValue(keyPath, name);

        public bool DeleteKeyIfEmpty(string keyPath) => inner.DeleteKeyIfEmpty(keyPath);

        public IReadOnlyList<PolicyMarker> FindMarkers(string rootKeyPath) => inner.FindMarkers(rootKeyPath);
    }
}
