using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Blocker.UI.Sdk;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>
/// Turns a validated <see cref="UiNode"/> tree into Avalonia visuals. Every colour, font and style comes from the
/// <c>Blocker.*</c> theme resources (referenced dynamically); plugins cannot influence them.
/// </summary>
internal sealed class UiVisualBuilder
{
    /// <summary>Tag of a form's submit button, so a host that scrolls the form can pin the button outside the scroll area.</summary>
    internal const string FormSubmitTag = "Blocker.FormSubmit";

    private readonly Action<UiAction> _raise;
    private readonly bool _animateArrival;
    private readonly TimeGridViewState _timeGridState;
    private readonly Dictionary<string, KeptToggle> _previousToggles;
    private readonly Dictionary<string, KeptToggle> _toggles = [];
    private readonly Dictionary<string, RollingText> _previousValues;
    private readonly Dictionary<string, RollingText> _values = [];
    private bool _heroTaken;

    /// <summary>Initializes a new instance of the <see cref="UiVisualBuilder"/> class.</summary>
    /// <param name="raise">Called when the user interacts with a button, toggle or form.</param>
    /// <param name="flat">
    /// Flat mode for content the host already places on its own surface (dashboard widgets): cards render as plain stacks without
    /// border, background, padding or header (title, subtitle and icon are always dropped, the host draws the identity), and stat
    /// tiles render as value and label without a tile.
    /// </param>
    /// <param name="hostTitle">
    /// Name the host gives a flat card. The card then gets one header row: its own title (or that of its first child) or else this name,
    /// with a leading progress node as a ring or the arrows of a leading month grid at the right.
    /// </param>
    /// <param name="timeGridState">View state that survives re-renders (time grid scroll position); a fresh one when omitted.</param>
    /// <param name="animateArrival">Whether charts and progress bars play their arrival (grow from zero, fade in); only the first render of a view does.</param>
    public UiVisualBuilder(Action<UiAction> raise, bool flat = false, string? hostTitle = null, TimeGridViewState? timeGridState = null, bool animateArrival = false)
    {
        _raise = raise;
        _animateArrival = animateArrival;
        Flat = flat;
        HostTitle = hostTitle;
        _timeGridState = timeGridState ?? new TimeGridViewState();
        _previousToggles = _timeGridState.Toggles;
        _timeGridState.Toggles = _toggles;
        _previousValues = _timeGridState.Values;
        _timeGridState.Values = _values;
    }

    internal bool Flat { get; }

    internal string? HostTitle { get; }

    /// <summary>Builds the header ring of <paramref name="progress"/>; it turns from the value of the previous render to the new one.</summary>
    internal ProgressRing BuildRing(UiProgress progress)
    {
        double share = ChartScale.Ratio(progress.Value, progress.Maximum);
        var ring = new ProgressRing { Text = ProgressRing.Label(progress.Value, progress.Maximum) };
        ring.TurnTo(_timeGridState.RingShare ?? (_animateArrival ? 0 : share), share);
        _timeGridState.RingShare = share;
        return ring;
    }

    internal bool TakeHeroSlot()
    {
        bool available = !_heroTaken;
        _heroTaken = true;
        return available;
    }

    /// <summary>Builds <paramref name="node"/> as an iOS grouped list: the root's children become the rows of one panel.</summary>
    /// <param name="node">The root node.</param>
    /// <returns>The element.</returns>
    public Control BuildGrouped(UiNode node) => GroupedVisuals.BuildList(this, GroupedVisuals.RootChildren(node));

    internal bool InPopover { get; private set; }

    internal void Raise(UiAction action) => _raise(action);

    /// <summary>
    /// Returns the control for <paramref name="node"/>: the one the previous render made for the same id (taken out of the old tree), or
    /// a new one from <paramref name="create"/>. The plugin's state is written without raising an action; a user's flip raises one.
    /// </summary>
    internal T KeepToggle<T>(UiToggle node, Func<T> create)
        where T : ToggleButton
    {
        string id = node.Id;
        if (_toggles.ContainsKey(id) || !_previousToggles.TryGetValue(id, out KeptToggle? kept) || kept.Control is not T)
        {
            kept = new KeptToggle(create());
            KeptToggle wired = kept;
            kept.Control.IsCheckedChanged += (_, _) => RaiseUnlessSettling(wired, UiAction.Toggle(id, wired.Control.IsChecked == true));
        }
        else
        {
            Detach(kept.Control);
        }

        kept.Settling = true;
        kept.Control.IsChecked = node.IsOn;
        kept.Settling = false;
        _toggles[id] = kept;
        return (T)kept.Control;
    }

    /// <summary>Returns the text block that showed the value labelled <paramref name="key"/> in the previous render, or a new one, so a changed number rolls.</summary>
    internal RollingText KeepValue(string key, Func<RollingText> create)
    {
        RollingText block;
        if (_values.ContainsKey(key) || !_previousValues.TryGetValue(key, out RollingText? kept))
        {
            block = create();
        }
        else
        {
            Detach(kept);
            block = kept;
        }

        _values[key] = block;
        return block;
    }

    private void RaiseUnlessSettling(KeptToggle toggle, UiAction action)
    {
        if (!toggle.Settling)
        {
            Raise(action);
        }
    }

    private static void Detach(Control element)
    {
        switch (element.Parent)
        {
            case Panel panel:
                panel.Children.Remove(element);
                break;
            case Decorator decorator:
                decorator.Child = null;
                break;
            case ContentControl host:
                host.Content = null;
                break;
            case ContentPresenter { TemplatedParent: ContentControl templatedHost }:
                templatedHost.Content = null;
                break;
            case ContentPresenter presenter:
                presenter.Content = null;
                break;
        }
    }

    /// <summary>Builds the visual for <paramref name="node"/>.</summary>
    /// <param name="node">The node.</param>
    /// <param name="insideCard">Whether the node is nested in a card (nested tiles use the inset style).</param>
    /// <returns>The element.</returns>
    public Control Build(UiNode node, bool insideCard = false) => node switch
    {
        UiPage page => LayoutVisuals.BuildPage(this, page),
        UiStack stack when ChoiceVisuals.IsTile(stack) => ChoiceVisuals.BuildTile(this, stack),
        UiStack stack => LayoutVisuals.BuildStack(this, stack, insideCard),
        UiGrid grid => LayoutVisuals.BuildGrid(this, grid, insideCard),
        UiCard card => LayoutVisuals.BuildCard(this, card, insideCard),
        UiText text => TextVisuals.BuildText(this, text),
        UiStatTile tile => TextVisuals.BuildStatTile(this, tile, insideCard),
        UiProgress progress => TextVisuals.BuildProgress(progress, _animateArrival),
        UiBarChart chart => ChartVisuals.BuildBarChart(chart, _animateArrival, Flat),
        UiLineChart chart => ChartVisuals.BuildLineChart(chart, _animateArrival, Flat),
        UiDonutChart donut => ChartVisuals.BuildDonutChart(donut, _animateArrival),
        UiHeatmap heatmap => ChartVisuals.BuildHeatmap(heatmap, _animateArrival),
        UiMonthGrid month => MonthGridVisuals.BuildMonthGrid(this, month),
        UiTimeGrid timeGrid => new TimeGridElement(timeGrid, _raise, BuildPopoverContent, _timeGridState),
        UiScene scene => new SceneElement(scene, _raise, _timeGridState.SceneYaws),
        UiGlyph glyph => TextVisuals.BuildGlyph(glyph),
        UiTable table => TableVisuals.BuildTable(table),
        UiButton button => ControlVisuals.BuildButton(this, button),
        UiToggle toggle => ControlVisuals.BuildToggle(this, toggle),
        UiForm form => FormVisuals.BuildForm(this, form),
        _ => Caption("Unsupported element.", UiTone.Danger),
    };

    /// <summary>Builds the card shown instead of plugin content that failed validation.</summary>
    /// <param name="errors">Validation messages.</param>
    /// <returns>The error card.</returns>
    public static Control BuildErrorCard(IReadOnlyList<string> errors)
    {
        var stack = new StackPanel();
        stack.Children.Add(Styled(new TextBlock { Text = "This content can't be shown" }, "Blocker.Text.CardTitle"));
        TextBlock reason = Caption("The plugin sent a layout that failed validation, so the host did not render it.");
        reason.Margin = new Thickness(0, 6, 0, 0);
        stack.Children.Add(reason);
        foreach (string error in errors.Take(3))
        {
            TextBlock line = Styled(new TextBlock { Text = error, Margin = new Thickness(0, 4, 0, 0) }, "Blocker.Text.MonoSmall");
            line.TextWrapping = TextWrapping.Wrap;
            BindResource(line, TextBlock.ForegroundProperty, "Blocker.Danger");
            stack.Children.Add(line);
        }

        var border = new Border { Child = stack };
        Styled(border, "Blocker.CardBorder");
        BindResource(border, Border.BorderBrushProperty, "Blocker.Danger");
        return border;
    }

    // A popover is already a floating card, so a card root contributes its header and children without a second border.
    // Its forms fill the card width instead of shrinking to their content.
    private Control BuildPopoverContent(UiNode node)
    {
        bool before = InPopover;
        InPopover = true;
        try
        {
            return node is UiCard card ? LayoutVisuals.BuildCardStack(this, card) : Build(node, insideCard: true);
        }
        finally
        {
            InPopover = before;
        }
    }
}
