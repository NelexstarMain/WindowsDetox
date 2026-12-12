using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;
using Blocker.UI.Views;

namespace Blocker.UI.Render;

/// <summary>Review sheet of the expressive icon set: every icon outline and filled at 24 px and 18 px, the navigation icons and a row of icons in coloured circles.</summary>
internal static class IconSheet
{
    public const string Target = "gallery:icons";

    private const int CellColumns = 4;
    private const int CellRows = 9;
    private static readonly Brush Page = Frozen("#0E0F0C");
    private static readonly Brush Ink = Frozen("#E7E9E2");
    private static readonly Brush Muted = Frozen("#8A8F84");

    public static UIElement Build()
    {
        var root = new StackPanel { Margin = new Thickness(28, 20, 28, 20), Background = Page };
        root.Children.Add(Heading("Icons: outline and filled at 24 px and 18 px"));
        var cells = new UniformGrid { Columns = CellColumns, Rows = CellRows };
        UiIcon[] icons = Enum.GetValues<UiIcon>();
        for (int index = 0; index < CellColumns * CellRows; index++)
        {
            cells.Children.Add(index < icons.Length ? Cell(icons[index].ToString(), UiIconMap.ToArt(icons[index])) : new Border());
        }

        root.Children.Add(cells);
        root.Children.Add(Heading("Navigation"));
        var navigation = new WrapPanel();
        foreach ((string name, IconArt art) in new[] { ("Session", AppIconArt.Session), ("Setup", AppIconArt.Setup), ("Limits", AppIconArt.Limits), ("Plugins", AppIconArt.Plugins), ("Settings", AppIconArt.Settings) })
        {
            navigation.Children.Add(Cell(name, art));
        }

        root.Children.Add(navigation);
        root.Children.Add(Heading("On tiles"));
        var tiles = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        (string Tile, string Ink)[] palette = [("#36421F", "#D6E8A1"), ("#2B3744", "#CADBEC"), ("#3C3350", "#DECDF6")];
        UiIcon[] shown = [UiIcon.Clock, UiIcon.Shield, UiIcon.Leaf, UiIcon.Calendar, UiIcon.Chart, UiIcon.Flame, UiIcon.Target, UiIcon.Moon, UiIcon.Trophy];
        for (int index = 0; index < shown.Length; index++)
        {
            (string tile, string ink) = palette[index % palette.Length];
            tiles.Children.Add(Tile(UiIconMap.ToArt(shown[index]), index % 2 == 1, Frozen(tile), Frozen(ink)));
        }

        root.Children.Add(tiles);
        return root;
    }

    private static Brush Frozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private static TextBlock Heading(string text) => new() { Text = text, Foreground = Ink, FontSize = 16, Margin = new Thickness(0, 14, 0, 8) };

    private static FrameworkElement Glyph(IconArt art, bool filled, double size, Brush brush) =>
        new Viewbox
        {
            Width = size,
            Height = size,
            Margin = new Thickness(0, 0, 14, 0),
            Child = new System.Windows.Controls.Canvas { Width = 24, Height = 24, Children = { new System.Windows.Shapes.Path { Data = filled ? art.Filled : art.Outline, Fill = brush } } },
        };

    private static FrameworkElement Cell(string name, IconArt art)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 6) };
        row.Children.Add(new TextBlock { Text = name, Width = 96, Foreground = Muted, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        foreach ((bool filled, double size) in new[] { (false, 24d), (true, 24d), (false, 18d), (true, 18d) })
        {
            row.Children.Add(Glyph(art, filled, size, Ink));
        }

        return row;
    }

    private static FrameworkElement Tile(IconArt art, bool filled, Brush tile, Brush ink) =>
        new Border
        {
            Width = 48,
            Height = 48,
            CornerRadius = new CornerRadius(24),
            Background = tile,
            Margin = new Thickness(0, 0, 14, 0),
            Child = new Viewbox { Width = 24, Height = 24, Child = new System.Windows.Controls.Canvas { Width = 24, Height = 24, Children = { new System.Windows.Shapes.Path { Data = filled ? art.Filled : art.Outline, Fill = ink } } } },
        };
}
