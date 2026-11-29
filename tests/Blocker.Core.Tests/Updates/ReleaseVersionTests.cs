using Blocker.Core.Updates;

namespace Blocker.Core.Tests.Updates;

public sealed class ReleaseVersionTests
{
    [Theory]
    [InlineData("1.6.0", 1, 6, 0)]
    [InlineData("v1.6.0", 1, 6, 0)]
    [InlineData("V2.10.31", 2, 10, 31)]
    [InlineData("0.0.1", 0, 0, 1)]
    public void A_stable_tag_parses(string text, int major, int minor, int patch)
    {
        Assert.True(ReleaseVersion.TryParse(text, out ReleaseVersion version));

        Assert.Equal(new ReleaseVersion(major, minor, patch), version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("v")]
    [InlineData("latest-build")]
    [InlineData("1.6")]
    [InlineData("1.6.0.1")]
    [InlineData("1.6.0-beta.1")]
    [InlineData("v1.6.0+abc")]
    [InlineData("1.-6.0")]
    [InlineData("1.6.x")]
    [InlineData("1.6.0 ")]
    [InlineData("99999999999.0.0")]
    public void Anything_but_a_plain_three_part_version_is_rejected(string? text)
    {
        Assert.False(ReleaseVersion.TryParse(text, out _));
    }

    [Theory]
    [InlineData("1.6.0", "1.5.5", true)]
    [InlineData("1.10.0", "1.9.9", true)]
    [InlineData("2.0.0", "1.99.99", true)]
    [InlineData("1.5.6", "1.5.5", true)]
    [InlineData("1.5.5", "1.5.5", false)]
    [InlineData("1.5.4", "1.5.5", false)]
    [InlineData("1.4.99", "1.5.0", false)]
    public void Versions_compare_numerically_per_component(string candidate, string current, bool newer)
    {
        Assert.True(ReleaseVersion.TryParse(candidate, out ReleaseVersion a));
        Assert.True(ReleaseVersion.TryParse(current, out ReleaseVersion b));

        Assert.Equal(newer, a.CompareTo(b) > 0);
    }

    [Fact]
    public void The_assembly_version_drops_the_revision()
    {
        Assert.Equal(new ReleaseVersion(1, 5, 5), ReleaseVersion.FromAssemblyVersion(new Version(1, 5, 5, 0)));
    }

    [Fact]
    public void The_text_form_has_three_parts_and_no_prefix()
    {
        Assert.Equal("1.6.0", new ReleaseVersion(1, 6, 0).ToString());
    }
}
