using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Styling;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Small element helpers used by several node modules.</summary>
internal static class UiVisuals
{
    internal static T Styled<T>(T element, string themeKey)
        where T : Control
    {
        BindResource(element, StyledElement.ThemeProperty, themeKey);
        return element;
    }

    /// <summary>Keeps <paramref name="property"/> of <paramref name="element"/> in step with the theme resource <paramref name="key"/>.</summary>
    internal static void BindResource(Control element, AvaloniaProperty property, string key) =>
        _ = element.Bind(property, element.GetResourceObservable(key));

    internal static TextBlock Caption(string text, UiTone tone = UiTone.Neutral)
    {
        TextBlock block = Styled(new TextBlock { Text = text }, "Blocker.Text.Caption");
        if (tone != UiTone.Neutral)
        {
            BindResource(block, TextBlock.ForegroundProperty, ToneMap.ForegroundKey(tone));
        }

        return block;
    }

    internal static GlyphIcon Icon(UiIcon icon, double size, string? brushKey = null)
    {
        var glyph = new GlyphIcon { Icon = icon, Size = size };
        if (brushKey is not null)
        {
            BindResource(glyph, GlyphIcon.ForegroundProperty, brushKey);
        }

        return glyph;
    }

    /// <summary>Gives a card its surface: ink cards switch everything inside them to the dark palette.</summary>
    internal static Control OnSurface(Border card, UiSurface surface)
    {
        if (surface != UiSurface.Paper)
        {
            Glass.SetMaterial(card, surface == UiSurface.Ink ? GlassMaterial.Ink : GlassMaterial.Mist);
            BindResource(card, Border.BackgroundProperty, surface == UiSurface.Ink ? "Blocker.Paper" : "Blocker.Mist");
        }

        return surface == UiSurface.Ink ? new ThemeVariantScope { RequestedThemeVariant = ThemeVariant.Dark, Child = card } : card;
    }

    internal static Grid LeftFrame(Control content, double maxWidth)
    {
        var frame = new Grid();
        frame.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MaxWidth = maxWidth });
        frame.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        frame.Children.Add(content);
        return frame;
    }
}
