using System.Text;
using Blocker.UI.Views;

namespace Blocker.UI.Tests;

public sealed class BoardGridRandomizedTests
{
    private const int Seeds = 40;
    private const int OperationsPerSeed = 50;

    [Fact]
    public void Two_thousand_random_operations_keep_every_board_valid_and_do_what_was_asked()
    {
        Stats stats = new();

        for (int seed = 1; seed <= Seeds; seed++)
        {
            Run(seed, stats);
        }

        Assert.Equal(Seeds * OperationsPerSeed, stats.Operations);
        Assert.True(stats.Moves > 500 && stats.Resizes > 500, stats.ToString());
        Assert.True(stats.Displacing > 300, $"Too few operations displaced a widget to mean anything: {stats}");
    }

    private static void Run(int seed, Stats stats)
    {
        Random random = new(seed);
        List<string> log = [];
        BoardGrid board = new(RandomItems(random, random.Next(2, 13)));
        int nextId = 100;
        Check(seed, log, "initial board", board, board.Placements, null);

        for (int i = 0; i < OperationsPerSeed; i++)
        {
            IReadOnlyList<(string Id, GridSlot Slot)> before = board.Placements;
            BoardGrid replay = board.Clone();
            string id = before.Count == 0 ? string.Empty : before[random.Next(before.Count)].Id;
            int kind = before.Count == 0 ? 9 : random.Next(10);
            string operation;
            Change change;
            if (kind < 4)
            {
                (int column, int row) = (random.Next(-5, 26), random.Next(-5, 31));
                operation = $"Move({id}, {column}, {row})";
                GridSlot old = before.Single(p => p.Id == id).Slot;
                int bottomOfOthers = before.Where(p => p.Id != id).Select(p => p.Slot.Row + p.Slot.RowSpan).DefaultIfEmpty(0).Max() + BoardGrid.MaxRows;
                GridSlot target = old with { Column = Math.Clamp(column, 0, BoardGrid.Columns - old.ColumnSpan), Row = Math.Clamp(row, 0, bottomOfOthers) };
                change = new Change(id, target);
                log.Add(operation);
                Assert.Equal(target, board.Move(id, column, row));
                Assert.Equal(target, replay.Move(id, column, row));
                stats.Moves++;
            }
            else if (kind < 8)
            {
                (int cols, int rows) = (random.Next(-2, 21), random.Next(-2, 46));
                operation = $"Resize({id}, {cols}, {rows})";
                GridSlot old = before.Single(p => p.Id == id).Slot;
                GridSlot target = old with
                {
                    ColumnSpan = Math.Clamp(cols, BoardGrid.MinCols, BoardGrid.Columns - old.Column),
                    RowSpan = Math.Clamp(rows, BoardGrid.MinRows, BoardGrid.MaxRows),
                };
                change = new Change(id, target);
                log.Add(operation);
                Assert.Equal(target, board.Resize(id, cols, rows));
                Assert.Equal(target, replay.Resize(id, cols, rows));
                stats.Resizes++;
            }
            else if (kind < 9)
            {
                operation = $"Remove({id})";
                change = new Change(null, null, RemovedId: id);
                log.Add(operation);
                Assert.True(board.Remove(id));
                Assert.True(replay.Remove(id));
            }
            else
            {
                string added = $"n{nextId++}";
                (int cols, int rows) = (random.Next(4, 17), random.Next(4, 13));
                operation = $"Add({added}, {cols}, {rows})";
                log.Add(operation);
                GridSlot slot = board.Add(added, cols, rows);
                Assert.Equal(slot, replay.Add(added, cols, rows));
                Assert.Equal((cols, rows), (slot.ColumnSpan, slot.RowSpan));
                change = new Change(added, slot, AddedId: added);
            }

            Check(seed, log, operation, board, before, change);
            Assert.True(board.Placements.SequenceEqual(replay.Placements), $"seed {seed}: {operation} is not deterministic. Operations: {string.Join("; ", log)}");
            stats.Operations++;
            stats.Displacing += before.Count(p => p.Id != change.TargetId && p.Id != change.RemovedId && board.SlotOf(p.Id) != p.Slot);
        }
    }

    private static IEnumerable<(string Id, GridSlot Slot)> RandomItems(Random random, int count)
    {
        for (int i = 0; i < count; i++)
        {
            yield return ($"w{i}", new GridSlot(random.Next(-2, 18), random.Next(-2, 20), random.Next(1, 19), random.Next(1, 14)));
        }
    }

    private static void Check(int seed, List<string> log, string operation, BoardGrid board, IReadOnlyList<(string Id, GridSlot Slot)> before, Change? change)
    {
        string context = $"seed {seed} after {operation}. Operations: {string.Join("; ", log)}. Board: {Describe(board.Placements)}";
        IReadOnlyList<(string Id, GridSlot Slot)> after = board.Placements;

        foreach ((string id, GridSlot slot) in after)
        {
            bool inside = slot.Column >= 0 && slot.Row >= 0 && slot.Column + slot.ColumnSpan <= BoardGrid.Columns
                && slot.ColumnSpan >= BoardGrid.MinCols && slot.RowSpan >= BoardGrid.MinRows && slot.RowSpan <= BoardGrid.MaxRows;
            Assert.True(inside, $"{id} {slot} is outside the board or its size limits. {context}");
        }

        for (int i = 0; i < after.Count; i++)
        {
            for (int j = i + 1; j < after.Count; j++)
            {
                Assert.False(Overlaps(after[i].Slot, after[j].Slot), $"{after[i].Id} and {after[j].Id} overlap. {context}");
            }
        }

        if (change is null)
        {
            return;
        }

        string[] expectedIds = [.. before.Select(p => p.Id).Where(id => id != change.RemovedId).Concat(change.AddedId is null ? [] : [change.AddedId]).Order()];
        Assert.True(expectedIds.SequenceEqual(after.Select(p => p.Id).Order()), $"The set of widgets changed. {context}");
        if (change.TargetId is { } targetId)
        {
            Assert.True(after.Any(p => p.Id == targetId && p.Slot == change.Target), $"{targetId} is not at {change.Target}. {context}");
        }

        foreach ((string id, GridSlot old) in before.Where(p => p.Id != change.TargetId && p.Id != change.RemovedId))
        {
            GridSlot now = after.Single(p => p.Id == id).Slot;
            Assert.True((now.ColumnSpan, now.RowSpan) == (old.ColumnSpan, old.RowSpan), $"{id} changed size from {old} to {now}. {context}");
            bool inTheWay = change.Target is { } placed && Overlaps(old, placed);
            Assert.True(inTheWay || now == old, $"{id} moved from {old} to {now} although nothing was in its way. {context}");
        }
    }

    private static bool Overlaps(GridSlot a, GridSlot b) =>
        a.Column < b.Column + b.ColumnSpan && b.Column < a.Column + a.ColumnSpan && a.Row < b.Row + b.RowSpan && b.Row < a.Row + a.RowSpan;

    private static string Describe(IReadOnlyList<(string Id, GridSlot Slot)> placements)
    {
        StringBuilder text = new();
        foreach ((string id, GridSlot slot) in placements)
        {
            text.Append($"{id}=({slot.Column},{slot.Row},{slot.ColumnSpan}x{slot.RowSpan}) ");
        }

        return text.ToString();
    }

    private sealed record Change(string? TargetId, GridSlot? Target, string? AddedId = null, string? RemovedId = null);

    private sealed class Stats
    {
        public int Operations { get; set; }

        public int Moves { get; set; }

        public int Resizes { get; set; }

        public int Displacing { get; set; }

        public override string ToString() => $"operations={Operations} moves={Moves} resizes={Resizes} displaced={Displacing}";
    }
}
