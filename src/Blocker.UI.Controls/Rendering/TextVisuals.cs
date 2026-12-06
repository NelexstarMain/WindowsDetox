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

    internal static FrameworkElement BuildStatTile(UiStatTile tile, bool insideCard, bool flat)
    {
        var stack = new StackPanel();

        var labelRow = new Grid();
        labelRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        labelRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        labelRow.Children.Add(Caption(tile.Label));
        if (tile.Icon is { } icon)
        {
            SymbolIcon symbol = Icon(icon, 16, "Blocker.Text.Muted");
            Grid.SetColumn(symbol, 1);
            symbol.Margin = new Thickness(8, 0, 0, 0);
            labelRow.Children.Add(symbol);
        }

        stack.Children.Add(labelRow);

        TextBlock value = Styled(new TextBlock { Text = tile.Value, Margin = new Thickness(0, 6, 0, 0) }, "Blocker.Text.Mono");
        value.FontSize = 28;
        value.TextTrimming = TextTrimming.CharacterEllipsis;

        bool numeric = tile.Value.Any(char.IsDigit);
        value.FontWeight = FontWeights.Normal;
        if (numeric && tile.Tone != UiTone.Neutral)
        {
            value.SetResourceReference(TextBlock.ForegroundProperty, ToneMap.ForegroundKey(tile.Tone));
        }

        stack.Children.Add(value);

        if (!string.IsNullOrEmpty(tile.Caption))
        {
            TextBlock caption = Caption(tile.Caption);
            caption.Margin = new Thickness(0, 4, 0, 0);
            caption.SetResourceReference(TextBlock.ForegroundProperty, "Blocker.Text.Muted");
            stack.Children.Add(caption);
        }

        string name = tile.Label + ": " + tile.Value;
        if (flat)
        {
            AutomationProperties.SetName(stack, name);
            return stack;
        }

        var border = Styled(new Border { Child = stack }, insideCard ? "Blocker.InsetBorder" : "Blocker.CardBorder");
        if (!insideCard)
        {
            border.Padding = new Thickness(16);
        }

        AutomationProperties.SetName(border, name);
        return border;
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
            TextBlock percent = Styled(new TextBlock { Text = (ratio * 100).ToString("0", CultureInfo.InvariantCulture) + "%" }, "Blocker.Text.Mono");
            percent.FontSize = 12;
            percent.SetResourceReference(TextBlock.ForegroundProperty, "Blocker.Text.Secondary");
            Grid.SetColumn(percent, 1);
            row.Children.Add(percent);
            row.Margin = new Thickness(0, 0, 0, 6);
            stack.Children.Add(row);
        }

        var bar = new Grid { Height = 4 };
        var track = new Border { CornerRadius = new CornerRadius(2) };
        track.SetResourceReference(Border.BackgroundProperty, "Blocker.Bg.Raised");
        bar.Children.Add(track);

        var fillHost = new Grid();
        fillHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ratio, GridUnitType.Star) });
        fillHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - ratio, GridUnitType.Star) });
        if (ratio > 0)
        {
            var fill = new Border { CornerRadius = new CornerRadius(2) };
            fill.SetResourceReference(Border.BackgroundProperty, ToneMap.FillKey(progress.Tone));
            fillHost.Children.Add(fill);
            ChartReveal.GrowFromLeft(fillHost, animate);
        }

        bar.Children.Add(fillHost);
        stack.Children.Add(bar);

        AutomationProperties.SetName(stack, progress.Label ?? "Progress");
        AutomationProperties.SetHelpText(stack, (ratio * 100).ToString("0", CultureInfo.InvariantCulture) + " percent");
        return stack;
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
