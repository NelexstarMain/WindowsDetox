using Blocker.Contracts;

namespace Blocker.UI.ViewModels;

/// <summary>One website of the App limits list: its domain and, once saved, its rule. A website that was only added has no rule yet.</summary>
/// <param name="domain">The normalized domain.</param>
/// <param name="rule">The stored rule, or <see langword="null"/> for a website that was not saved yet.</param>
internal sealed class SiteLimitItemViewModel(string domain, SiteRuleDto? rule)
{
    /// <summary>Gets the domain; the block covers it and every subdomain.</summary>
    public string Domain { get; } = domain;

    /// <summary>Gets or sets the stored rule; <see langword="null"/> while the website is only added.</summary>
    public SiteRuleDto? Rule { get; set; } = rule;
}
