using Blocker.Plugin.Testing;
using Blocker.Sdk;
using Blocker.UI.Sdk;
using FocusForest;

namespace Blocker.Plugin.Testing.Tests;

public sealed class ForestSkyRenderTests
{
    private const string PluginId = "com.windowsdetox.forest";

    private static readonly PluginCapability[] AllCapabilities =
    [
        PluginCapability.SessionEvents,
        PluginCapability.UiPage,
        PluginCapability.UiDashboardWidget,
        PluginCapability.UiSettingsSection,
        PluginCapability.Tick,
    ];

    public static TheoryData<string> SkyKeys => [.. ForestSky.Keys, "sky-cloud-7", "sky-rain-7", "sky-snow-7"];

    [Theory]
    [MemberData(nameof(SkyKeys))]
    public void A_glided_sky_model_stays_inside_the_scene_model_limits_at_every_shift(string key)
    {
        double[] shifts = [-1.2, -1, -0.9, -0.875, -0.5, 0, 0.5, 0.875, 0.9, 1, 1.2];
        foreach (double dx in shifts)
        {
            foreach (double dz in shifts)
            {
                UiSceneModel model = ForestSky.Glided(key, dx, dz);
                UiScene scene = new("s", 2, 2, [model], [new UiSceneItem("forest-sky-0", model.Key, 0, 0)]);

                Assert.True(UiTreeValidator.Validate(Ui.Page("Test", scene)).IsValid, $"{model.Key} (asked for {dx}, {dz}) leaves the model limits");
            }
        }
    }

    [Fact]
    public async Task The_forest_page_renders_when_the_sun_is_drawn_over_a_busy_tile_of_the_empty_forest()
    {
        var ctx = new FakePluginContext(PluginId, AllCapabilities);
        await new ForestPlugin().InitializeAsync(ctx, CancellationToken.None);
        ctx.FakeTime.Advance(TimeSpan.FromMinutes(101));

        UiNode page = await ctx.RenderAsync(ctx.GetExtension<IUiPagePlugin>(), CancellationToken.None);

        Assert.IsType<UiPage>(page);
    }
}
