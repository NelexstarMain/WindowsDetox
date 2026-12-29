using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Path = Avalonia.Controls.Shapes.Path;
using Avalonia.Layout;
using Avalonia.Media;
using Blocker.UI.Sdk;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Text, stat tiles, progress bars and glyphs: the read-only content nodes.</summary>
internal static class TextVisuals
{
    private const double HeroHeight = 56;
    private const double FigureHeight = 40;
    private const double HeroOpticalInset = -4;

    internal static Control BuildText(UiVisualBuilder owner, UiText text)
    {
        TextBlock block = Styled(new TextBlock { Text = text.Text, TextTrimming = TextTrimming.CharacterEllipsis }, ToneMap.TextStyleKey(text.Style));
        FitStackPanel.SetKeepWithNext(block, owner.Flat && text.Style == UiTextStyle.Caption);
        if (text.Tone != UiTone.Neutral)
        {
            BindResource(block, TextBlock.ForegroundProperty, ToneMap.ForegroundKey(text.Tone));
        }

        return block;
    }

    internal static Control BuildStatTile(UiVisualBuilder owner, UiStatTile tile, bool insideCard)
    {
        bool hero = owner.TakeHeroSlot();
        return TileSurface(owner, tile, insideCard, hero ? BuildHeroStat(owner, tile, "Blocker.Text.Hero", HeroHeight) : BuildCompactStat(tile));
    }

    /// <summary>One of a row of equal tiles: every value has the same, large size.</summary>
    internal static Control BuildFigureTile(UiVisualBuilder owner, UiStatTile tile, bool insideCard) =>
        TileSurface(owner, tile, insideCard, BuildHeroStat(owner, tile, "Blocker.Text.Figure", FigureHeight));

    private static Control TileSurface(UiVisualBuilder owner, UiStatTile tile, bool insideCard, Control body)
    {
        string name = tile.Label.Length > 0 ? tile.Label + ": " + tile.Value : tile.Value;
        if (owner.Flat)
        {
            AutomationProperties.SetName(body, name);
            return body;
        }

        var border = Styled(new Border { Child = body }, insideCard ? "Blocker.InsetBorder" : "Blocker.Panel");
        AutomationProperties.SetName(border, name);
        return border;
    }

    private static StackPanel BuildHeroStat(UiVisualBuilder owner, UiStatTile tile, string valueStyle, double height)
    {
        bool labelled = tile.Label.Length > 0;
        var stack = new StackPanel();
        if (labelled)
        {
            stack.Children.Add(StatLabel(tile));
        }

        (string figures, string? unit) = HeroNumber.Split(tile.Value);
        RollingText value = owner.KeepValue(tile.Label, () => HeroValue(valueStyle));
        value.Text = figures;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, labelled ? 8 : 0, 0, 0), Height = height };
        row.Children.Add(value);
        if (unit is not null)
        {
            TextBlock unitText = Styled(new TextBlock { Text = unit, Margin = new Thickness(6, 0, 0, 5), VerticalAlignment = VerticalAlignment.Bottom }, "Blocker.Text.Subtitle");
            row.Children.Add(unitText);
        }

        stack.Children.Add(row);

        if (!string.IsNullOrEmpty(tile.Caption))
        {
            TextBlock caption = Styled(new TextBlock { Text = tile.Caption, Margin = new Thickness(0, 8, 0, 0) }, "Blocker.Text.Subtitle");
            caption.TextTrimming = TextTrimming.CharacterEllipsis;
            stack.Children.Add(caption);
        }

        return stack;
    }

    private static RollingText HeroValue(string style)
    {
        var value = new RollingText { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(HeroOpticalInset, 0, 0, 0) };
        BindResource(value, RollingText.TextStyleProperty, style);
        return value;
    }

    private static StackPanel BuildCompactStat(UiStatTile tile)
    {
        var stack = new StackPanel();
        stack.Children.Add(StatLabel(tile));

        TextBlock value = Styled(new TextBlock { Text = tile.Value, Margin = new Thickness(0, 2, 0, 0) }, "Blocker.Text.CardTitle");
        value.TextTrimming = TextTrimming.CharacterEllipsis;
        stack.Children.Add(value);

        if (!string.IsNullOrEmpty(tile.Caption))
        {
            TextBlock caption = Caption(tile.Caption);
            caption.Margin = new Thickness(0, 2, 0, 0);
            BindResource(caption, TextBlock.ForegroundProperty, "Blocker.Text.Muted");
            stack.Children.Add(caption);
        }

        return stack;
    }

    private static Grid StatLabel(UiStatTile tile)
    {
        var labelRow = new Grid();
        labelRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        labelRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        labelRow.Children.Add(Caption(tile.Label));
        if (tile.Icon is { } icon)
        {
            GlyphIcon symbol = Icon(icon, 16, "Blocker.Text.Muted");
            Grid.SetColumn(symbol, 1);
            symbol.Margin = new Thickness(8, 0, 0, 0);
            labelRow.Children.Add(symbol);
        }

        return labelRow;
    }

    internal static Control BuildProgress(UiProgress progress, bool animate = false)
    {
        double ratio = ChartScale.Ratio(progress.Value, progress.Maximum);
        var stack = new StackPanel();

        if (!string.IsNullOrEmpty(progress.Label))
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(Caption(progress.Label));
            TextBlock percent = Styled(new TextBlock { Text = (ratio * 100).ToString("0", CultureInfo.InvariantCulture) + "%" }, "Blocker.Text.MonoSmall");
            BindResource(percent, TextBlock.ForegroundProperty, "Blocker.Text.Secondary");
            Grid.SetColumn(percent, 1);
            row.Children.Add(percent);
            row.Margin = new Thickness(0, 0, 0, 8);
            stack.Children.Add(row);
        }

        ProgressBar bar = Styled(new ProgressBar { Maximum = 100, Value = ratio * 100 }, "Blocker.ProgressBar");
        if (progress.Tone is not (UiTone.Neutral or UiTone.Accent))
        {
            BindResource(bar, ProgressBar.ForegroundProperty, ToneMap.FillKey(progress.Tone));
        }

        RevealProgress(bar, ratio * 100, animate);
        stack.Children.Add(bar);

        AutomationProperties.SetName(stack, progress.Label ?? "Progress");
        AutomationProperties.SetHelpText(stack, (ratio * 100).ToString("0", CultureInfo.InvariantCulture) + " percent");
        return stack;
    }

    private static void RevealProgress(ProgressBar bar, double target, bool animate)
    {
        if (!animate || !Motion.Enabled || target <= 0)
        {
            return;
        }

        bar.Value = 0;
        ChartReveal.WhenAttached(bar, () => TurnProgress(bar, 0, target));
    }

    /// <summary>Lets a bar run from <paramref name="from"/> to <paramref name="to"/>; reaching the end makes it swell once.</summary>
    internal static void TurnProgress(ProgressBar bar, double from, double to)
    {
        if (!Motion.Enabled || from == to)
        {
            return;
        }

        Motion.Stop(bar, ProgressBar.ValueProperty);
        bar.Value = from;
        _ = Motion.Follow(bar, ProgressBar.ValueProperty, to, MotionSpring.Fluid);
        if (to >= 100 && from < 100)
        {
            var swell = new ScaleTransform(1, 1);
            bar.RenderTransform = swell;
            _ = Motion.Tween(swell, ScaleTransform.ScaleYProperty, 1, 1.8, TimeSpan.FromMilliseconds(360), t => Math.Sin(Math.PI * t) * (1 - (t / 3)), delay: TimeSpan.FromMilliseconds(220));
        }
    }

    internal static Control BuildGlyph(UiGlyph glyph)
    {
        Geometry geometry;
        try
        {
            geometry = Geometry.Parse(glyph.PathData);
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException or ArgumentException)
        {
            return Caption("Logo unavailable.");
        }

        var path = new Path
        {
            Data = geometry,
            Stretch = Stretch.Uniform,
            Width = glyph.Size,
            Height = glyph.Size,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        BindResource(path, Shape.FillProperty, glyph.Tone == UiTone.Accent ? "Blocker.Logo.Brush" : ToneMap.FillKey(glyph.Tone));
        AutomationProperties.SetName(path, "Logo");
        return path;
    }

}
