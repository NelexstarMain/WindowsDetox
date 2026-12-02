using System.Windows;
using System.Windows.Controls;
using Blocker.UI.Sdk;
using SymbolIcon = Wpf.Ui.Controls.SymbolIcon;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Small element helpers used by several node modules.</summary>
internal static class UiVisuals
{
    internal static T Styled<T>(T element, string styleKey)
        where T : FrameworkElement
    {
        element.SetResourceReference(FrameworkElement.StyleProperty, styleKey);
        return element;
    }

    internal static TextBlock Caption(string text, UiTone tone = UiTone.Neutral)
    {
        TextBlock block = Styled(new TextBlock { Text = text }, "Blocker.Text.Caption");
        if (tone != UiTone.Neutral)
        {
            block.SetResourceReference(TextBlock.ForegroundProperty, ToneMap.ForegroundKey(tone));
        }

        return block;
    }

    internal static SymbolIcon Icon(UiIcon icon, double size, string? brushKey = null)
    {
        var symbol = new SymbolIcon { Symbol = UiIconMap.ToSymbol(icon), FontSize = size };
        if (brushKey is not null)
        {
            symbol.SetResourceReference(Wpf.Ui.Controls.IconElement.ForegroundProperty, brushKey);
        }

        return symbol;
    }

    // Stops growing at maxWidth but stays at the left edge: a stretched element with a MaxWidth would be centred.
    internal static Grid LeftFrame(FrameworkElement content, double maxWidth)
    {
        var frame = new Grid();
        frame.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MaxWidth = maxWidth });
        frame.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        frame.Children.Add(content);
        return frame;
    }
}
