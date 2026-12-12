using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Blocker.UI.Sdk;
using SymbolIcon = Wpf.Ui.Controls.SymbolIcon;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Text, stat tiles, progress bars and glyphs: the read-only content nodes.</summary>
internal static class TextVisuals
{
    private const double HeroHeight = 56;
    private const double HeroPadding = 20;

    internal static FrameworkElement BuildText(UiVisualBuilder owner, UiText text)
    {
        TextBlock block = Styled(new TextBlock { Text = text.Text }, ToneMap.TextStyleKey(text.Style));
        FitStackPanel.SetKeepWithNext(block, owner.Flat && text.Style == UiTextStyle.Caption);
        if (text.Tone != UiTone.Neutral)
        {
            block.SetResourceReference(TextBlock.ForegroundProperty, ToneMap.ForegroundKey(text.Tone));
        }

        return block;
    }

    internal static FrameworkElement BuildStatTile(UiVisualBuilder owner, UiStatTile tile, bool insideCard)
    {
        bool hero = owner.TakeHeroSlot();
        FrameworkElement body = hero ? BuildHeroStat(owner, tile) : BuildCompactStat(tile);
        string name = tile.Label + ": " + tile.Value;
        if (owner.Flat)
        {
            AutomationProperties.SetName(body, name);
            return body;
        }

        var border = Styled(new Border { Child = body }, insideCard ? "Blocker.InsetBorder" : "Blocker.Panel");
        AutomationProperties.SetName(border, name);
        return border;
    }

    private static StackPanel BuildHeroStat(UiVisualBuilder owner, UiStatTile tile)
    {
        var stack = new StackPanel();
        stack.Children.Add(StatLabel(tile));

        (string figures, string? unit) = HeroNumber.Split(tile.Value);
        RollingText value = owner.KeepValue(tile.Label, () => HeroValue());
        value.Text = figures;
        var badge = new ShapeBadge { Height = HeroHeight, Content = value };
        WidgetTones.StyleHero(badge, owner.HeroTone);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        row.Children.Add(badge);
        if (unit is not null)
        {
            TextBlock unitText = Styled(new TextBlock { Text = unit, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }, "Blocker.Text.Subtitle");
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

    private static RollingText HeroValue()
    {
        var value = new RollingText { Margin = new Thickness(HeroPadding, 0, HeroPadding, 0), VerticalAlignment = VerticalAlignment.Center };
        value.SetResourceReference(RollingText.TextStyleProperty, "Blocker.Text.Hero");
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
            caption.SetResourceReference(TextBlock.ForegroundProperty, "Blocker.Text.Muted");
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

    internal static FrameworkElement BuildProgress(UiProgress progress, bool animate = false)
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
            percent.SetResourceReference(TextBlock.ForegroundProperty, "Blocker.Text.Secondary");
            Grid.SetColumn(percent, 1);
            row.Children.Add(percent);
            row.Margin = new Thickness(0, 0, 0, 8);
            stack.Children.Add(row);
        }

        var wave = new WavyProgress { Maximum = 100, Value = ratio * 100 };
        if (progress.Tone is not (UiTone.Neutral or UiTone.Accent))
        {
            wave.SetResourceReference(WavyProgress.FillProperty, ToneMap.FillKey(progress.Tone));
        }

        RevealProgress(wave, ratio * 100, animate);
        stack.Children.Add(wave);

        AutomationProperties.SetName(stack, progress.Label ?? "Progress");
        AutomationProperties.SetHelpText(stack, (ratio * 100).ToString("0", CultureInfo.InvariantCulture) + " percent");
        return stack;
    }

    private static void RevealProgress(WavyProgress wave, double target, bool animate)
    {
        if (!animate || !Motion.Enabled || target <= 0)
        {
            return;
        }

        RoutedEventHandler? start = null;
        start = (_, _) =>
        {
            wave.Loaded -= start;
            wave.BeginAnimation(WavyProgress.ValueProperty, Motion.Animate(0, target, Motion.Emphasis, hold: true));
        };
        wave.Loaded += start;
    }

    internal static FrameworkElement BuildGlyph(UiGlyph glyph)
    {
        Geometry geometry;
        try
        {
            geometry = Geometry.Parse(glyph.PathData);
            geometry.Freeze();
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
        path.SetResourceReference(Shape.FillProperty, glyph.Tone == UiTone.Accent ? "Blocker.Logo.Brush" : ToneMap.FillKey(glyph.Tone));
        AutomationProperties.SetName(path, "Logo");
        return path;
    }

}
