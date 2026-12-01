using Blocker.UI.Sdk;

namespace Blocker.SDK.Tests;

public class StatTileIconTests
{
    [Theory]
    [InlineData(UiIcon.Shield)]
    [InlineData(UiIcon.Flame)]
    [InlineData(UiIcon.Leaf)]
    [InlineData(UiIcon.Target)]
    [InlineData(UiIcon.Star)]
    public void Stat_tile_built_by_factory_carries_no_icon(UiIcon requested)
    {
        UiStatTile tile = Ui.Stat("Streak", "4", "Days in a row", UiTone.Success, requested);

        Assert.Null(tile.Icon);
    }
}
