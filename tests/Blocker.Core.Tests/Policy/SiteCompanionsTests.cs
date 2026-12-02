using Blocker.Core.Policy;

namespace Blocker.Core.Tests.Policy;

public sealed class SiteCompanionsTests
{
    [Theory]
    [InlineData("google.com", "www.gstatic.com")]
    [InlineData("google.com", "fonts.googleapis.com")]
    [InlineData("google.com", "lh3.googleusercontent.com")]
    [InlineData("www.google.pl", "ssl.gstatic.com")]
    [InlineData("*.google.co.uk", "apis.googleapis.com")]
    [InlineData("youtube.com", "i.ytimg.com")]
    [InlineData("youtube.com", "rr1---sn-abc.googlevideo.com")]
    [InlineData("github.com", "avatars.githubusercontent.com")]
    [InlineData("github.com", "github.githubassets.com")]
    public void Allowing_a_site_allows_the_hosts_its_pages_load_from(string allowed, string companion)
    {
        DomainMatcher matcher = new(SiteCompanions.Expand([DomainPattern.Parse(allowed)]));

        Assert.True(matcher.IsAllowed(companion));
    }

    [Theory]
    [InlineData("example.com", "www.gstatic.com")]
    [InlineData("google.evil.com", "www.gstatic.com")]
    [InlineData("notgoogle.com", "fonts.googleapis.com")]
    [InlineData("gstatic.com", "www.google.com")]
    public void Unrelated_sites_gain_nothing(string allowed, string host)
    {
        DomainMatcher matcher = new(SiteCompanions.Expand([DomainPattern.Parse(allowed)]));

        Assert.False(matcher.IsAllowed(host));
    }

    [Fact]
    public void Expanding_keeps_the_allowed_patterns()
    {
        IReadOnlyList<DomainPattern> expanded = SiteCompanions.Expand([DomainPattern.Parse("example.com")]);

        Assert.Equal(["example.com"], expanded.Select(static p => p.ToString()));
    }
}
