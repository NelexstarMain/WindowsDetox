namespace Blocker.UI.Controls.Tests;

public sealed class WidgetTonesTests
{
    [Theory]
    [InlineData("a", WidgetTone.Olive)]
    [InlineData("foobar", WidgetTone.Olive)]
    [InlineData("com.windowsdetox.calendar/next", WidgetTone.Steel)]
    [InlineData("com.windowsdetox.calendar/month", WidgetTone.Lavender)]
    [InlineData("com.windowsdetox.insights/focus", WidgetTone.Neutral)]
    public void Tone_is_the_fnv1a_hash_of_the_key_modulo_four(string key, WidgetTone expected)
    {
        Assert.Equal(expected, WidgetTones.ForKey(key));
    }

    [Fact]
    public void Tone_of_a_key_never_changes_between_calls()
    {
        Assert.Equal(WidgetTones.ForKey("com.windowsdetox.goals/tasks"), WidgetTones.ForKey("com.windowsdetox.goals/tasks"));
    }

    [Theory]
    [InlineData(WidgetTone.Olive, ExpressiveShape.Cookie9, ExpressiveShape.Pill, "Blocker.Primary.Container", "Blocker.On.Primary.Container")]
    [InlineData(WidgetTone.Steel, ExpressiveShape.Flower, ExpressiveShape.Arch, "Blocker.Secondary.Container", "Blocker.On.Secondary.Container")]
    [InlineData(WidgetTone.Lavender, ExpressiveShape.SoftBurst, ExpressiveShape.Squircle, "Blocker.Tertiary.Container", "Blocker.On.Tertiary.Container")]
    [InlineData(WidgetTone.Neutral, ExpressiveShape.Cookie4, ExpressiveShape.Pill, "Blocker.Neutral.Container", "Blocker.On.Neutral.Container")]
    public void Tone_carries_its_shapes_and_brushes(WidgetTone tone, ExpressiveShape badge, ExpressiveShape hero, string container, string on)
    {
        Assert.Equal(badge, WidgetTones.BadgeShape(tone));
        Assert.Equal(hero, WidgetTones.HeroShape(tone));
        Assert.Equal(container, WidgetTones.ContainerKey(tone));
        Assert.Equal(on, WidgetTones.OnKey(tone));
    }
}
