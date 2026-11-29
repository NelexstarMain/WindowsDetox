using Blocker.Core.Feedback;

namespace Blocker.Core.Tests.Feedback;

public sealed class WindowsVersionTextTests
{
    [Theory]
    [InlineData("10.0.26100.4061", "Windows 11 (10.0.26100)")]
    [InlineData("10.0.22000.0", "Windows 11 (10.0.22000)")]
    [InlineData("10.0.19045.5000", "Windows 10 (10.0.19045)")]
    [InlineData("10.0.21999.0", "Windows 10 (10.0.21999)")]
    [InlineData("6.1.7601.0", "Windows 6.1.7601")]
    public void The_version_is_named_by_its_build_number(string version, string expected)
    {
        Assert.Equal(expected, WindowsVersionText.Describe(Version.Parse(version)));
    }

    [Fact]
    public void A_version_without_a_build_still_gets_a_readable_text()
    {
        Assert.Equal("Windows 10.0", WindowsVersionText.Describe(new Version(10, 0)));
    }
}
