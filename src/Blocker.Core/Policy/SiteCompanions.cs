namespace Blocker.Core.Policy;

/// <summary>
/// Hosts that the pages of a well-known site load their scripts, styles and media from. Allowing only <c>google.com</c> would otherwise
/// leave its search box without the scripts from <c>gstatic.com</c>, so typing or sending does nothing.
/// </summary>
public static class SiteCompanions
{
    private static readonly (string Site, string[] Companions)[] Families =
    [
        ("google", ["gstatic.com", "googleapis.com", "googleusercontent.com", "ggpht.com", "gvt1.com", "gvt2.com", "recaptcha.net"]),
        ("youtube.com", ["ytimg.com", "googlevideo.com", "ggpht.com", "gstatic.com", "googleapis.com", "youtube-nocookie.com"]),
        ("github.com", ["githubusercontent.com", "githubassets.com"]),
        ("wikipedia.org", ["wikimedia.org"]),
        ("microsoft.com", ["microsoftonline.com", "msauth.net", "msftauth.net", "live.com"]),
        ("office.com", ["microsoftonline.com", "msauth.net", "msftauth.net", "officeapps.live.com", "office.net"]),
        ("stackoverflow.com", ["sstatic.net"]),
        ("chatgpt.com", ["oaistatic.com", "oaiusercontent.com", "openai.com"]),
        ("claude.ai", ["anthropic.com"]),
    ];

    /// <summary>Returns <paramref name="patterns"/> followed by the companion hosts of every well-known site among them.</summary>
    /// <param name="patterns">Allowed patterns.</param>
    /// <returns>The patterns and their companions, without duplicates.</returns>
    public static IReadOnlyList<DomainPattern> Expand(IEnumerable<DomainPattern> patterns)
    {
        ArgumentNullException.ThrowIfNull(patterns);
        List<DomainPattern> result = [.. patterns];
        HashSet<string> seen = [.. result.Select(static p => p.ToString())];
        foreach (string companion in result.SelectMany(static p => CompanionsOf(p.Host)).ToList())
        {
            if (seen.Add(companion))
            {
                result.Add(DomainPattern.Parse(companion));
            }
        }

        return result;
    }

    private static IEnumerable<string> CompanionsOf(string host)
    {
        string site = host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
        return Families.Where(f => Belongs(site, f.Site)).SelectMany(static f => f.Companions);
    }

    private static bool Belongs(string site, string family) =>
        family.Contains('.', StringComparison.Ordinal) ? site == family : IsCountryVariant(site, family);

    private static bool IsCountryVariant(string site, string brand)
    {
        if (!site.StartsWith(brand + ".", StringComparison.Ordinal))
        {
            return false;
        }

        string[] suffix = site[(brand.Length + 1)..].Split('.');
        return suffix.Length <= 2 && suffix.All(static label => label.Length is >= 2 and <= 3);
    }
}
