using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Blocker.UI.Sdk;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Pages, stacks, rows, grids and cards: the containers that arrange other nodes.</summary>
internal static class LayoutVisuals
{
    private const double CardContentGap = 12;
    private const double FlatContentGap = 10;
    private const double PageGap = 16;
    private const double FlatTaskHeight = 42;
    private const string TaskRowTag = "Blocker.TaskRow";
    private const double FlexibleChartMinHeight = 64;
    private const double FlexibleChartMaxHeight = 320;
    private const double RowMaxWidth = 640;
    private const double DismissRestingOpacity = 0;

    internal static Control BuildPage(UiVisualBuilder owner, UiPage page)
    {
        var root = new StackPanel();
        root.Children.Add(Styled(new TextBlock { Text = page.Title }, "Blocker.Text.Display"));
        if (!string.IsNullOrWhiteSpace(page.Subtitle))
        {
            TextBlock subtitle = Styled(new TextBlock { Text = page.Subtitle, Margin = new Thickness(0, 4, 0, 0) }, "Blocker.Text.Subtitle");
            root.Children.Add(subtitle);
        }

        var content = new StackPanel { Spacing = PageGap, Margin = new Thickness(0, 24, 0, 0) };
        foreach (UiNode section in OnGlass(page.Children))
        {
            content.Children.Add(owner.Build(section));
        }

        root.Children.Add(content);
        return root;
    }

    // Nothing is written straight on the landscape: neighbouring nodes that bring no surface of their own share one card.
    private static IEnumerable<UiNode> OnGlass(IReadOnlyList<UiNode> children)
    {
        List<UiNode> loose = [];
        foreach (UiNode child in children)
        {
            if (!HasSurface(child))
            {
                loose.Add(child);
                continue;
            }

            if (loose.Count > 0)
            {
                yield return new UiCard([.. loose]);
                loose.Clear();
            }

            yield return child;
        }

        if (loose.Count > 0)
        {
            yield return new UiCard([.. loose]);
        }
    }

    private static bool HasSurface(UiNode node) => node is UiCard or UiStatTile
        || (node is UiGrid { Children.Count: > 0 } grid && grid.Children.All(HasSurface))
        || (node is UiStack { Orientation: UiOrientation.Vertical, Children.Count: > 0 } stack && stack.Children.All(HasSurface));

    internal static Control BuildStack(UiVisualBuilder owner, UiStack stack, bool insideCard) =>
        BuildChildren(owner, stack.Children, stack.Orientation, UiMetrics.GapPixels(stack.Gap), insideCard);

    internal static Panel BuildChildren(UiVisualBuilder owner, IReadOnlyList<UiNode> children, UiOrientation orientation, double gap, bool insideCard)
    {
        if (orientation == UiOrientation.Horizontal && ChoiceVisuals.IsSegmented(children))
        {
            var host = new Grid();
            host.Children.Add(ChoiceVisuals.BuildSegmented(owner, children));
            return host;
        }

        if (orientation == UiOrientation.Horizontal)
        {
            return BuildRow(owner, children, gap, insideCard);
        }

        var panel = new StackPanel();
        foreach (Control element in BuildSequence(owner, children, insideCard))
        {
            if (panel.Children.Count > 0)
            {
                element.Margin = new Thickness(0, gap, 0, 0);
            }

            panel.Children.Add(element);
        }

        return panel;
    }

    // Consecutive task rows become one list (no gaps, a hairline between rows), so the caller's spacing applies around the list.
    internal static IEnumerable<Control> BuildSequence(UiVisualBuilder owner, IReadOnlyList<UiNode> children, bool insideCard)
    {
        int index = 0;
        while (index < children.Count)
        {
            if (!IsChecklistRow(children[index]))
            {
                yield return owner.Build(children[index++], insideCard);
                continue;
            }

            if (owner.Flat)
            {
                bool follows = index > 0 && IsChecklistRow(children[index - 1]);
                yield return FlatTaskRow(owner.Build(children[index++], insideCard), follows);
                continue;
            }

            var list = new StackPanel();
            while (index < children.Count && IsChecklistRow(children[index]))
            {
                if (list.Children.Count > 0)
                {
                    list.Children.Add(Styled(new Border(), "Blocker.GroupedSeparator"));
                }

                list.Children.Add(ChecklistRow(owner.Build(children[index++], insideCard), insideCard));
            }

            yield return ChecklistGroup(list, insideCard);
        }
    }

    internal static bool IsChecklistRow(UiNode node) => node is UiToggle { Style: UiToggleStyle.Checkbox }
        or UiStack { Orientation: UiOrientation.Horizontal, Children: [UiToggle { Style: UiToggleStyle.Checkbox }, ..] };

    internal static Border ChecklistRow(Control content, bool insideCard)
    {
        var row = new Border { Child = content, Padding = insideCard ? default : new Thickness(16, 0, 8, 0), MinHeight = 44, Background = Brushes.Transparent };
        content.VerticalAlignment = VerticalAlignment.Center;
        return row;
    }

    // A widget drops whole rows that do not fit, so each row carries its own line instead of sharing one list.
    private static Border FlatTaskRow(Control content, bool follows)
    {
        content.VerticalAlignment = VerticalAlignment.Center;
        var row = new Border { Child = content, Height = FlatTaskHeight, BorderThickness = new Thickness(0, follows ? 1 : 0, 0, 0), Tag = TaskRowTag };
        BindResource(row, Border.BorderBrushProperty, "Blocker.Separator");
        return row;
    }

    internal static Border ChecklistGroup(Panel list, bool insideCard) =>
        insideCard ? new Border { Child = list } : Styled(new Border { Child = list }, "Blocker.GroupedList");

    // A row is a grid so trailing controls form a column: the first child takes the free width when it is text or a toggle, the rest
    // keep their own size at the right edge. Rows of the same shape therefore line up whatever the title length.
    internal static Panel BuildRow(UiVisualBuilder owner, IReadOnlyList<UiNode> children, double gap, bool insideCard)
    {
        var row = new Grid { Background = Brushes.Transparent };
        KeyShortcuts.SetIsScope(row, true);
        bool flexibleFirst = children.Count > 1 && children[0] is UiText or UiToggle or UiProgress;
        Control? dismiss = null;
        for (int i = 0; i < children.Count; i++)
        {
            bool isDismiss = i > 0 && i == children.Count - 1 && IsDismissAction(children[i]) && children[0] is UiToggle or UiText;
            Control element = isDismiss ? BuildDismissIcon(owner, (UiButton)children[i]) : owner.Build(children[i], insideCard);
            if (i > 0)
            {
                element.Margin = new Thickness(gap, 0, 0, 0);
            }

            if (element.VerticalAlignment == VerticalAlignment.Stretch)
            {
                element.VerticalAlignment = VerticalAlignment.Center;
            }

            if (isDismiss)
            {
                dismiss = element;
            }

            row.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 0 && flexibleFirst ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetColumn(element, i);
            row.Children.Add(element);
        }

        if (dismiss is not null)
        {
            RevealOnHover(row, dismiss);
        }

        // Rows with a free-width title stop at one reading width, so the trailing controls of every row sit in the same column.
        // Toggle rows and −/+ stepper rows span the card instead: their trailing control belongs at the card's right edge.
        bool spansCard = children[0] is UiToggle || children.Skip(1).All(child => child is UiButton { ShortLabel: not null });
        return flexibleFirst && !spansCard ? LeftFrame(row, RowMaxWidth) : row;
    }

    // Removing a list entry is rare next to ticking it, so the "x" is muted until the pointer or keyboard focus is on its row.
    internal static bool IsDismissAction(UiNode node) => node is UiButton { Variant: UiButtonVariant.Subtle, Icon: UiIcon.Dismiss };

    internal static Control BuildDismissIcon(UiVisualBuilder owner, UiButton node)
    {
        var button = new Button { IsEnabled = node.IsEnabled, Opacity = DismissRestingOpacity, Content = Icon(UiIcon.Dismiss, 16) };
        ToolTip.SetTip(button, node.Label);
        Styled(button, "Blocker.Button.Icon");
        AutomationProperties.SetName(button, node.Label);
        AutomationProperties.SetAutomationId(button, node.Id);
        string id = node.Id;
        button.Click += (_, _) => owner.Raise(UiAction.Click(id));
        return button;
    }

    internal static void RevealOnHover(Grid row, Control action)
    {
        void Update() => action.Opacity = row.IsPointerOver || action.IsKeyboardFocusWithin ? 1 : DismissRestingOpacity;
        row.PointerEntered += (_, _) => Update();
        row.PointerExited += (_, _) => Update();
        action.PropertyChanged += (_, e) =>
        {
            if (e.Property == InputElement.IsKeyboardFocusWithinProperty)
            {
                Update();
            }
        };
    }

    internal static Control BuildGrid(UiVisualBuilder owner, UiGrid grid, bool insideCard)
    {
        if (grid.Children.All(ChoiceVisuals.IsTile))
        {
            var tiles = new WrapPanel();
            foreach (UiNode child in grid.Children)
            {
                Control tile = owner.Build(child, insideCard);
                tile.Margin = new Thickness(0, 0, 4, 4);
                tiles.Children.Add(tile);
            }

            return tiles;
        }

        const double gap = PageGap;
        bool figures = grid.Children.All(child => child is UiStatTile);
        var panel = new UniformGrid { Columns = Math.Clamp(grid.Columns, 1, 6), Margin = new Thickness(-gap / 2) };
        foreach (UiNode child in grid.Children)
        {
            Control element = figures ? TextVisuals.BuildFigureTile(owner, (UiStatTile)child, insideCard) : owner.Build(child, insideCard);
            element.Margin = new Thickness(gap / 2);
            panel.Children.Add(element);
        }

        // The wrapper takes the margin a parent stack assigns; assigning it to the panel itself would replace its negative margin.
        var wrapper = new Grid();
        wrapper.Children.Add(panel);
        return wrapper;
    }

    internal static Control BuildCard(UiVisualBuilder owner, UiCard card, bool insideCard = false)
    {
        Panel stack = BuildCardStack(owner, card);
        if (owner.Flat)
        {
            return stack;
        }

        Border panel = Styled(new Border { Child = stack }, "Blocker.Panel");
        if (insideCard)
        {
            Glass.SetMaterial(panel, GlassMaterial.None);
            BindResource(panel, Border.BackgroundProperty, "Blocker.Fill");
            panel.BoxShadow = default;
        }

        return OnSurface(panel, card.Surface);
    }

    internal static Panel BuildCardStack(UiVisualBuilder owner, UiCard card)
    {
        Panel stack = owner.Flat ? new FitStackPanel() : new StackPanel();
        bool hasHeader = !owner.Flat && (card.Title is not null || card.Subtitle is not null || card.Icon is not null);
        if (hasHeader)
        {
            stack.Children.Add(BuildCardHeader(card));
        }

        IReadOnlyList<UiNode> children = card.Children;
        if (owner is { Flat: true, HostTitle: { } hostTitle })
        {
            hasHeader = true;
            stack.Children.Add(WidgetHeader.Build(owner, card, hostTitle));
            children = WidgetHeader.Body(card);
        }

        bool first = true;
        bool afterTask = false;
        foreach (Control element in BuildSequence(owner, children, insideCard: true))
        {
            bool isTask = owner.Flat && element is Border { Tag: TaskRowTag };
            if (owner.Flat && children.Count == 1 && element is SceneElement scene)
            {
                scene.FillAvailableHeight();
            }

            if (owner.Flat && element is ChartElementBase chart)
            {
                chart.FillsAvailableHeight = true;
                chart.MinHeight = FlexibleChartMinHeight;
                chart.MaxHeight = FlexibleChartMaxHeight;
                FitStackPanel.SetFlexible(chart, true);
            }

            if (!first || hasHeader)
            {
                element.Margin = new Thickness(0, first ? 16 : afterTask && isTask ? 0 : owner.Flat ? FlatContentGap : CardContentGap, 0, 0);
            }

            first = false;
            afterTask = isTask;
            stack.Children.Add(element);
        }

        return stack;
    }

    internal static Control BuildCardHeader(UiCard card)
    {
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        if (card.Icon is { } icon)
        {
            GlyphIcon symbol = Icon(icon, 20, "Blocker.Text.Secondary");
            symbol.Margin = new Thickness(0, 1, 12, 0);
            symbol.VerticalAlignment = VerticalAlignment.Top;
            header.Children.Add(symbol);
        }

        var texts = new StackPanel();
        Grid.SetColumn(texts, 1);
        if (card.Title is not null)
        {
            texts.Children.Add(Styled(new TextBlock { Text = card.Title }, "Blocker.Text.CardTitle"));
        }

        if (card.Subtitle is not null)
        {
            TextBlock subtitle = Caption(card.Subtitle);
            subtitle.Margin = new Thickness(0, card.Title is null ? 0 : 2, 0, 0);
            texts.Children.Add(subtitle);
        }

        header.Children.Add(texts);
        return header;
    }

}
