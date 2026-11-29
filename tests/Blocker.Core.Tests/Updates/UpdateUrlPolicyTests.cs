using Blocker.Core.Updates;

namespace Blocker.Core.Tests.Updates;

public sealed class UpdateUrlPolicyTests
{
    [Theory]
    [InlineData("https://github.com/NelexstarMain/WindowsDetox/releases/download/v1.6.0/WindowsDetox-Setup.exe", true)]
    [InlineData("https://GitHub.com/NelexstarMain/WindowsDetox/releases/download/v1.6.0/WindowsDetox-Setup.exe", true)]
    [InlineData("http://github.com/NelexstarMain/WindowsDetox/releases/download/v1.6.0/WindowsDetox-Setup.exe", false)]
    [InlineData("https://github.com:8443/NelexstarMain/WindowsDetox/releases/download/v1.6.0/WindowsDetox-Setup.exe", false)]
    [InlineData("https://user@github.com/NelexstarMain/WindowsDetox/releases/download/v1.6.0/WindowsDetox-Setup.exe", false)]
    [InlineData("https://github.com/NelexstarMain/WindowsDetox/releases/download/v1.6.0/WindowsDetox-Setup.exe?x=1", false)]
    [InlineData("https://github.com/NelexstarMain/WindowsDetox/releases/download/v1.6.0/other.exe", false)]
    [InlineData("https://github.com/nelexstarmain/windowsdetox/releases/download/v1.6.0/WindowsDetox-Setup.exe", false)]
    [InlineData("https://objects.githubusercontent.com/NelexstarMain/WindowsDetox/releases/download/v1.6.0/WindowsDetox-Setup.exe", false)]
    public void An_asset_link_must_name_this_repository_release_and_file(string url, bool expected)
    {
        Assert.Equal(expected, UpdateUrlPolicy.IsReleaseAsset(new Uri(url), "v1.6.0", "WindowsDetox-Setup.exe"));
    }

    [Theory]
    [InlineData("https://github.com/NelexstarMain/WindowsDetox/releases/download/v1.6.0/WindowsDetox-Setup.exe", true)]
    [InlineData("https://objects.githubusercontent.com/github-production-release-asset/1/2?sig=abc", true)]
    [InlineData("https://release-assets.githubusercontent.com/github-production-release-asset/1/2?sig=abc", true)]
    [InlineData("https://githubusercontent.com/x", false)]
    [InlineData("https://evil.githubusercontent.com/x", false)]
    [InlineData("https://objects.githubusercontent.com.evil.example/x", false)]
    [InlineData("https://github.com.evil.example/x", false)]
    [InlineData("https://notgithub.com/x", false)]
    [InlineData("http://objects.githubusercontent.com/x", false)]
    [InlineData("https://objects.githubusercontent.com:444/x", false)]
    [InlineData("https://user:pw@objects.githubusercontent.com/x", false)]
    [InlineData("ftp://github.com/x", false)]
    public void A_download_hop_may_only_visit_github_hosts_over_https(string url, bool expected)
    {
        Assert.Equal(expected, UpdateUrlPolicy.IsAllowedDownloadHop(new Uri(url)));
    }
}
