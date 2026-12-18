using Blocker.UI.ViewModels;

namespace Blocker.UI.Views;

/// <summary>
/// The rules of the dashboard board: a grid of <see cref="Columns"/> columns and as many rows as needed, on which every widget has
/// a cell position and a size. Moving or resizing a widget puts it exactly where it was asked (within the limits); every widget it
/// overlaps then moves to the nearest free place that fits its own, unchanged size. No UI types: the panel and the view model both ask this class.
/// </summary>
internal sealed class BoardGrid
{
    /// <summary>Number of columns of the board.</summary>
    public const int Columns = 16;

    /// <summary>Smallest width of a widget in columns.</summary>
    public const int MinCols = 4;

    /// <summary>Smallest height of a widget in rows.</summary>
    public const int MinRows = 4;

    /// <summary>Largest height of a widget in rows.</summary>
    public const int MaxRows = 40;

    private const int LegacyColumns = 2;

    private readonly Dictionary<string, GridSlot> _slots;
    private readonly List<string> _order;

    /// <summary>Creates a board from saved or requested slots; a slot that is out of range or overlaps an earlier one is repaired, never dropped.</summary>
    /// <param name="items">Widgets with the slot they ask for, in priority order: earlier ones keep their place.</param>
    public BoardGrid(IEnumerable<(string Id, GridSlot Slot)> items)
    {
        _slots = new Dictionary<string, GridSlot>(StringComparer.Ordinal);
        _order = [];
        foreach ((string id, GridSlot slot) in items)
        {
            AddAt(id, slot);
        }
    }

    private BoardGrid(BoardGrid source)
    {
        _slots = new Dictionary<string, GridSlot>(source._slots, StringComparer.Ordinal);
        _order = [.. source._order];
    }

    /// <summary>Gets every widget with its slot, in the order they were added.</summary>
    public IReadOnlyList<(string Id, GridSlot Slot)> Placements => [.. _order.Select(id => (id, _slots[id]))];

    /// <summary>Gets the number of rows from the top to the lowest edge of any widget.</summary>
    public int RowCount => _slots.Count == 0 ? 0 : _slots.Values.Max(Bottom);

    /// <summary>Lays out spans of the old responsive board (1 or 2 columns of 200 DIP rows) as they looked on a two-column board.</summary>
    /// <param name="spans">Widgets with their old column and row spans, in display order.</param>
    /// <returns>The board with every old column worth <see cref="WidgetSpans.CellsPerLegacyColumn"/> columns and every old row <see cref="WidgetSpans.CellsPerLegacyRow"/> rows.</returns>
    public static BoardGrid FromLegacy(IEnumerable<(string Id, int Cols, int Rows)> spans)
    {
        List<(string Id, int Cols, int Rows)> list = [.. spans];
        GridSlot[] packed = WidgetGridLayout.FillBottom(WidgetGridLayout.Pack([.. list.Select(s => (s.Cols, s.Rows))], LegacyColumns));
        return new BoardGrid(list.Select((s, i) => (s.Id, new GridSlot(
            packed[i].Column * WidgetSpans.CellsPerLegacyColumn,
            packed[i].Row * WidgetSpans.CellsPerLegacyRow,
            packed[i].ColumnSpan * WidgetSpans.CellsPerLegacyColumn,
            packed[i].RowSpan * WidgetSpans.CellsPerLegacyRow))));
    }

    /// <summary>Copies the board, so a gesture can be previewed without touching the real one.</summary>
    /// <returns>An independent board with the same placements.</returns>
    public BoardGrid Clone() => new(this);

    /// <summary>Gets whether a widget is on the board.</summary>
    /// <param name="id">The widget.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public bool Contains(string id) => _slots.ContainsKey(id);

    /// <summary>Gets where a widget is.</summary>
    /// <param name="id">The widget; must be on the board.</param>
    /// <returns>Its slot.</returns>
    public GridSlot SlotOf(string id) => _slots[id];

    /// <summary>Puts a new widget at the first free place in reading order (rows top to bottom, columns left to right); nothing else moves.</summary>
    /// <param name="id">The widget.</param>
    /// <param name="cols">Width in columns, limited to the allowed range.</param>
    /// <param name="rows">Height in rows, limited to the allowed range.</param>
    /// <returns>Where it was put.</returns>
    public GridSlot Add(string id, int cols, int rows)
    {
        (int width, int height) = ClampSize(cols, rows);
        for (int row = 0; ; row++)
        {
            for (int column = 0; column + width <= Columns; column++)
            {
                GridSlot slot = new(column, row, width, height);
                if (IsFree(slot))
                {
                    return Store(id, slot);
                }
            }
        }
    }

    /// <summary>Puts a widget on the free place nearest to the one it asks for; nothing else moves.</summary>
    /// <param name="id">The widget.</param>
    /// <param name="wanted">The slot it would like; out of range values are limited first.</param>
    /// <returns>Where it was put.</returns>
    public GridSlot AddAt(string id, GridSlot wanted)
    {
        (int width, int height) = ClampSize(wanted.ColumnSpan, wanted.RowSpan);
        GridSlot clamped = new(Math.Clamp(wanted.Column, 0, Columns - width), Math.Clamp(wanted.Row, 0, RowCount + MaxRows), width, height);
        return Store(id, FindNearest(clamped));
    }

    /// <summary>Takes a widget off the board.</summary>
    /// <param name="id">The widget.</param>
    /// <returns><see langword="true"/> when it was there.</returns>
    public bool Remove(string id)
    {
        _order.Remove(id);
        return _slots.Remove(id);
    }

    /// <summary>Moves a widget so its top-left cell is where asked; the widgets in the way move out of it.</summary>
    /// <param name="id">The widget; must be on the board.</param>
    /// <param name="column">Wanted first column, limited to keep the widget inside the board.</param>
    /// <param name="row">Wanted first row, limited to directly below the lowest other widget.</param>
    /// <returns>The slot the widget now has.</returns>
    public GridSlot Move(string id, int column, int row)
    {
        GridSlot current = _slots[id];
        int bottomOfOthers = _slots.Where(s => s.Key != id).Select(s => Bottom(s.Value)).DefaultIfEmpty(0).Max();
        return Place(id, current with { Column = Math.Clamp(column, 0, Columns - current.ColumnSpan), Row = Math.Clamp(row, 0, bottomOfOthers) });
    }

    /// <summary>Resizes a widget keeping its top-left cell; the widgets it now covers move out of the way.</summary>
    /// <param name="id">The widget; must be on the board.</param>
    /// <param name="cols">Wanted width, limited to <see cref="MinCols"/> and the board's right edge.</param>
    /// <param name="rows">Wanted height, limited to <see cref="MinRows"/> and <see cref="MaxRows"/>.</param>
    /// <returns>The slot the widget now has.</returns>
    public GridSlot Resize(string id, int cols, int rows)
    {
        GridSlot current = _slots[id];
        return Place(id, current with { ColumnSpan = Math.Clamp(cols, MinCols, Columns - current.Column), RowSpan = Math.Clamp(rows, MinRows, MaxRows) });
    }

    private static (int Width, int Height) ClampSize(int cols, int rows) => (Math.Clamp(cols, MinCols, Columns), Math.Clamp(rows, MinRows, MaxRows));

    private static int Bottom(GridSlot slot) => slot.Row + slot.RowSpan;

    private static bool Overlaps(GridSlot a, GridSlot b) =>
        a.Column < b.Column + b.ColumnSpan && b.Column < a.Column + a.ColumnSpan && a.Row < Bottom(b) && b.Row < Bottom(a);

    private GridSlot Store(string id, GridSlot slot)
    {
        if (_slots.TryAdd(id, slot))
        {
            _order.Add(id);
        }
        else
        {
            _slots[id] = slot;
        }

        return slot;
    }

    private GridSlot Place(string id, GridSlot target)
    {
        List<string> displaced = [.. _order
            .Where(other => other != id && Overlaps(_slots[other], target))
            .OrderBy(other => _slots[other].Row)
            .ThenBy(other => _slots[other].Column)];
        Dictionary<string, GridSlot> previous = displaced.ToDictionary(other => other, other => _slots[other], StringComparer.Ordinal);
        foreach (string other in displaced)
        {
            _slots.Remove(other);
        }

        _slots[id] = target;
        foreach (string other in displaced)
        {
            _slots[other] = FindNearest(previous[other]);
        }

        return target;
    }

    private bool IsFree(GridSlot slot) => !_slots.Values.Any(other => Overlaps(other, slot));

    // The free place nearest to the wanted one (squared distance in cells); equally near places go to the smaller row, then the smaller column.
    private GridSlot FindNearest(GridSlot wanted)
    {
        int lastRow = Math.Max(RowCount, wanted.Row);
        GridSlot best = default;
        long bestCost = long.MaxValue;
        for (int row = 0; row <= lastRow; row++)
        {
            for (int column = 0; column + wanted.ColumnSpan <= Columns; column++)
            {
                GridSlot slot = wanted with { Column = column, Row = row };
                long cost = ((long)(row - wanted.Row) * (row - wanted.Row)) + ((long)(column - wanted.Column) * (column - wanted.Column));
                if (cost < bestCost && IsFree(slot))
                {
                    (best, bestCost) = (slot, cost);
                }
            }
        }

        return best;
    }
}
