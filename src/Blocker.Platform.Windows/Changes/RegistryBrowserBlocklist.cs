using Blocker.Core.Ports;
using Microsoft.Win32;

namespace Blocker.Platform.Windows.Changes;

/// <summary>
/// <see cref="IBrowserBlocklist"/> over the browser policies in HKLM. Chromium browsers (Chrome, Edge, Brave) read the list <c>URLBlocklist</c> below their
/// policy root, whose entry <c>example.com</c> covers the domain and its subdomains; Firefox reads <c>WebsiteFilter\Block</c> and needs match patterns, so
/// each domain becomes <c>*://example.com/*</c> and <c>*://*.example.com/*</c>. The entries are the numbered values <c>1</c> to <c>n</c> of those keys.
/// Applying a shorter list removes the surplus numbered values, an empty list removes them all and the keys that become empty. Nothing outside those
/// keys is touched, so the policies of a session stay as they are.
/// </summary>
public sealed class RegistryBrowserBlocklist : IBrowserBlocklist
{
    private const string ChromiumListKey = "URLBlocklist";
    private const string FirefoxFilterKey = "WebsiteFilter";
    private const string FirefoxBlockKey = "Block";

    private readonly IRegistryPolicyStore _store;
    private readonly string[] _chromiumLists;
    private readonly string _firefoxFilter;

    /// <summary>Creates the writer over the browser policy roots of HKLM.</summary>
    public RegistryBrowserBlocklist()
        : this(new RegistryPolicyStore(RegistryHive.LocalMachine), BrowserPolicyPlan.ChromiumRoots, BrowserPolicyPlan.FirefoxRoot)
    {
    }

    internal RegistryBrowserBlocklist(IRegistryPolicyStore store, IEnumerable<string> chromiumRoots, string firefoxRoot)
    {
        _store = store;
        _chromiumLists = [.. chromiumRoots.Select(static root => $@"{root}\{ChromiumListKey}")];
        _firefoxFilter = $@"{firefoxRoot}\{FirefoxFilterKey}";
    }

    /// <inheritdoc />
    public void Apply(IReadOnlyList<string> domains)
    {
        ArgumentNullException.ThrowIfNull(domains);
        foreach (string list in _chromiumLists)
        {
            Sync(list, domains);
        }

        Sync($@"{_firefoxFilter}\{FirefoxBlockKey}", [.. domains.SelectMany(static d => (string[])[$"*://{d}/*", $"*://*.{d}/*"])]);
        _ = _store.DeleteKeyIfEmpty(_firefoxFilter);
    }

    private void Sync(string keyPath, IReadOnlyList<string> entries)
    {
        for (int index = 0; index < entries.Count; index++)
        {
            string name = (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (_store.ReadValue(keyPath, name) is not { Kind: RegistryValueKind.String, Text: { } current } || current != entries[index])
            {
                _store.WriteValue(keyPath, name, PolicyValue.String(entries[index]));
            }
        }

        foreach (string name in _store.ValueNames(keyPath))
        {
            if (int.TryParse(name, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number) && number > entries.Count)
            {
                _store.DeleteValue(keyPath, name);
            }
        }

        if (entries.Count == 0)
        {
            _ = _store.DeleteKeyIfEmpty(keyPath);
        }
    }
}
