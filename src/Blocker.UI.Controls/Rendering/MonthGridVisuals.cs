using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Blocker.UI.Sdk;

using static Blocker.UI.Controls.Rendering.ChartVisuals;
using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Month grids: header, day cells, markers and event chips.</summary>
internal static class MonthGridVisuals
{
    private const double DayCornerShare = 0.34;
    private const double DayCircle = 32;
    private const double CompactDayCircle = 30;
    private const double FlexibleCellMinHeight = 34;
    private const double EventDot = 4;
    private const double MonthCellChipsHeight = 98;
    private const double MonthCellNumberRowHeight = 31;
    private const double MonthCellChipsBottomPadding = 3;

    private static readonly Geometry ChevronLeft = Geometry.Parse("M15.7 5.3a1 1 0 0 1 0 1.4L10.4 12l5.3 5.3a1 1 0 0 1-1.4 1.4l-6-6a1 1 0 0 1 0-1.4l6-6a1 1 0 0 1 1.4 0Z");
    private static readonly Geometry ChevronRight = Geometry.Parse("M8.3 5.3a1 1 0 0 1 1.4 0l6 6a1 1 0 0 1 0 1.4l-6 6a1 1 0 0 1-1.4-1.4L13.6 12 8.3 6.7a1 1 0 0 1 0-1.4Z");

    internal static Control BuildMonthGrid(UiVisualBuilder owner, UiMonthGrid month)
    {
        bool compact = month.IsCompact;
        bool fill = owner.Flat && compact;
        Panel root = fill ? new Grid() : new StackPanel();
        if (fill)
        {
            FitStackPanel.SetFlexible(root, true);
            if (month.Title is not null)
            {
                ((Grid)root).RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            ((Grid)root).RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        }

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
                grid.RowDefinitions.Add(fill
                    ? new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = FlexibleCellMinHeight }
                    : new RowDefinition { Height = GridLength.Auto });
            }

            Control cell = BuildMonthCell(owner, month.Cells[i], compact, tall);
            if (fill)
            {
                cell.Height = double.NaN;
                cell.VerticalAlignment = VerticalAlignment.Stretch;
            }

            if (!compact)
            {
                // Faint divider lines between the cells of a full-size month: left and top only on the first column and row, so no line is drawn twice.
                var lines = new Border { BorderThickness = new Thickness(i % 7 == 0 ? 1 : 0, row == 1 ? 1 : 0, 1, 1), Child = cell };
                Resource(lines, Border.BorderBrushProperty, "Blocker.Separator");
                cell = lines;
            }

            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, i % 7);
            grid.Children.Add(cell);
        }

        if (fill)
        {
            Grid.SetRow(grid, month.Title is null ? 0 : 1);
        }

        root.Children.Add(grid);
        AutomationProperties.SetName(root, month.Title ?? "Month");
        return root;
    }

    internal static Control BuildMonthHeader(UiVisualBuilder owner, UiMonthGrid month, bool compact)
    {
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        TextBlock title = Styled(new TextBlock { Text = month.Title, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }, "Blocker.Text.CardTitle");
        header.Children.Add(title);
        if (month.PreviousId is { } previous && month.NextId is { } next)
        {
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Button back = MonthNavButton(owner, ChevronLeft, "Previous month", previous, compact);
            Button forward = MonthNavButton(owner, ChevronRight, "Next month", next, compact);
            Grid.SetColumn(back, 1);
            Grid.SetColumn(forward, 2);
            header.Children.Add(back);
            header.Children.Add(forward);
        }

        return header;
    }

    internal static StackPanel BuildMonthArrows(UiVisualBuilder owner, string previous, string next) => new()
    {
        Orientation = Orientation.Horizontal,
        Children =
        {
            MonthNavButton(owner, ChevronLeft, "Previous month", previous, compact: true),
            MonthNavButton(owner, ChevronRight, "Next month", next, compact: true),
        },
    };

    internal static Button MonthNavButton(UiVisualBuilder owner, Geometry icon, string name, string id, bool compact)
    {
        var button = new Button
        {
            Margin = new Thickness(4, 0, 0, 0),
            Content = new PathIcon { Data = icon, Width = compact ? 14 : 16, Height = compact ? 14 : 16 },
        };
        Styled(button, "Blocker.Button.IconSmall");
        AutomationProperties.SetName(button, name);
        AutomationProperties.SetAutomationId(button, id);
        button.Click += (_, _) => owner.Raise(UiAction.Click(id));
        return button;
    }

    internal static Button BuildMonthCell(UiVisualBuilder owner, UiMonthCell cell, bool compact, bool tall)
    {
        bool chips = !compact && cell.Chips is { Count: > 0 };
        double height = compact ? 38 : tall ? MonthCellChipsHeight : 46;
        double badge = chips ? 24 : compact ? CompactDayCircle : DayCircle;
        var button = new Button
        {
            Height = height,
            MinHeight = 0,
            Padding = new Thickness(0),
            Margin = new Thickness(compact ? 1 : 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            FontWeight = FontWeight.Normal,
        };
        Styled(button, "Blocker.Button.Subtle");
        button.Template = ChoiceVisuals.FaceTemplate(12, 0);

        if (tall)
        {
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.VerticalContentAlignment = VerticalAlignment.Stretch;
        }

        var layout = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = compact ? VerticalAlignment.Center : VerticalAlignment.Stretch };
        layout.RowDefinitions.Add(new RowDefinition { Height = compact || chips || tall ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = chips || tall ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });

        Control face = BuildDayFace(cell, badge, chips);
        if (tall)
        {
            face.VerticalAlignment = VerticalAlignment.Top;
            face.Margin = new Thickness(0, 4, 0, 3);
        }

        layout.Children.Add(face);

        if (chips)
        {
            Control chipPanel = BuildMonthChips(cell);
            Grid.SetRow(chipPanel, 1);
            layout.Children.Add(chipPanel);
            return FinishMonthCell(owner, button, layout, cell);
        }

        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Height = EventDot, Margin = new Thickness(0, compact ? 2 : 0, 0, compact ? 0 : 4) };
        double dot = EventDot;
        for (int i = 0; i < Math.Min(cell.Markers, 3); i++)
        {
            var mark = new Ellipse { Width = dot, Height = dot, Margin = new Thickness(i == 0 ? 0 : 2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Resource(mark, Shape.FillProperty, cell.Tone == UiTone.Accent ? "Blocker.Accent.Bar" : ToneMap.FillKey(cell.Tone));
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

    private static Border BuildDayFace(UiMonthCell cell, double size, bool small)
    {
        var number = new TextBlock { Text = cell.Day.ToString(CultureInfo.InvariantCulture), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Styled(number, small ? "Blocker.Text.Caption" : "Blocker.Text.Body");
        string foreground = cell.IsToday ? "Blocker.Text.OnAccent" : cell.IsOutside ? "Blocker.Text.Muted" : "Blocker.Text.Primary";
        Resource(number, TextBlock.ForegroundProperty, foreground);

        if (cell.IsToday)
        {
            number.FontWeight = FontWeight.Bold;
        }

        var face = new Border
        {
            Width = size,
            Height = size,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            CornerRadius = new CornerRadius(size * DayCornerShare),
            Child = number,
            IsHitTestVisible = false,
        };
        if (cell.IsToday)
        {
            Resource(face, Border.BackgroundProperty, "Blocker.Accent");
        }
        else if (cell.IsSelected)
        {
            Resource(face, Border.BackgroundProperty, "Blocker.Bg.Selected");
        }

        return face;
    }

    internal static Button FinishMonthCell(UiVisualBuilder owner, Button button, Grid layout, UiMonthCell cell)
    {
        button.Content = layout;
        string name = cell.Description ?? cell.Day.ToString(CultureInfo.InvariantCulture);
        AutomationProperties.SetName(button, name);
        AutomationProperties.SetAutomationId(button, cell.Id);
        if (cell.Description is not null)
        {
            ToolTip.SetTip(button, cell.Description);
        }

        string id = cell.Id;
        button.Click += (_, _) => owner.Raise(UiAction.Click(id));
        return button;
    }

    internal static Control BuildMonthChips(UiMonthCell cell)
    {
        IReadOnlyList<string> titles = cell.Chips!;
        double room = MonthCellChipsHeight - 2 - MonthCellNumberRowHeight - MonthCellChipsBottomPadding;
        int total = Math.Max(titles.Count, cell.Markers);
        int visible = Math.Min(MonthChipMath.VisibleChips(total, room), titles.Count);
        var panel = new StackPanel { Margin = new Thickness(3, 0, 3, MonthCellChipsBottomPadding), Opacity = cell.IsOutside ? 0.45 : 1 };
        for (int i = 0; i < visible; i++)
        {
            var bar = new Border { Width = 3, CornerRadius = new CornerRadius(6, 0, 0, 6) };
            Resource(bar, Border.BackgroundProperty, cell.Tone == UiTone.Accent ? "Blocker.Accent.Bar" : ToneMap.FillKey(cell.Tone));
            DockPanel.SetDock(bar, Dock.Left);
            var text = new TextBlock
            {
                Text = titles[i],
                Margin = new Thickness(5, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Styled(text, "Blocker.Text.Caption");
            Resource(text, TextBlock.ForegroundProperty, "Blocker.Text.Primary");
            var chip = new Border
            {
                Height = MonthChipMath.ChipHeight,
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(0, i == 0 ? 0 : MonthChipMath.ChipGap, 0, 0),
                Child = new DockPanel { Children = { bar, text } },
            };
            Resource(chip, Border.BackgroundProperty, ToneMap.SoftKey(cell.Tone));
            panel.Children.Add(chip);
        }

        if (visible < total)
        {
            TextBlock more = Caption("+" + (total - visible).ToString(CultureInfo.InvariantCulture) + " more");
            more.Height = MonthChipMath.OverflowHeight;
            more.Margin = new Thickness(4, MonthChipMath.ChipGap, 0, 0);
            Resource(more, TextBlock.ForegroundProperty, "Blocker.Text.Muted");
            panel.Children.Add(more);
        }

        return panel;
    }

}
