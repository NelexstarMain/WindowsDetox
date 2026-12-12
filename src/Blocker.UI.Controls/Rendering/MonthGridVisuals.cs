using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;
using Blocker.UI.Sdk;
using SymbolIcon = Wpf.Ui.Controls.SymbolIcon;
using SymbolRegular = Wpf.Ui.Controls.SymbolRegular;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Month grids: header, day cells, markers and event chips.</summary>
internal static class MonthGridVisuals
{
    private const double TodayTurn = 30;
    private const double DayCircle = 32;
    private const double EventDot = 4;
    private const double MonthCellChipsHeight = 98;
    private const double MonthCellNumberRowHeight = 31;
    private const double MonthCellChipsBottomPadding = 3;

    internal static FrameworkElement BuildMonthGrid(UiVisualBuilder owner, UiMonthGrid month)
    {
        bool compact = month.IsCompact;
        var root = new StackPanel();
        if (month.Title is not null)
        {
            root.Children.Add(BuildMonthHeader(owner, month, compact));
        }

        // The weekday header cells and the day cells live in one grid of seven equal columns, so they always line up.
        var grid = new Grid();
        grid.Margin = new Thickness(0, month.Title is null ? 0 : compact ? 4 : 12, 0, 0);
        for (int c = 0; c < 7; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int c = 0; c < 7; c++)
        {
            TextBlock label = Caption(month.WeekdayLabels[c]);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.Margin = new Thickness(0, 0, 0, compact ? 2 : 6);
            Grid.SetColumn(label, c);
            grid.Children.Add(label);
        }

        bool tall = !compact && month.Cells.Any(c => c.Chips is { Count: > 0 });
        for (int i = 0; i < month.Cells.Count; i++)
        {
            int row = (i / 7) + 1;
            if (grid.RowDefinitions.Count <= row)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            FrameworkElement cell = BuildMonthCell(owner, month.Cells[i], compact, tall);
            if (!compact)
            {
                // Faint divider lines between the cells of a full-size month: left and top only on the first column and row, so no line is drawn twice.
                var lines = new Border { BorderThickness = new Thickness(i % 7 == 0 ? 1 : 0, row == 1 ? 1 : 0, 1, 1), Child = cell };
                lines.SetResourceReference(Border.BorderBrushProperty, "Blocker.Separator");
                cell = lines;
            }

            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, i % 7);
            grid.Children.Add(cell);
        }

        root.Children.Add(grid);
        AutomationProperties.SetName(root, month.Title ?? "Month");
        return root;
    }

    internal static FrameworkElement BuildMonthHeader(UiVisualBuilder owner, UiMonthGrid month, bool compact)
    {
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        TextBlock title = Styled(new TextBlock { Text = month.Title, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }, "Blocker.Text.CardTitle");
        header.Children.Add(title);
        if (month.PreviousId is { } previous && month.NextId is { } next)
        {
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Button back = MonthNavButton(owner, SymbolRegular.ChevronLeft24, "Previous month", previous, compact);
            Button forward = MonthNavButton(owner, SymbolRegular.ChevronRight24, "Next month", next, compact);
            Grid.SetColumn(back, 1);
            Grid.SetColumn(forward, 2);
            header.Children.Add(back);
            header.Children.Add(forward);
        }

        return header;
    }

    internal static Button MonthNavButton(UiVisualBuilder owner, SymbolRegular symbol, string name, string id, bool compact)
    {
        var button = new Button
        {
            Margin = new Thickness(4, 0, 0, 0),
            Content = new SymbolIcon { Symbol = symbol, FontSize = compact ? 14 : 16 },
        };
        button.SetResourceReference(FrameworkElement.StyleProperty, "Blocker.Button.IconSmall");
        AutomationProperties.SetName(button, name);
        AutomationProperties.SetAutomationId(button, id);
        button.Click += (_, _) => owner.Raise(UiAction.Click(id));
        return button;
    }

    internal static Button BuildMonthCell(UiVisualBuilder owner, UiMonthCell cell, bool compact, bool tall)
    {
        bool chips = !compact && cell.Chips is { Count: > 0 };
        double height = compact ? 38 : tall ? MonthCellChipsHeight : 46;
        double badge = chips ? 24 : DayCircle;
        var button = new Button
        {
            Height = height,
            MinHeight = 0,
            Padding = new Thickness(0),
            Margin = new Thickness(compact ? 1 : 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            FontWeight = FontWeights.Normal,
        };
        button.SetResourceReference(FrameworkElement.StyleProperty, "Blocker.Button.Subtle");
        button.Template = ChoiceVisuals.FaceTemplate(16, 0);

        if (tall)
        {
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.VerticalContentAlignment = VerticalAlignment.Stretch;
        }

        var layout = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        layout.RowDefinitions.Add(new RowDefinition { Height = chips || tall ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = chips || tall ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });

        FrameworkElement face = BuildDayCircle(cell, badge, chips);
        if (tall)
        {
            face.VerticalAlignment = VerticalAlignment.Top;
            face.Margin = new Thickness(0, 4, 0, 3);
        }

        layout.Children.Add(face);

        if (chips)
        {
            FrameworkElement chipPanel = BuildMonthChips(cell);
            Grid.SetRow(chipPanel, 1);
            layout.Children.Add(chipPanel);
            return FinishMonthCell(owner, button, layout, cell);
        }

        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Height = EventDot, Margin = new Thickness(0, 0, 0, compact ? 2 : 4) };
        double dot = EventDot;
        for (int i = 0; i < Math.Min(cell.Markers, 3); i++)
        {
            var mark = new Ellipse { Width = dot, Height = dot, Margin = new Thickness(i == 0 ? 0 : 2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            mark.SetResourceReference(Shape.FillProperty, cell.Tone == UiTone.Accent ? "Blocker.Accent.Bar" : ToneMap.FillKey(cell.Tone));
            mark.Opacity = cell.IsOutside ? 0.45 : 1;
            dots.Children.Add(mark);
        }

        if (tall)
        {
            dots.VerticalAlignment = VerticalAlignment.Top;
            dots.Margin = new Thickness(0);
        }

        Grid.SetRow(dots, 1);
        layout.Children.Add(dots);
        return FinishMonthCell(owner, button, layout, cell);
    }

    private static ShapeBadge BuildDayCircle(UiMonthCell cell, double size, bool small)
    {
        var number = new TextBlock { Text = cell.Day.ToString(CultureInfo.InvariantCulture), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        number.SetResourceReference(FrameworkElement.StyleProperty, small ? "Blocker.Text.Caption" : "Blocker.Text.Body");
        string foreground = cell.IsToday ? "Blocker.Text.OnAccent" : cell.IsSelected ? "Blocker.On.Primary.Container" : cell.IsOutside ? "Blocker.Text.Muted" : "Blocker.Text.Primary";
        number.SetResourceReference(TextBlock.ForegroundProperty, foreground);

        var circle = new ShapeBadge
        {
            Width = size,
            Height = size,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Shape = cell.IsToday ? ExpressiveShape.Cookie9 : ExpressiveShape.Circle,
            MorphOnHover = false,
            HoverTurn = cell.IsToday ? TodayTurn : 0,
            Content = number,
            IsHitTestVisible = false,
        };
        if (cell.IsToday)
        {
            circle.SetResourceReference(ShapeBadge.FillProperty, "Blocker.Accent");
        }
        else if (cell.IsSelected)
        {
            circle.SetResourceReference(ShapeBadge.FillProperty, "Blocker.Primary.Container");
        }

        return circle;
    }

    internal static Button FinishMonthCell(UiVisualBuilder owner, Button button, Grid layout, UiMonthCell cell)
    {
        button.Content = layout;
        if (layout.Children.OfType<ShapeBadge>().FirstOrDefault(badge => badge.HoverTurn != 0) is { } today)
        {
            button.MouseEnter += (_, _) => today.IsHovered = true;
            button.MouseLeave += (_, _) => today.IsHovered = false;
        }

        string name = cell.Description ?? cell.Day.ToString(CultureInfo.InvariantCulture);
        AutomationProperties.SetName(button, name);
        AutomationProperties.SetAutomationId(button, cell.Id);
        if (cell.Description is not null)
        {
            button.ToolTip = cell.Description;
        }

        string id = cell.Id;
        button.Click += (_, _) => owner.Raise(UiAction.Click(id));
        return button;
    }

    internal static FrameworkElement BuildMonthChips(UiMonthCell cell)
    {
        IReadOnlyList<string> titles = cell.Chips!;
        double room = MonthCellChipsHeight - 2 - MonthCellNumberRowHeight - MonthCellChipsBottomPadding;
        int total = Math.Max(titles.Count, cell.Markers);
        int visible = Math.Min(MonthChipMath.VisibleChips(total, room), titles.Count);
        var panel = new StackPanel { Margin = new Thickness(3, 0, 3, MonthCellChipsBottomPadding), Opacity = cell.IsOutside ? 0.45 : 1 };
        for (int i = 0; i < visible; i++)
        {
            var bar = new Border { Width = 3, CornerRadius = new CornerRadius(6, 0, 0, 6) };
            bar.SetResourceReference(Border.BackgroundProperty, cell.Tone == UiTone.Accent ? "Blocker.Accent.Bar" : ToneMap.FillKey(cell.Tone));
            DockPanel.SetDock(bar, Dock.Left);
            var text = new TextBlock
            {
                Text = titles[i],
                Margin = new Thickness(5, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            text.SetResourceReference(FrameworkElement.StyleProperty, "Blocker.Text.Caption");
            text.SetResourceReference(TextBlock.ForegroundProperty, "Blocker.Text.Primary");
            var chip = new Border
            {
                Height = MonthChipMath.ChipHeight,
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(0, i == 0 ? 0 : MonthChipMath.ChipGap, 0, 0),
                Child = new DockPanel { Children = { bar, text } },
            };
            chip.SetResourceReference(Border.BackgroundProperty, ToneMap.SoftKey(cell.Tone));
            panel.Children.Add(chip);
        }

        if (visible < total)
        {
            TextBlock more = Caption("+" + (total - visible).ToString(CultureInfo.InvariantCulture) + " more");
            more.Height = MonthChipMath.OverflowHeight;
            more.Margin = new Thickness(4, MonthChipMath.ChipGap, 0, 0);
            more.SetResourceReference(TextBlock.ForegroundProperty, "Blocker.Text.Muted");
            panel.Children.Add(more);
        }

        return panel;
    }

}
