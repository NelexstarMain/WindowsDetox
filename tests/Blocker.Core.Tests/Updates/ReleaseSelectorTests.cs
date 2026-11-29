using Blocker.Core.Updates;

namespace Blocker.Core.Tests.Updates;

public sealed class ReleaseSelectorTests
{
    private static readonly ReleaseVersion Current = new(1, 5, 5);

    [Fact]
    public void A_newer_stable_release_with_both_assets_is_offered()
    {
        ReleaseDecision decision = ReleaseSelector.Select(ReleaseJson.Release("v1.6.0", body: "Calmer banner."), Current);

        UpdateOffer offer = Assert.IsType<UpdateOffer>(decision.Offer);
        Assert.Equal(ReleaseSkip.None, decision.Skip);
        Assert.Equal(new ReleaseVersion(1, 6, 0), offer.Version);
        Assert.Equal("v1.6.0", offer.Tag);
        Assert.Equal("Calmer banner.", offer.Notes);
        Assert.Equal(new Uri(ReleaseJson.Url("v1.6.0", "WindowsDetox-Setup.exe")), offer.Setup.Url);
        Assert.Equal(new Uri(ReleaseJson.Url("v1.6.0", "WindowsDetox-Setup.exe.sha256")), offer.Checksum.Url);
        Assert.Equal(1024, offer.Setup.Size);
    }

    [Fact]
    public void The_rolling_latest_build_release_is_never_offered()
    {
        ReleaseDecision decision = ReleaseSelector.Select(ReleaseJson.Release("latest-build"), Current);

        Assert.Null(decision.Offer);
        Assert.Equal(ReleaseSkip.BuildChannel, decision.Skip);
    }

    [Fact]
    public void Drafts_are_skipped()
    {
        ReleaseDecision decision = ReleaseSelector.Select(ReleaseJson.Release(draft: true), Current);

        Assert.Equal(ReleaseSkip.Draft, decision.Skip);
        Assert.Null(decision.Offer);
    }

    [Fact]
    public void Prereleases_are_skipped()
    {
        ReleaseDecision decision = ReleaseSelector.Select(ReleaseJson.Release(prerelease: true), Current);

        Assert.Equal(ReleaseSkip.Prerelease, decision.Skip);
        Assert.Null(decision.Offer);
    }

    [Theory]
    [InlineData("v1.5.5")]
    [InlineData("v1.5.4")]
    [InlineData("v1.0.0")]
    public void A_release_that_is_not_newer_is_skipped(string tag)
    {
        ReleaseDecision decision = ReleaseSelector.Select(ReleaseJson.Release(tag), Current);

        Assert.Equal(ReleaseSkip.NotNewer, decision.Skip);
        Assert.Null(decision.Offer);
    }

    [Theory]
    [InlineData("nightly")]
    [InlineData("v1.6.0-rc.1")]
    [InlineData("1.6")]
    public void A_tag_that_is_not_a_plain_version_is_skipped(string tag)
    {
        ReleaseDecision decision = ReleaseSelector.Select(ReleaseJson.Release(tag), Current);

        Assert.Equal(ReleaseSkip.UnreadableTag, decision.Skip);
    }

    [Fact]
    public void A_release_without_the_installer_is_skipped()
    {
        Assert.Equal(ReleaseSkip.MissingAssets, ReleaseSelector.Select(ReleaseJson.Release(includeSetup: false), Current).Skip);
    }

    [Fact]
    public void A_release_without_the_checksum_is_skipped()
    {
        Assert.Equal(ReleaseSkip.MissingAssets, ReleaseSelector.Select(ReleaseJson.Release(includeChecksum: false), Current).Skip);
    }

    [Fact]
    public void A_release_without_an_asset_list_is_skipped()
    {
        var release = new GitHubRelease("v1.6.0", false, false, "x", null);

        Assert.Equal(ReleaseSkip.MissingAssets, ReleaseSelector.Select(release, Current).Skip);
    }

    [Theory]
    [InlineData("https://evil.example/NelexstarMain/WindowsDetox/releases/download/v1.6.0/WindowsDetox-Setup.exe")]
    [InlineData("https://github.com.evil.example/NelexstarMain/WindowsDetox/releases/download/v1.6.0/WindowsDetox-Setup.exe")]
    [InlineData("http://github.com/NelexstarMain/WindowsDetox/releases/download/v1.6.0/WindowsDetox-Setup.exe")]
    [InlineData("https://github.com/Someone/Else/releases/download/v1.6.0/WindowsDetox-Setup.exe")]
    [InlineData("https://github.com/NelexstarMain/WindowsDetox/releases/download/v1.5.0/WindowsDetox-Setup.exe")]
    [InlineData("https://github.com/NelexstarMain/WindowsDetox/raw/main/WindowsDetox-Setup.exe")]
    [InlineData("not a url")]
    public void An_installer_link_outside_this_release_is_refused(string url)
    {
        ReleaseDecision decision = ReleaseSelector.Select(ReleaseJson.Release(setupUrl: url), Current);

        Assert.Equal(ReleaseSkip.UntrustedAssetUrl, decision.Skip);
        Assert.Null(decision.Offer);
    }

    [Fact]
    public void A_checksum_link_outside_this_release_is_refused()
    {
        ReleaseDecision decision = ReleaseSelector.Select(ReleaseJson.Release(checksumUrl: "https://evil.example/WindowsDetox-Setup.exe.sha256"), Current);

        Assert.Equal(ReleaseSkip.UntrustedAssetUrl, decision.Skip);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(UpdateSource.MaxSetupBytes + 1)]
    public void An_installer_of_an_implausible_size_is_refused(long size)
    {
        ReleaseDecision decision = ReleaseSelector.Select(ReleaseJson.Release(setupSize: size), Current);

        Assert.Equal(ReleaseSkip.ImplausibleSize, decision.Skip);
    }

    [Fact]
    public void Release_notes_lose_control_characters_and_are_capped()
    {
        string body = "Line one\r\nLine two\u0007\u001b[31m" + new string('x', UpdateSource.MaxNotesLength * 2);

        UpdateOffer offer = Assert.IsType<UpdateOffer>(ReleaseSelector.Select(ReleaseJson.Release(body: body), Current).Offer);

        Assert.StartsWith("Line one\nLine two[31m", offer.Notes, StringComparison.Ordinal);
        Assert.DoesNotContain('\u0007', offer.Notes);
        Assert.DoesNotContain('\u001b', offer.Notes);
        Assert.Equal(UpdateSource.MaxNotesLength, offer.Notes.Length);
    }

    [Fact]
    public void Missing_release_notes_become_an_empty_string()
    {
        UpdateOffer offer = Assert.IsType<UpdateOffer>(ReleaseSelector.Select(ReleaseJson.Release(body: null), Current).Offer);

        Assert.Equal(string.Empty, offer.Notes);
    }
}
