using System.Text.RegularExpressions;

namespace Blocker.UI.Sdk;

/// <summary>Limits enforced on every UI tree received from a plugin.</summary>
/// <param name="MaxDepth">Maximum nesting depth.</param>
/// <param name="MaxNodes">Maximum number of nodes (including form fields, data points and table rows).</param>
/// <param name="MaxTextLength">Maximum length of any string.</param>
/// <param name="MaxItems">Maximum number of chart points, table rows or select options in one element.</param>
public sealed record UiLimits(int MaxDepth, int MaxNodes, int MaxTextLength, int MaxItems)
{
    /// <summary>Gets the default limits used by the host.</summary>
    public static UiLimits Default { get; } = new(MaxDepth: 16, MaxNodes: 2000, MaxTextLength: 2000, MaxItems: 500);
}

/// <summary>Result of <see cref="UiTreeValidator.Validate"/>.</summary>
/// <param name="Errors">Human-readable problems; empty when the tree is valid.</param>
public sealed record UiValidationResult(IReadOnlyList<string> Errors)
{
    /// <summary>Gets whether the tree passed validation.</summary>
    public bool IsValid => Errors.Count == 0;
}

/// <summary>
/// Validates plugin-supplied UI trees before rendering. The host rejects (and does not render) any invalid
/// tree, so a plugin cannot exhaust UI resources or inject control characters into the interface.
/// </summary>
public static partial class UiTreeValidator
{
    private const int MaxSeries = 6;
    private const int MaxHeatmapRows = 12;
    private const int MaxHeatmapColumns = 24;
    private const int MaxGlyphPathLength = 4096;
    private const int MaxColumns = 12;
    private const int MaxGridColumns = 6;
    private const int MaxNavigationTitle = 32;
    private const int MonthGridColumns = 7;
    private const int MaxMonthMarkers = 99;
    private const int MaxMonthChips = 4;
    private const int MaxChipOptions = 4;
    private const int MinutesPerDay = 1440;
    private const int MaxSceneTiles = 24;
    private const int MaxSceneModels = 128;
    private const int MaxSceneModelFaces = 400;
    private const int MaxSceneFaces = 12000;
    private const int MaxSceneFaceVertices = 16;

    /// <summary>Checks SVG path data as accepted for <see cref="UiGlyph"/> and plugin icons: 1-4096 characters of path commands, numbers, spaces and commas.</summary>
    /// <param name="pathData">Path data.</param>
    /// <returns><see langword="true"/> when the data is acceptable.</returns>
    public static bool IsValidPathData(string? pathData) =>
        !string.IsNullOrWhiteSpace(pathData) && pathData.Length <= MaxGlyphPathLength && pathData.All(IsGlyphPathChar);

    private static bool IsGlyphPathChar(char c) =>
        char.IsAsciiDigit(c) || c is ' ' or ',' or '.' or '-' or '+' or 'e' or 'E'
        || "MmLlHhVvCcSsQqTtAaZz".Contains(c, StringComparison.Ordinal);

    /// <summary>Validates <paramref name="root"/> against <paramref name="limits"/>.</summary>
    /// <param name="root">Root node.</param>
    /// <param name="limits">Limits; <see langword="null"/> uses <see cref="UiLimits.Default"/>.</param>
    /// <returns>The validation result.</returns>
    public static UiValidationResult Validate(UiNode? root, UiLimits? limits = null)
    {
        var walker = new Walker(limits ?? UiLimits.Default);
        if (root is null)
        {
            walker.Errors.Add("The UI tree is null.");
        }
        else
        {
            walker.Visit(root, depth: 1, isRoot: true);
        }

        return new UiValidationResult(walker.Errors);
    }

    /// <summary>Validates a navigation entry.</summary>
    /// <param name="item">Entry to validate.</param>
    /// <returns>The validation result.</returns>
    public static UiValidationResult ValidateNavigation(UiNavigationItem? item)
    {
        List<string> errors = [];
        if (item is null)
        {
            errors.Add("Navigation item is null.");
        }
        else if (string.IsNullOrWhiteSpace(item.Title) || item.Title.Length > MaxNavigationTitle || ContainsControlCharacters(item.Title))
        {
            errors.Add($"Navigation title must be 1-{MaxNavigationTitle} printable characters.");
        }
        else if (!Enum.IsDefined(item.Icon))
        {
            errors.Add("Navigation icon is not a defined UiIcon.");
        }

        return new UiValidationResult(errors);
    }

    private static bool ContainsControlCharacters(string text)
    {
        foreach (char c in text)
        {
            if (char.IsControl(c) && c is not '\n' and not '\t')
            {
                return true;
            }
        }

        return false;
    }

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_-]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex ElementIdPattern();

    private sealed class Walker(UiLimits limits)
    {
        private readonly HashSet<string> _ids = new(StringComparer.Ordinal);
        private int _nodeCount;

        public List<string> Errors { get; } = [];

        public void Visit(UiNode node, int depth, bool isRoot)
        {
            if (node is null)
            {
                Errors.Add("A child node is null.");
                return;
            }

            if (depth > limits.MaxDepth)
            {
                Errors.Add($"Tree exceeds the maximum depth of {limits.MaxDepth}.");
                return;
            }

            if (!Count(1))
            {
                return;
            }

            switch (node)
            {
                case UiPage page:
                    if (!isRoot)
                    {
                        Errors.Add("UiPage is only allowed as the root node.");
                    }

                    RequiredText(page.Title, "UiPage.Title");
                    OptionalText(page.Subtitle, "UiPage.Subtitle");
                    Children(page.Children, depth);
                    break;
                case UiStack stack:
                    Defined(stack.Orientation, "UiStack.Orientation");
                    Defined(stack.Gap, "UiStack.Gap");
                    Children(stack.Children, depth);
                    break;
                case UiGrid grid:
                    if (grid.Columns is < 1 or > MaxGridColumns)
                    {
                        Errors.Add($"UiGrid.Columns must be between 1 and {MaxGridColumns}.");
                    }

                    Children(grid.Children, depth);
                    break;
                case UiCard card:
                    OptionalText(card.Title, "UiCard.Title");
                    OptionalText(card.Subtitle, "UiCard.Subtitle");
                    OptionalIcon(card.Icon, "UiCard.Icon");
                    Children(card.Children, depth);
                    break;
                case UiText text:
                    RequiredText(text.Text, "UiText.Text");
                    Defined(text.Style, "UiText.Style");
                    Defined(text.Tone, "UiText.Tone");
                    break;
                case UiStatTile stat:
                    RequiredText(stat.Label, "UiStatTile.Label");
                    RequiredText(stat.Value, "UiStatTile.Value");
                    OptionalText(stat.Caption, "UiStatTile.Caption");
                    Defined(stat.Tone, "UiStatTile.Tone");
                    OptionalIcon(stat.Icon, "UiStatTile.Icon");
                    break;
                case UiProgress progress:
                    if (!double.IsFinite(progress.Maximum) || progress.Maximum <= 0)
                    {
                        Errors.Add("UiProgress.Maximum must be a positive finite number.");
                    }
                    else if (!double.IsFinite(progress.Value) || progress.Value < 0 || progress.Value > progress.Maximum)
                    {
                        Errors.Add("UiProgress.Value must be between 0 and Maximum.");
                    }

                    OptionalText(progress.Label, "UiProgress.Label");
                    Defined(progress.Tone, "UiProgress.Tone");
                    break;
                case UiBarChart bar:
                    OptionalText(bar.Title, "UiBarChart.Title");
                    OptionalText(bar.ValueSuffix, "UiBarChart.ValueSuffix");
                    Points(bar.Points, "UiBarChart.Points");
                    break;
                case UiLineChart line:
                    OptionalText(line.Title, "UiLineChart.Title");
                    OptionalText(line.ValueSuffix, "UiLineChart.ValueSuffix");
                    if (line.Series is null || line.Series.Count is 0 or > MaxSeries)
                    {
                        Errors.Add($"UiLineChart.Series must contain 1-{MaxSeries} series.");
                        break;
                    }

                    foreach (UiSeries series in line.Series)
                    {
                        if (series is null)
                        {
                            Errors.Add("UiLineChart.Series contains null.");
                            continue;
                        }

                        RequiredText(series.Name, "UiSeries.Name");
                        Points(series.Points, "UiSeries.Points");
                    }

                    break;
                case UiDonutChart donut:
                    OptionalText(donut.Title, "UiDonutChart.Title");
                    OptionalText(donut.CenterValue, "UiDonutChart.CenterValue");
                    OptionalText(donut.CenterLabel, "UiDonutChart.CenterLabel");
                    Points(donut.Slices, "UiDonutChart.Slices");
                    if (donut.Slices is { Count: > MaxSeries })
                    {
                        Errors.Add($"UiDonutChart.Slices must contain at most {MaxSeries} slices.");
                    }
                    else if (donut.Slices is not null && donut.Slices.Any(p => p is not null && p.Value < 0))
                    {
                        Errors.Add("UiDonutChart.Slices values must be non-negative.");
                    }

                    break;
                case UiHeatmap heatmap:
                    Heatmap(heatmap);
                    break;
                case UiMonthGrid month:
                    MonthGrid(month);
                    break;
                case UiTimeGrid timeGrid:
                    TimeGrid(timeGrid, depth);
                    break;
                case UiScene scene:
                    Scene(scene);
                    break;
                case UiGlyph glyph:
                    if (!IsValidPathData(glyph.PathData))
                    {
                        Errors.Add($"UiGlyph.PathData must be 1-{MaxGlyphPathLength} characters of path commands (MLHVCSQTAZ), numbers, spaces and commas.");
                    }

                    if (!double.IsFinite(glyph.Size) || glyph.Size is < 12 or > 96)
                    {
                        Errors.Add("UiGlyph.Size must be between 12 and 96.");
                    }

                    Defined(glyph.Tone, "UiGlyph.Tone");
                    break;
                case UiTable table:
                    Table(table);
                    break;
                case UiButton button:
                    Button(button);
                    break;
                case UiToggle toggle:
                    Id(toggle.Id);
                    RequiredText(toggle.Label, "UiToggle.Label");
                    OptionalText(toggle.Description, "UiToggle.Description");
                    break;
                case UiForm form:
                    Form(form);
                    break;
                default:
                    Errors.Add($"Unsupported node type '{node.GetType().Name}'.");
                    break;
            }
        }

        private bool Count(int amount)
        {
            _nodeCount += amount;
            if (_nodeCount > limits.MaxNodes)
            {
                if (_nodeCount - amount <= limits.MaxNodes)
                {
                    Errors.Add($"Tree exceeds the maximum of {limits.MaxNodes} nodes.");
                }

                return false;
            }

            return true;
        }

        private void Children(IReadOnlyList<UiNode>? children, int depth)
        {
            if (children is null)
            {
                Errors.Add("Children collection is null.");
                return;
            }

            foreach (UiNode child in children)
            {
                Visit(child, depth + 1, isRoot: false);
            }
        }

        private void Heatmap(UiHeatmap heatmap)
        {
            OptionalText(heatmap.Title, "UiHeatmap.Title");
            OptionalText(heatmap.ValueSuffix, "UiHeatmap.ValueSuffix");
            if (heatmap.RowLabels is null || heatmap.RowLabels.Count is 0 or > MaxHeatmapRows
                || heatmap.ColumnLabels is null || heatmap.ColumnLabels.Count is 0 or > MaxHeatmapColumns)
            {
                Errors.Add($"UiHeatmap needs 1-{MaxHeatmapRows} row labels and 1-{MaxHeatmapColumns} column labels.");
                return;
            }

            foreach (string label in heatmap.RowLabels.Concat(heatmap.ColumnLabels))
            {
                if (label is null)
                {
                    Errors.Add("UiHeatmap labels must not be null.");
                    return;
                }

                OptionalText(label, "UiHeatmap label");
            }

            if (heatmap.Values is null || heatmap.Values.Count != heatmap.RowLabels.Count
                || heatmap.Values.Any(row => row is null || row.Count != heatmap.ColumnLabels.Count))
            {
                Errors.Add("UiHeatmap.Values must have one row per row label and one value per column label.");
                return;
            }

            if (heatmap.Values.Any(row => row.Any(v => !double.IsFinite(v) || v < 0)))
            {
                Errors.Add("UiHeatmap.Values must be finite and non-negative.");
            }
        }

        private void MonthGrid(UiMonthGrid month)
        {
            OptionalText(month.Title, "UiMonthGrid.Title");
            if (month.WeekdayLabels is null || month.WeekdayLabels.Count != MonthGridColumns)
            {
                Errors.Add($"UiMonthGrid.WeekdayLabels must contain exactly {MonthGridColumns} labels.");
                return;
            }

            foreach (string label in month.WeekdayLabels)
            {
                RequiredText(label, "UiMonthGrid.WeekdayLabels");
            }

            if ((month.PreviousId is null) != (month.NextId is null))
            {
                Errors.Add("UiMonthGrid.PreviousId and NextId must be set together.");
            }
            else if (month.PreviousId is not null)
            {
                Id(month.PreviousId);
                Id(month.NextId);
            }

            if (month.Cells is null || month.Cells.Count is 0 or > MonthGridColumns * 6 || month.Cells.Count % MonthGridColumns != 0)
            {
                Errors.Add($"UiMonthGrid.Cells must contain 1-6 weeks ({MonthGridColumns} cells per week).");
                return;
            }

            if (!Count(month.Cells.Count))
            {
                return;
            }

            foreach (UiMonthCell cell in month.Cells)
            {
                if (cell is null)
                {
                    Errors.Add("UiMonthGrid.Cells contains null.");
                    continue;
                }

                Id(cell.Id);
                if (cell.Day is < 1 or > 31)
                {
                    Errors.Add("UiMonthCell.Day must be between 1 and 31.");
                }

                if (cell.Markers is < 0 or > MaxMonthMarkers)
                {
                    Errors.Add($"UiMonthCell.Markers must be between 0 and {MaxMonthMarkers}.");
                }

                Defined(cell.Tone, "UiMonthCell.Tone");
                OptionalText(cell.Description, "UiMonthCell.Description");
                if (cell.Chips is not null)
                {
                    if (cell.Chips.Count > MaxMonthChips)
                    {
                        Errors.Add($"UiMonthCell.Chips must contain at most {MaxMonthChips} labels.");
                    }

                    foreach (string chip in cell.Chips)
                    {
                        RequiredText(chip, "UiMonthCell.Chips");
                    }
                }
            }
        }

        private void Scene(UiScene scene)
        {
            Id(scene.Id);
            OptionalText(scene.Label, "UiScene.Label");
            if (scene.Columns is < 1 or > MaxSceneTiles || scene.Rows is < 1 or > MaxSceneTiles)
            {
                Errors.Add($"UiScene.Columns and Rows must be between 1 and {MaxSceneTiles}.");
                return;
            }

            if (!double.IsFinite(scene.Height) || scene.Height is < 64 or > 720)
            {
                Errors.Add("UiScene.Height must be between 64 and 720.");
            }

            Colour(scene.GroundColor, "UiScene.GroundColor");
            if (scene.Sun is { } sun && (!double.IsFinite(sun.Azimuth) || sun.Azimuth is < 0 or > 360 || !double.IsFinite(sun.Elevation) || sun.Elevation is < 5 or > 90))
            {
                Errors.Add("UiSceneSun.Azimuth must be between 0 and 360 and Elevation between 5 and 90.");
            }

            HashSet<string> keys = SceneModels(scene.Models);
            if (scene.Items is null || !Count(scene.Items.Count))
            {
                if (scene.Items is null)
                {
                    Errors.Add("UiScene.Items is required.");
                }

                return;
            }

            var occupied = new HashSet<int>();
            foreach (UiSceneItem item in scene.Items)
            {
                if (item is null)
                {
                    Errors.Add("UiScene.Items contains null.");
                    continue;
                }

                Id(item.Id);
                OptionalText(item.Label, "UiSceneItem.Label");
                if (item.Model is null || !keys.Contains(item.Model))
                {
                    Errors.Add($"UiSceneItem '{item.Id}' uses an unknown model.");
                }

                if (item.Column < 0 || item.Column >= scene.Columns || item.Row < 0 || item.Row >= scene.Rows)
                {
                    Errors.Add($"UiSceneItem '{item.Id}' lies outside the grid.");
                }
                else if (!occupied.Add((item.Row * MaxSceneTiles) + item.Column))
                {
                    Errors.Add($"UiSceneItem '{item.Id}' stands on the same tile as another item.");
                }

                if (item.Rotation is < 0 or > 3)
                {
                    Errors.Add("UiSceneItem.Rotation must be between 0 and 3.");
                }

                if (!double.IsFinite(item.Scale) || item.Scale is < 0.25 or > 2)
                {
                    Errors.Add("UiSceneItem.Scale must be between 0.25 and 2.");
                }
            }
        }

        private HashSet<string> SceneModels(IReadOnlyList<UiSceneModel>? models)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            if (models is null || models.Count > MaxSceneModels)
            {
                Errors.Add($"UiScene.Models must contain at most {MaxSceneModels} models.");
                return keys;
            }

            int totalFaces = 0;
            foreach (UiSceneModel model in models)
            {
                if (model is null)
                {
                    Errors.Add("UiScene.Models contains null.");
                    continue;
                }

                if (model.Key is null || !ElementIdPattern().IsMatch(model.Key))
                {
                    Errors.Add($"UiSceneModel key '{model.Key}' is invalid (letter first, then letters, digits, '_' or '-', max 64).");
                }
                else if (!keys.Add(model.Key))
                {
                    Errors.Add($"UiSceneModel key '{model.Key}' is used more than once.");
                }

                if (model.Faces is null || model.Faces.Count is < 1 or > MaxSceneModelFaces)
                {
                    Errors.Add($"UiSceneModel.Faces must contain 1-{MaxSceneModelFaces} faces.");
                    continue;
                }

                totalFaces += model.Faces.Count;
                if (totalFaces > MaxSceneFaces)
                {
                    Errors.Add($"UiScene models exceed {MaxSceneFaces} faces in total.");
                    return keys;
                }

                foreach (UiSceneFace face in model.Faces)
                {
                    SceneFace(face);
                }
            }

            return keys;
        }

        private void SceneFace(UiSceneFace? face)
        {
            if (face is null)
            {
                Errors.Add("UiSceneModel.Faces contains null.");
                return;
            }

            Colour(face.Color, "UiSceneFace.Color");
            if (!double.IsFinite(face.Transparency) || face.Transparency is < 0 or > 0.95)
            {
                Errors.Add("UiSceneFace.Transparency must be between 0 and 0.95.");
            }

            IReadOnlyList<double>? p = face.Points;
            if (p is null || p.Count % 3 != 0 || p.Count / 3 is < 3 or > MaxSceneFaceVertices)
            {
                Errors.Add($"UiSceneFace.Points must hold 3-{MaxSceneFaceVertices} x, y, z triples.");
                return;
            }

            for (int i = 0; i < p.Count; i += 3)
            {
                double x = p[i], y = p[i + 1], z = p[i + 2];
                if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z) || Math.Abs(x) > 1 || Math.Abs(z) > 1 || y is < -0.5 or > 8)
                {
                    Errors.Add("UiSceneFace.Points must be finite with x and z within -1..1 and y within -0.5..8.");
                    return;
                }
            }
        }

        private void Colour(string? colour, string name)
        {
            if (colour is not { Length: 7 } || colour[0] != '#' || !colour[1..].All(char.IsAsciiHexDigit))
            {
                Errors.Add($"{name} must be a colour in the form #RRGGBB.");
            }
        }

        private void TimeGrid(UiTimeGrid grid, int depth)
        {
            Id(grid.Id);
            if (grid.Days is null || grid.Days.Count is < 1 or > MonthGridColumns)
            {
                Errors.Add($"UiTimeGrid.Days must contain 1-{MonthGridColumns} columns.");
                return;
            }

            foreach (UiTimeGridDay day in grid.Days)
            {
                if (day is null)
                {
                    Errors.Add("UiTimeGrid.Days contains null.");
                    continue;
                }

                Id(day.Id);
                RequiredText(day.Label, "UiTimeGridDay.Label");
                if (day.Number is < 0 or > 9999)
                {
                    Errors.Add("UiTimeGridDay.Number must be between 0 and 9999.");
                }
            }

            if (grid.SnapMinutes is not (5 or 10 or 15 or 30 or 60))
            {
                Errors.Add("UiTimeGrid.SnapMinutes must be 5, 10, 15, 30 or 60.");
            }

            if (grid.NowMinute is < 0 or >= MinutesPerDay || grid.ScrollToMinute is < 0 or >= MinutesPerDay)
            {
                Errors.Add("UiTimeGrid.NowMinute and ScrollToMinute must be between 0 and 1439.");
            }

            if (grid.Events is null || !Count(grid.Events.Count))
            {
                if (grid.Events is null)
                {
                    Errors.Add("UiTimeGrid.Events is required.");
                }

                return;
            }

            foreach (UiTimeGridEvent block in grid.Events)
            {
                if (block is null)
                {
                    Errors.Add("UiTimeGrid.Events contains null.");
                    continue;
                }

                Id(block.Id);
                RequiredText(block.Title, "UiTimeGridEvent.Title");
                OptionalText(block.Detail, "UiTimeGridEvent.Detail");
                Defined(block.Tone, "UiTimeGridEvent.Tone");
                if (block.ColorSlot is < 0 or > UiTimeGridEvent.MaxColorSlot)
                {
                    Errors.Add("UiTimeGridEvent.ColorSlot must be between 0 and UiTimeGridEvent.MaxColorSlot.");
                }

                if (block.Day < 0 || block.Day >= grid.Days.Count)
                {
                    Errors.Add("UiTimeGridEvent.Day must index one of UiTimeGrid.Days.");
                }

                if (!IsValidSpan(block.StartMinute, block.EndMinute))
                {
                    Errors.Add("UiTimeGridEvent must satisfy 0 <= StartMinute < EndMinute <= 1440.");
                }
            }

            bool hasPending = grid.PendingDay is not null || grid.PendingStartMinute is not null || grid.PendingEndMinute is not null;
            if (hasPending && (grid.PendingDay is not { } pendingDay || pendingDay < 0 || pendingDay >= grid.Days.Count
                || grid.PendingStartMinute is not { } pendingStart || grid.PendingEndMinute is not { } pendingEnd || !IsValidSpan(pendingStart, pendingEnd)))
            {
                Errors.Add("UiTimeGrid.PendingDay, PendingStartMinute and PendingEndMinute must be set together and describe a valid block.");
            }

            if (grid.Popover is null)
            {
                if (grid.PopoverAnchorId is not null || grid.DismissId is not null)
                {
                    Errors.Add("UiTimeGrid.PopoverAnchorId and DismissId require a Popover.");
                }

                return;
            }

            if (grid.PopoverAnchorId is null || grid.DismissId is null)
            {
                Errors.Add("UiTimeGrid.Popover requires PopoverAnchorId and DismissId.");
                return;
            }

            Id(grid.DismissId);
            bool anchorExists = grid.PopoverAnchorId == grid.Id ? hasPending : grid.Events.Any(e => e?.Id == grid.PopoverAnchorId);
            if (!anchorExists)
            {
                Errors.Add("UiTimeGrid.PopoverAnchorId must name one of the events, or the grid itself together with a pending block.");
            }

            if (ContainsTimeGrid(grid.Popover))
            {
                Errors.Add("UiTimeGrid.Popover cannot contain another UiTimeGrid.");
                return;
            }

            Visit(grid.Popover, depth + 1, isRoot: false);
        }

        private static bool IsValidSpan(int start, int end) => start >= 0 && start < end && end <= MinutesPerDay;

        private static bool ContainsTimeGrid(UiNode node) => node switch
        {
            UiTimeGrid => true,
            UiStack stack => stack.Children?.Any(c => c is not null && ContainsTimeGrid(c)) == true,
            UiGrid grid => grid.Children?.Any(c => c is not null && ContainsTimeGrid(c)) == true,
            UiCard card => card.Children?.Any(c => c is not null && ContainsTimeGrid(c)) == true,
            _ => false,
        };

        private void Points(IReadOnlyList<UiDataPoint>? points, string name)
        {
            if (points is null || points.Count > limits.MaxItems)
            {
                Errors.Add($"{name} must contain at most {limits.MaxItems} points.");
                return;
            }

            if (!Count(points.Count))
            {
                return;
            }

            foreach (UiDataPoint point in points)
            {
                if (point is null)
                {
                    Errors.Add($"{name} contains null.");
                    continue;
                }

                RequiredText(point.Label, $"{name}.Label");
                if (!double.IsFinite(point.Value))
                {
                    Errors.Add($"{name} contains a non-finite value.");
                }
            }
        }

        private void Table(UiTable table)
        {
            if (table.Columns is null || table.Columns.Count is 0 or > MaxColumns)
            {
                Errors.Add($"UiTable.Columns must contain 1-{MaxColumns} columns.");
                return;
            }

            foreach (UiTableColumn column in table.Columns)
            {
                if (column is null)
                {
                    Errors.Add("UiTable.Columns contains null.");
                    return;
                }

                RequiredText(column.Header, "UiTableColumn.Header");
                Defined(column.Alignment, "UiTableColumn.Alignment");
            }

            if (table.Rows is null || table.Rows.Count > limits.MaxItems)
            {
                Errors.Add($"UiTable.Rows must contain at most {limits.MaxItems} rows.");
                return;
            }

            if (!Count(table.Rows.Count))
            {
                return;
            }

            foreach (UiTableRow row in table.Rows)
            {
                if (row?.Cells is null || row.Cells.Count != table.Columns.Count)
                {
                    Errors.Add("Every UiTableRow must have exactly one cell per column.");
                    return;
                }

                foreach (string cell in row.Cells)
                {
                    OptionalText(cell, "UiTableRow.Cells");
                }
            }
        }

        private void Button(UiButton button)
        {
            Id(button.Id);
            RequiredText(button.Label, "UiButton.Label");
            Defined(button.Variant, "UiButton.Variant");
            OptionalIcon(button.Icon, "UiButton.Icon");
            OptionalText(button.ShortLabel, "UiButton.ShortLabel");
            if (button.IconOnly && button.Icon is null)
            {
                Errors.Add("UiButton.IconOnly requires an Icon.");
            }
        }

        private void Form(UiForm form)
        {
            Id(form.Id);
            RequiredText(form.SubmitLabel, "UiForm.SubmitLabel");
            if (form.FooterAction is { } footer)
            {
                Button(footer);
            }

            if (form.Fields is null || form.Fields.Count is 0 || form.Fields.Count > limits.MaxItems)
            {
                Errors.Add($"UiForm.Fields must contain 1-{limits.MaxItems} fields.");
                return;
            }

            if (!Count(form.Fields.Count))
            {
                return;
            }

            foreach (UiFormField field in form.Fields)
            {
                if (field is null)
                {
                    Errors.Add("UiForm.Fields contains null.");
                    continue;
                }

                Id(field.Id);
                RequiredText(field.Label, "UiFormField.Label");
                FieldStyle(field);
                switch (field)
                {
                    case UiTextField text:
                        if (text.MaxLength is < 1 || text.MaxLength > limits.MaxTextLength)
                        {
                            Errors.Add($"UiTextField.MaxLength must be between 1 and {limits.MaxTextLength}.");
                        }

                        OptionalText(text.Value, "UiTextField.Value");
                        OptionalText(text.Placeholder, "UiTextField.Placeholder");
                        if (text.Value is not null && text.Value.Length > text.MaxLength)
                        {
                            Errors.Add("UiTextField.Value is longer than MaxLength.");
                        }

                        break;
                    case UiNumberField number:
                        if (!double.IsFinite(number.Minimum) || !double.IsFinite(number.Maximum) || !double.IsFinite(number.Step)
                            || number.Minimum > number.Maximum || number.Step <= 0
                            || !double.IsFinite(number.Value) || number.Value < number.Minimum || number.Value > number.Maximum)
                        {
                            Errors.Add("UiNumberField requires finite Minimum <= Value <= Maximum and a positive Step.");
                        }

                        break;
                    case UiSelectField select:
                        if (select.Options is null || select.Options.Count is 0 || select.Options.Count > limits.MaxItems)
                        {
                            Errors.Add($"UiSelectField.Options must contain 1-{limits.MaxItems} options.");
                            break;
                        }

                        foreach (UiOption option in select.Options)
                        {
                            if (option is null)
                            {
                                Errors.Add("UiSelectField.Options contains null.");
                                continue;
                            }

                            RequiredText(option.Value, "UiOption.Value");
                            RequiredText(option.Label, "UiOption.Label");
                        }

                        if (select.SelectedValue is not null && !select.Options.Any(o => o is not null && string.Equals(o.Value, select.SelectedValue, StringComparison.Ordinal)))
                        {
                            Errors.Add("UiSelectField.SelectedValue must match one of the options.");
                        }

                        break;
                    case UiCheckboxField:
                        break;
                    case UiNoteField note:
                        RequiredText(note.Text, "UiNoteField.Text");
                        OptionalText(note.Detail, "UiNoteField.Detail");
                        OptionalIcon(note.Icon, "UiNoteField.Icon");
                        break;
                    default:
                        Errors.Add($"Unsupported form field type '{field.GetType().Name}'.");
                        break;
                }
            }
        }

        private void FieldStyle(UiFormField field)
        {
            Defined(field.Style, "UiFormField.Style");
            bool allowed = field.Style switch
            {
                UiFieldStyle.Title or UiFieldStyle.Compact => field is UiTextField,
                UiFieldStyle.Chips => field is UiSelectField { Options.Count: >= 2 and <= MaxChipOptions },
                _ => true,
            };
            if (!allowed)
            {
                Errors.Add($"UiFormField.Style '{field.Style}' does not fit {field.GetType().Name} (Title and Compact need a text field, Chips a select with 2-{MaxChipOptions} options).");
            }
        }

        private void Id(string? id)
        {
            if (id is null || !ElementIdPattern().IsMatch(id))
            {
                Errors.Add($"Element id '{id}' is invalid (letter first, then letters, digits, '_' or '-', max 64).");
            }
            else if (!_ids.Add(id))
            {
                Errors.Add($"Element id '{id}' is used more than once.");
            }
        }

        private void RequiredText(string? text, string name)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                Errors.Add($"{name} is required.");
                return;
            }

            OptionalText(text, name);
        }

        private void OptionalText(string? text, string name)
        {
            if (text is null)
            {
                return;
            }

            if (text.Length > limits.MaxTextLength)
            {
                Errors.Add($"{name} exceeds {limits.MaxTextLength} characters.");
            }
            else if (ContainsControlCharacters(text))
            {
                Errors.Add($"{name} contains control characters.");
            }
        }

        private void OptionalIcon(UiIcon? icon, string name)
        {
            if (icon is { } value && !Enum.IsDefined(value))
            {
                Errors.Add($"{name} is not a defined UiIcon.");
            }
        }

        private void Defined<TEnum>(TEnum value, string name)
            where TEnum : struct, Enum
        {
            if (!Enum.IsDefined(value))
            {
                Errors.Add($"{name} has an undefined value.");
            }
        }
    }
}
