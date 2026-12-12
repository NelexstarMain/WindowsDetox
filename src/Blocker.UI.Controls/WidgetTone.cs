using System.Windows;

namespace Blocker.UI.Controls;

/// <summary>The four tones of the visual language; a widget carries one, chosen from its key.</summary>
public enum WidgetTone
{
    /// <summary>No tone: content outside a widget.</summary>
    None,

    /// <summary>Olive, the primary container.</summary>
    Olive,

    /// <summary>Steel, the secondary container.</summary>
    Steel,

    /// <summary>Lavender, the tertiary container.</summary>
    Lavender,

    /// <summary>Neutral, the warm grey container.</summary>
    Neutral,
}

/// <summary>Maps widget keys to tones and tones to their shapes and theme brushes.</summary>
public static class WidgetTones
{
    /// <summary>Identifies the attached <c>BadgeTone</c> property: a <see cref="ShapeBadge"/> that carries it takes the tone's badge look.</summary>
    public static readonly DependencyProperty BadgeToneProperty = DependencyProperty.RegisterAttached(
        "BadgeTone", typeof(WidgetTone), typeof(WidgetTones), new PropertyMetadata(WidgetTone.None, OnBadgeToneChanged));

    private static readonly WidgetTone[] ByHash = [WidgetTone.Olive, WidgetTone.Steel, WidgetTone.Lavender, WidgetTone.Neutral];

    /// <summary>Returns the tone of a widget: a stable FNV-1a hash of its key modulo four.</summary>
    /// <param name="key">The widget key.</param>
    /// <returns>The tone.</returns>
    public static WidgetTone ForKey(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        uint hash = 2166136261;
        foreach (byte value in System.Text.Encoding.UTF8.GetBytes(key))
        {
            hash = (hash ^ value) * 16777619;
        }

        return ByHash[(int)(hash % (uint)ByHash.Length)];
    }

    /// <summary>Returns the shape of the small icon badge of a tone.</summary>
    /// <param name="tone">The tone.</param>
    /// <returns>The shape.</returns>
    public static ExpressiveShape BadgeShape(WidgetTone tone) => tone switch
    {
        WidgetTone.Olive => ExpressiveShape.Cookie9,
        WidgetTone.Steel => ExpressiveShape.Flower,
        WidgetTone.Lavender => ExpressiveShape.SoftBurst,
        _ => ExpressiveShape.Cookie4,
    };

    /// <summary>Returns the shape that holds the hero value of a tone.</summary>
    /// <param name="tone">The tone.</param>
    /// <returns>The shape.</returns>
    public static ExpressiveShape HeroShape(WidgetTone tone) => tone switch
    {
        WidgetTone.Steel => ExpressiveShape.Arch,
        WidgetTone.Lavender => ExpressiveShape.Squircle,
        _ => ExpressiveShape.Pill,
    };

    /// <summary>Returns the theme key of the container brush of a tone.</summary>
    /// <param name="tone">The tone.</param>
    /// <returns>The resource key.</returns>
    public static string ContainerKey(WidgetTone tone) => tone switch
    {
        WidgetTone.Olive => "Blocker.Primary.Container",
        WidgetTone.Steel => "Blocker.Secondary.Container",
        WidgetTone.Lavender => "Blocker.Tertiary.Container",
        _ => "Blocker.Neutral.Container",
    };

    /// <summary>Returns the theme key of the brush for content on the container of a tone.</summary>
    /// <param name="tone">The tone.</param>
    /// <returns>The resource key.</returns>
    public static string OnKey(WidgetTone tone) => tone switch
    {
        WidgetTone.Olive => "Blocker.On.Primary.Container",
        WidgetTone.Steel => "Blocker.On.Secondary.Container",
        WidgetTone.Lavender => "Blocker.On.Tertiary.Container",
        _ => "Blocker.On.Neutral.Container",
    };

    /// <summary>Gets the badge tone of an element.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The tone.</returns>
    public static WidgetTone GetBadgeTone(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (WidgetTone)element.GetValue(BadgeToneProperty);
    }

    /// <summary>Sets the badge tone of an element.</summary>
    /// <param name="element">The element.</param>
    /// <param name="value">The tone.</param>
    public static void SetBadgeTone(DependencyObject element, WidgetTone value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(BadgeToneProperty, value);
    }

    internal static void StyleBadge(ShapeBadge badge, WidgetTone tone) => Style(badge, BadgeShape(tone), tone);

    internal static void StyleHero(ShapeBadge badge, WidgetTone tone) => Style(badge, HeroShape(tone), tone);

    private static void Style(ShapeBadge badge, ExpressiveShape shape, WidgetTone tone)
    {
        badge.Shape = shape;
        badge.SetResourceReference(ShapeBadge.FillProperty, ContainerKey(tone));
        badge.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, OnKey(tone));
    }

    private static void OnBadgeToneChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ShapeBadge badge && e.NewValue is WidgetTone tone)
        {
            StyleBadge(badge, tone);
        }
    }
}
