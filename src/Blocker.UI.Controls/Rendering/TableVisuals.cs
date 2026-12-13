using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Blocker.UI.Sdk;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Tables.</summary>
internal static class TableVisuals
{
    internal static Control BuildTable(UiTable table)
    {
        var grid = new Grid();
        int columns = table.Columns.Count;

        // The first column takes the free width; the others hold their content, so a short outcome sits next to the numbers
        // instead of floating mid-row.
        for (int c = 0; c < columns; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = c == 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto,
                MinWidth = c == 0 ? 0 : table.Columns[c].Alignment == UiAlignment.End ? 88 : 120,
            });
        }

        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddRowDivider(grid, 0, columns, "Blocker.Border.Strong");
        for (int c = 0; c < columns; c++)
        {
            UiTableColumn column = table.Columns[c];
            TextBlock header = Caption(column.Header);
            header.FontWeight = FontWeight.SemiBold;
            BindResource(header, TextBlock.ForegroundProperty, "Blocker.Text.Muted");
            PlaceCell(grid, header, 0, c, column.Alignment);
        }

        for (int r = 0; r < table.Rows.Count; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            int rowIndex = r + 1;
            AddRowDivider(grid, rowIndex, columns, "Blocker.Border.Subtle");
            IReadOnlyList<string> cells = table.Rows[r].Cells;
            for (int c = 0; c < columns && c < cells.Count; c++)
            {
                UiTableColumn column = table.Columns[c];
                TextBlock cell = Styled(new TextBlock { Text = cells[c] }, column.Monospace ? "Blocker.Text.Mono" : "Blocker.Text.Body");
                PlaceCell(grid, cell, rowIndex, c, column.Alignment);
            }
        }

        AutomationProperties.SetName(grid, "Table");
        return grid;
    }

    internal static void AddRowDivider(Grid grid, int row, int columns, string brushKey)
    {
        var divider = new Border { BorderThickness = new Thickness(0, 0, 0, 1), IsHitTestVisible = false };
        BindResource(divider, Border.BorderBrushProperty, brushKey);
        Grid.SetRow(divider, row);
        Grid.SetColumnSpan(divider, columns);
        grid.Children.Add(divider);
    }

    internal static void PlaceCell(Grid grid, TextBlock cell, int row, int column, UiAlignment alignment)
    {
        cell.Margin = new Thickness(0, 9, column == grid.ColumnDefinitions.Count - 1 ? 0 : 20, 9);
        cell.HorizontalAlignment = alignment switch
        {
            UiAlignment.Center => HorizontalAlignment.Center,
            UiAlignment.End => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Left,
        };
        cell.TextAlignment = alignment switch
        {
            UiAlignment.Center => TextAlignment.Center,
            UiAlignment.End => TextAlignment.Right,
            _ => TextAlignment.Left,
        };
        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, column);
        grid.Children.Add(cell);
    }

}
