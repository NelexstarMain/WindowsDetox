using System.Collections.ObjectModel;
using Blocker.UI.Services;
using Blocker.UI.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Blocker.UI.ViewModels;

/// <summary>
/// The user's dashboard widgets: which plugin widgets are shown and where each sits on the 16-column <see cref="BoardGrid"/>. Until the user changes the board for
/// the first time, every available widget is shown; afterwards only the chosen ones are, and the choice is saved after every change.
/// </summary>
internal sealed partial class WidgetBoardViewModel : ObservableObject
{
    private readonly IWidgetLayoutStore _store;
    private readonly INavigator _navigator;
    private IReadOnlyList<ContributionViewModel> _available = [];
    private BoardGrid _grid = new([]);
    private List<WidgetPlacement>? _layout;
    private bool _loaded;

    [ObservableProperty]
    private bool _isEditing;

    [ObservableProperty]
    private string? _layoutError;

    /// <summary>Creates the board.</summary>
    /// <param name="store">Where the layout is saved.</param>
    /// <param name="navigator">Opens a widget's plugin page.</param>
    public WidgetBoardViewModel(IWidgetLayoutStore store, INavigator navigator)
    {
        _store = store;
        _navigator = navigator;
        Picker = new WidgetPickerViewModel(this);
    }

    /// <summary>Gets the widgets on the dashboard, in display order.</summary>
    public ObservableCollection<WidgetItemViewModel> Items { get; } = [];

    /// <summary>Gets the widget picker.</summary>
    public WidgetPickerViewModel Picker { get; }

    /// <summary>Gets the widgets the plugins currently offer.</summary>
    public IReadOnlyList<ContributionViewModel> Available => _available;

    /// <summary>Gets whether any plugin offers a widget.</summary>
    public bool HasAvailable => _available.Count > 0;

    /// <summary>Gets whether at least one widget is on the dashboard.</summary>
    public bool HasItems => Items.Count > 0;

    /// <summary>Gets whether to invite the user to add a first widget.</summary>
    public bool ShowEmptyState => HasAvailable && !HasItems;

    /// <summary>Applies the widgets the plugins currently offer; widgets whose plugin is gone are skipped.</summary>
    /// <param name="available">All offered widgets.</param>
    public void Update(IEnumerable<ContributionViewModel> available)
    {
        _available = [.. available];
        if (!_loaded)
        {
            _layout = _store.Load()?.ToList();
            _loaded = true;
        }

        List<WidgetPlacement> wanted = [.. _layout ?? FirstRunLayout()];
        HashSet<string> seen = new(StringComparer.Ordinal);
        List<WidgetPlacement> shown = [.. wanted.Where(p => _available.Any(c => c.Key == p.Key) && seen.Add(p.Key))];
        foreach (string gone in _grid.Placements.Select(p => p.Id).Where(id => !seen.Contains(id)).ToList())
        {
            _grid.Remove(gone);
        }

        foreach (WidgetPlacement placement in shown.Where(p => !_grid.Contains(p.Key)))
        {
            _grid.AddAt(placement.Key, placement.Slot);
        }

        List<WidgetItemViewModel> next = [];
        foreach (WidgetPlacement placement in shown)
        {
            ContributionViewModel contribution = _available.First(c => c.Key == placement.Key);
            WidgetItemViewModel item = Items.FirstOrDefault(i => i.Contribution == contribution) ?? new WidgetItemViewModel(contribution, _grid.SlotOf(placement.Key)) { IsEditing = IsEditing };
            next.Add(item);
        }

        if (!Items.SequenceEqual(next))
        {
            Items.Clear();
            foreach (WidgetItemViewModel item in next)
            {
                Items.Add(item);
            }
        }

        ApplyGrid();
        Changed();
    }

    /// <summary>Adds an available widget at the first free place of the board.</summary>
    /// <param name="contribution">The widget.</param>
    /// <returns><see langword="true"/> when it was added; <see langword="false"/> when it is already there or no longer offered.</returns>
    public bool Add(ContributionViewModel contribution)
    {
        if (Contains(contribution) || !_available.Contains(contribution))
        {
            return false;
        }

        (int cols, int rows) = WidgetSpans.DefaultSize(contribution);
        Items.Add(new WidgetItemViewModel(contribution, _grid.Add(contribution.Key, cols, rows)) { IsEditing = IsEditing });
        Commit();
        return true;
    }

    /// <summary>Moves a widget to another cell; widgets in the way move to the nearest free place. The layout is saved.</summary>
    /// <param name="item">The widget.</param>
    /// <param name="column">First column wanted.</param>
    /// <param name="row">First row wanted.</param>
    /// <returns><see langword="true"/> when something moved.</returns>
    public bool Move(WidgetItemViewModel item, int column, int row) =>
        Items.Contains(item) && Rearrange(grid => grid.Move(item.Contribution.Key, column, row));

    /// <summary>Changes how many cells a widget spans, keeping its top-left cell; widgets in the way move to the nearest free place. The layout is saved.</summary>
    /// <param name="item">The widget.</param>
    /// <param name="cols">Columns wanted, limited to <see cref="BoardGrid.MinCols"/> and the right edge of the board.</param>
    /// <param name="rows">Rows wanted, limited to <see cref="BoardGrid.MinRows"/> through <see cref="BoardGrid.MaxRows"/>.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    public bool Resize(WidgetItemViewModel item, int cols, int rows) =>
        Items.Contains(item) && Rearrange(grid => grid.Resize(item.Contribution.Key, cols, rows));

    /// <summary>Gets whether a widget is on the dashboard.</summary>
    /// <param name="contribution">The widget.</param>
    /// <returns><see langword="true"/> when shown.</returns>
    public bool Contains(ContributionViewModel contribution) => Items.Any(i => i.Contribution == contribution);

    partial void OnIsEditingChanged(bool value)
    {
        foreach (WidgetItemViewModel item in Items)
        {
            item.IsEditing = value;
        }
    }

    [RelayCommand]
    private void ToggleEdit() => IsEditing = !IsEditing;

    [RelayCommand]
    private void Remove(WidgetItemViewModel? item)
    {
        if (item is not null && Items.Remove(item))
        {
            _grid.Remove(item.Contribution.Key);
            Commit();
        }
    }

    [RelayCommand]
    private void Open(WidgetItemViewModel? item)
    {
        if (item is not null && !IsEditing)
        {
            _navigator.GoToPluginPage(item.Contribution.PluginId);
        }
    }

    /// <summary>Turns the visible items into the saved layout (keeping placements of widgets that are temporarily not offered) and saves it.</summary>
    public void Commit()
    {
        _layout =
        [
            .. Items.Select(i => new WidgetPlacement(i.Contribution.Key, i.Column, i.Row, i.Cols, i.Rows)),
            .. (_layout ?? []).Where(p => !_available.Any(c => c.Key == p.Key)),
        ];
        try
        {
            _store.Save(_layout);
            LayoutError = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LayoutError = $"Could not save the widget layout: {ex.Message}";
        }

        Changed();
    }

    private List<WidgetPlacement> FirstRunLayout()
    {
        _grid = new BoardGrid([]);
        return [.. BoardGrid.FromLegacy(_available.Select(c => (c.Key, 1, WidgetSpans.DefaultRows(c.Node)))).Placements.Select(p => WidgetPlacement.At(p.Id, p.Slot))];
    }

    private bool Rearrange(Action<BoardGrid> change)
    {
        List<(string Id, GridSlot Slot)> before = [.. _grid.Placements];
        change(_grid);
        if (before.SequenceEqual(_grid.Placements))
        {
            return false;
        }

        ApplyGrid();
        Commit();
        return true;
    }

    private void ApplyGrid()
    {
        foreach (WidgetItemViewModel item in Items)
        {
            item.Place(_grid.SlotOf(item.Contribution.Key));
        }
    }

    private void Changed()
    {
        OnPropertyChanged(nameof(HasAvailable));
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(ShowEmptyState));
        Picker.Refresh();
    }
}

/// <summary>A widget on the dashboard with its cell position, size and edit state.</summary>
internal sealed partial class WidgetItemViewModel : ObservableObject
{
    [ObservableProperty]
    private int _column;

    [ObservableProperty]
    private int _row;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpanLabel))]
    private int _cols;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpanLabel))]
    private int _rows;

    [ObservableProperty]
    private bool _isEditing;

    /// <summary>Creates the item.</summary>
    /// <param name="contribution">The plugin widget.</param>
    /// <param name="slot">Where the widget sits on the board.</param>
    public WidgetItemViewModel(ContributionViewModel contribution, GridSlot slot)
    {
        Contribution = contribution;
        (_column, _row, _cols, _rows) = (slot.Column, slot.Row, slot.ColumnSpan, slot.RowSpan);
        contribution.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ContributionViewModel.Icon))
            {
                OnPropertyChanged(nameof(Icon));
                OnPropertyChanged(nameof(HasIcon));
            }
        };
    }

    /// <summary>Gets the plugin widget.</summary>
    public ContributionViewModel Contribution { get; }

    /// <summary>Gets the SVG path data of the plugin icon, if it has one.</summary>
    public string? Icon => Contribution.Icon;

    /// <summary>Gets whether the plugin has an icon.</summary>
    public bool HasIcon => !string.IsNullOrEmpty(Contribution.Icon);

    /// <summary>Gets the size as <c>columns × rows</c>.</summary>
    public string SpanLabel => WidgetSpans.Label(Cols, Rows);

    /// <summary>Takes the position and size the board decided on.</summary>
    /// <param name="slot">The slot.</param>
    public void Place(GridSlot slot)
    {
        (Column, Row, Cols, Rows) = (slot.Column, slot.Row, slot.ColumnSpan, slot.RowSpan);
    }
}
