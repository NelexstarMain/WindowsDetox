using System.Text.Json;

namespace Blocker.Core.Tests.Plugins;

/// <summary>
/// Installs upgrade a bundled plugin only when the shipped manifest has a higher version than the installed one, so pages changed after a
/// release reach existing installs only through a version bump.
/// </summary>
public sealed class BundledPluginUpgradeTests
{
    private static string RepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !File.Exists(Path.Combine(directory, "WindowsDetox.slnx")))
        {
            directory = Path.GetDirectoryName(directory);
        }

        return directory ?? throw new InvalidOperationException("WindowsDetox.slnx was not found above the test output directory.");
    }

    private static Version ManifestVersion(string folder)
    {
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "plugins", folder, "plugin.json")));
        return Version.Parse(manifest.RootElement.GetProperty("version").GetString()!);
    }

    [Theory]
    [InlineData("Calendar", "1.1.0")]
    [InlineData("FocusForest", "1.0.0")]
    [InlineData("FocusInsights", "1.2.0")]
    [InlineData("GoalsTasks", "1.0.1")]
    public void Installs_of_release_1_5_9_receive_the_icon_free_plugin_pages(string folder, string shippedIn159)
    {
        Assert.True(ManifestVersion(folder) > Version.Parse(shippedIn159), $"{folder} still has version {ManifestVersion(folder)}, so 1.5.9 installs keep their old pages.");
    }

    [Fact]
    public void Installs_that_took_the_1_2_0_Forest_from_a_latest_build_receive_the_shop_with_pictures()
    {
        Assert.True(ManifestVersion("FocusForest") > new Version(1, 2, 0), $"FocusForest has version {ManifestVersion("FocusForest")}, so installs with the 1.2.0 latest-build Forest keep the shop without pictures.");
    }
}
