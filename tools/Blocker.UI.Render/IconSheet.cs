using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Blocker.UI.Controls;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;
using Blocker.UI.Views;

namespace Blocker.UI.Render;

/// <summary>Review sheet of the expressive icon set: every icon outline and filled at 24 px and 18 px and a row of icons in coloured circles.</summary>
internal static class IconSheet
{
    public const string Target = "gallery:icons";

    private const int CellColumns = 4;
    private const int CellRows = 9;
    private static readonly IBrush Ink = Frozen("#E7E9E2");
    private static readonly IBrush Muted = Frozen("#8A8F84");

    public static Control Build()
    {
        var root = new StackPanel { Margin = new Thickness(28, 20, 28, 20) };
        root.Children.Add(Heading("Icons: outline and filled at 24 px and 18 px"));
        var cells = new UniformGrid { Columns = CellColumns, Rows = CellRows };
        UiIcon[] icons = Enum.GetValues<UiIcon>();
        for (int index = 0; index < CellColumns * CellRows; index++)
        {
            cells.Children.Add(index < icons.Length ? Cell(icons[index]) : new Border());
        }

        root.Children.Add(cells);
        root.Children.Add(Heading("On tiles"));
        var tiles = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        (string Tile, string Ink)[] palette = [("#333333", "#F0F0F0"), ("#CACACA", "#161616"), ("#454545", "#F2F2F2")];
        UiIcon[] shown = [UiIcon.Clock, UiIcon.Shield, UiIcon.Leaf, UiIcon.Calendar, UiIcon.Chart, UiIcon.Flame, UiIcon.Target, UiIcon.Moon, UiIcon.Trophy];
        for (int index = 0; index < shown.Length; index++)
        {
            (string tile, string ink) = palette[index % palette.Length];
            tiles.Children.Add(Tile(shown[index], index % 2 == 1, Frozen(tile), Frozen(ink)));
        }

        root.Children.Add(tiles);
        root.Children.Add(Heading("Navigation"));
        root.Children.Add(NavigationRow());
        return root;
    }

    private static StackPanel NavigationRow()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (IconArt art in new[] { AppIconArt.Session, AppIconArt.Setup, AppIconArt.Limits, AppIconArt.Plugins, AppIconArt.Settings })
        {
            foreach (bool filled in new[] { false, true })
            {
                row.Children.Add(new LineIcon { Art = art, Filled = filled, Size = 24, Margin = new Thickness(0, 0, 14, 0) });
            }
        }

        TextElement.SetForeground(row, Ink);
        return row;
    }

    private static IBrush Frozen(string hex) => new ImmutableSolidColorBrush(Color.Parse(hex));

    private static TextBlock Heading(string text) => new() { Text = text, Foreground = Ink, FontSize = 16, Margin = new Thickness(0, 14, 0, 8) };

    private static GlyphIcon Glyph(UiIcon icon, bool filled, double size, IBrush brush) =>
        new() { Icon = icon, IsFilled = filled, Size = size, Foreground = brush, Margin = new Thickness(0, 0, 14, 0) };

    private static Control Cell(UiIcon icon)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 6) };
        row.Children.Add(new TextBlock { Text = icon.ToString(), Width = 96, Foreground = Muted, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        foreach ((bool filled, double size) in new[] { (false, 24d), (true, 24d), (false, 18d), (true, 18d) })
        {
            row.Children.Add(Glyph(icon, filled, size, Ink));
        }

        return row;
    }

    private static Control Tile(UiIcon icon, bool filled, IBrush tile, IBrush ink) =>
        new Border
        {
            Width = 48,
            Height = 48,
            CornerRadius = new CornerRadius(24),
            Background = tile,
            Margin = new Thickness(0, 0, 14, 0),
            Child = new GlyphIcon { Icon = icon, IsFilled = filled, Size = 24, Foreground = ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
}
