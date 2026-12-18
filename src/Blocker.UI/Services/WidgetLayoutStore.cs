using System.Text.Json;
using System.Text.Json.Serialization;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;

namespace Blocker.UI.Services;

/// <summary>One widget the user put on the dashboard.</summary>
/// <param name="Key">Contribution key, <c>pluginId/contributionId</c>.</param>
/// <param name="Column">First board column (zero-based).</param>
/// <param name="Row">First board row (zero-based).</param>
/// <param name="Cols">Board columns the widget spans.</param>
/// <param name="Rows">Board rows the widget spans.</param>
internal sealed record WidgetPlacement(string Key, int Column, int Row, int Cols, int Rows)
{
    /// <summary>Gets the slot on the board.</summary>
    public GridSlot Slot => new(Column, Row, Cols, Rows);

    /// <summary>Creates a placement from a slot.</summary>
    /// <param name="key">Contribution key.</param>
    /// <param name="slot">Where the widget is.</param>
    /// <returns>The placement.</returns>
    public static WidgetPlacement At(string key, GridSlot slot) => new(key, slot.Column, slot.Row, slot.ColumnSpan, slot.RowSpan);
}

/// <summary>Persists which widgets the user placed on the dashboard, and where.</summary>
internal interface IWidgetLayoutStore
{
    /// <summary>Reads the saved layout.</summary>
    /// <returns>The placements, or <see langword="null"/> when nothing usable was saved yet.</returns>
    IReadOnlyList<WidgetPlacement>? Load();

    /// <summary>Replaces the saved layout.</summary>
    /// <param name="layout">The placements.</param>
    /// <exception cref="IOException">The layout could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The layout location is not writable.</exception>
    void Save(IReadOnlyList<WidgetPlacement> layout);
}

/// <summary>Stores the widget layout as a JSON file in the user's local application data.</summary>
/// <param name="path">Full path of the JSON file.</param>
internal sealed class WidgetLayoutStore(string path) : IWidgetLayoutStore
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>The size of the first layout format; read for old files only.</summary>
    private enum LegacySize
    {
        Small,
        Wide,
    }

    /// <summary>
    /// Saved placement as written by any version: <c>column</c>, <c>row</c>, <c>width</c> and <c>height</c> in board cells now, <c>cols</c> and
    /// <c>rows</c> (old responsive spans) before the 16-column board, <c>size</c> before spans existed.
    /// </summary>
    private sealed record StoredPlacement(string? Key, int? Column, int? Row, int? Width, int? Height, int? Cols, int? Rows, LegacySize? Size);

    /// <summary>Gets <c>%LOCALAPPDATA%\WindowsDetox\widgets.json</c>.</summary>
    public static string DefaultPath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowsDetox", "widgets.json");

    /// <inheritdoc />
    public IReadOnlyList<WidgetPlacement>? Load()
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            List<StoredPlacement?> saved = ReadElements(File.ReadAllBytes(path), out bool skippedInvalid);
            if (skippedInvalid)
            {
                TryKeepBadCopy();
            }

            List<StoredPlacement> kept = [.. saved
                .Where(p => !string.IsNullOrWhiteSpace(p?.Key))
                .Select(p => p!)
                .DistinctBy(p => p.Key, StringComparer.Ordinal)];
            return skippedInvalid && kept.Count == 0 ? null : ToPlacements(kept);
        }
        catch (JsonException)
        {
            TryKeepBadCopy();
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public void Save(IReadOnlyList<WidgetPlacement> layout)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // A unique temp name keeps concurrent writers (two app instances) from sharing one half-written file.
        string temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (FileStream stream = new(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, layout.Select(p => new StoredPlacement(p.Key, p.Column, p.Row, p.Cols, p.Rows, null, null, null)), Options);
                stream.Flush(flushToDisk: true);   // the data must be on disk before the move, or a power loss can leave an empty file
            }

            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    // Old files hold spans without positions: they are laid out the way the old board showed them. A new file keeps positions;
    // an element without one takes the first free place, so no widget is ever lost.
    private static List<WidgetPlacement> ToPlacements(List<StoredPlacement> stored)
    {
        BoardGrid grid;
        if (!stored.Any(p => p.Width is not null && p.Height is not null))
        {
            grid = BoardGrid.FromLegacy(stored.Select(p => (p.Key!, LegacyCols(p), LegacyRows(p))));
        }
        else
        {
            grid = new BoardGrid(stored.Where(HasPosition).Select(p => (p.Key!, new GridSlot(p.Column!.Value, p.Row!.Value, p.Width!.Value, p.Height!.Value))));
            foreach (StoredPlacement p in stored.Where(p => !HasPosition(p)))
            {
                grid.Add(p.Key!, p.Width ?? LegacyCols(p) * WidgetSpans.CellsPerLegacyColumn, p.Height ?? LegacyRows(p) * WidgetSpans.CellsPerLegacyRow);
            }
        }

        return [.. stored.Select(p => WidgetPlacement.At(p.Key!, grid.SlotOf(p.Key!)))];
    }

    private static bool HasPosition(StoredPlacement p) => p.Column is not null && p.Row is not null && p.Width is not null && p.Height is not null;

    private static int LegacyCols(StoredPlacement p) => Math.Clamp(p.Cols ?? (p.Size == LegacySize.Wide ? 2 : 1), 1, 2);

    private static int LegacyRows(StoredPlacement p) => Math.Clamp(p.Rows ?? 1, 1, 3);

    // One bad element must not discard the rest of the layout, so elements are read one by one.
    private static List<StoredPlacement?> ReadElements(byte[] json, out bool skippedInvalid)
    {
        skippedInvalid = false;
        using JsonDocument document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("The layout file does not contain a list.");
        }

        List<StoredPlacement?> elements = [];
        foreach (JsonElement element in document.RootElement.EnumerateArray())
        {
            try
            {
                elements.Add(element.Deserialize<StoredPlacement>(Options));
            }
            catch (JsonException)
            {
                skippedInvalid = true;
            }
        }

        return elements;
    }

    // The next Save replaces the file, so whatever could not be read is copied aside first. Best effort: failing to keep the
    // copy must not stop the dashboard from starting with defaults.
    private bool TryKeepBadCopy()
    {
        try
        {
            File.Copy(path, path + ".bad", overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
