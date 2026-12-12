using System.Windows;
using System.Windows.Controls;
using Blocker.UI.Sdk;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>The iOS grouped list used for plugin settings sections: one panel, one 52 px row per setting, inset separators.</summary>
internal static class GroupedVisuals
{
    private const string ValueSeparator = ": ";

    internal static IReadOnlyList<UiNode> RootChildren(UiNode root) => root switch
    {
        UiStack { Orientation: UiOrientation.Vertical } stack => stack.Children,
        UiCard card => card.Children,
        _ => [root],
    };

    internal static FrameworkElement BuildList(UiVisualBuilder owner, IReadOnlyList<UiNode> children)
    {
        var rows = new StackPanel();
        foreach (UiNode child in children)
        {
            if (rows.Children.Count > 0)
            {
                rows.Children.Add(Styled(new Border(), "Blocker.GroupedSeparator"));
            }

            rows.Children.Add(Styled(new Border { Child = BuildRowContent(owner, child) }, "Blocker.GroupedRow"));
        }

        return Styled(new Border { Child = rows }, "Blocker.GroupedList");
    }

    private static FrameworkElement BuildRowContent(UiVisualBuilder owner, UiNode node)
    {
        FrameworkElement content = node switch
        {
            UiStack { Orientation: UiOrientation.Horizontal, Children: [UiText label, _, ..] } row => BuildLabelled(owner, label, [.. row.Children.Skip(1)]),
            UiButton button => RightAligned(BuildSmallButton(owner, button)),
            UiText { Style: UiTextStyle.Caption } caption => BuildCaption(caption),
            _ => owner.Build(node, insideCard: true),
        };

        content.VerticalAlignment = VerticalAlignment.Center;
        content.Margin = new Thickness(0, 8, 0, 8);
        return content;
    }

    private static FrameworkElement BuildCaption(UiText caption)
    {
        TextBlock block = Caption(caption.Text, caption.Tone);
        block.TextWrapping = TextWrapping.Wrap;
        return block;
    }

    private static FrameworkElement RightAligned(FrameworkElement element)
    {
        element.HorizontalAlignment = HorizontalAlignment.Right;
        return element;
    }

    private static Button BuildSmallButton(UiVisualBuilder owner, UiButton node)
    {
        var button = (Button)ControlVisuals.BuildButton(owner, node);
        string style = node.Variant switch
        {
            UiButtonVariant.Secondary => "Blocker.Button.SecondaryCompact",
            UiButtonVariant.Subtle => "Blocker.Button.SubtleCompact",
            _ => ToneMap.ButtonStyleKey(node.Variant),
        };
        button.SetResourceReference(FrameworkElement.StyleProperty, style);
        button.SetResourceReference(FrameworkElement.HeightProperty, "Blocker.Control.Height.Small");
        return button;
    }

    private static FrameworkElement BuildLabelled(UiVisualBuilder owner, UiText label, IReadOnlyList<UiNode> trailing)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        bool isStepper = trailing.Count == 2 && trailing.All(node => node is UiButton { ShortLabel: not null });
        int split = label.Text.LastIndexOf(ValueSeparator, StringComparison.Ordinal);
        string title = isStepper && split > 0 ? label.Text[..split] : label.Text;
        row.Children.Add(Styled(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }, "Blocker.Text.Body"));

        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (isStepper)
        {
            if (split > 0)
            {
                TextBlock value = Styled(new TextBlock { Text = label.Text[(split + ValueSeparator.Length)..], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) }, "Blocker.Text.Mono");
                value.SetResourceReference(TextBlock.ForegroundProperty, "Blocker.Text.Secondary");
                right.Children.Add(value);
            }

            right.Children.Add(BuildStepper(owner, (UiButton)trailing[0], (UiButton)trailing[1]));
        }
        else
        {
            foreach (UiNode node in trailing)
            {
                FrameworkElement element = node is UiButton button ? BuildSmallButton(owner, button) : owner.Build(node, insideCard: true);
                element.VerticalAlignment = VerticalAlignment.Center;
                element.Margin = new Thickness(right.Children.Count == 0 ? 0 : 8, 0, 0, 0);
                right.Children.Add(element);
            }
        }

        Grid.SetColumn(right, 1);
        row.Children.Add(right);
        return row;
    }

    private static FrameworkElement BuildStepper(UiVisualBuilder owner, UiButton minus, UiButton plus)
    {
        var cells = new Grid();
        cells.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cells.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cells.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Button left = StepperButton(owner, minus);
        Button rightButton = StepperButton(owner, plus);
        Border divider = Styled(new Border { Width = 1, Margin = new Thickness(0, 8, 0, 8) }, "Blocker.GroupedSeparator");
        divider.Height = double.NaN;
        Grid.SetColumn(divider, 1);
        Grid.SetColumn(rightButton, 2);
        cells.Children.Add(left);
        cells.Children.Add(divider);
        cells.Children.Add(rightButton);

        var track = new Border { Child = cells, CornerRadius = new CornerRadius(12), VerticalAlignment = VerticalAlignment.Center };
        track.SetResourceReference(Border.BackgroundProperty, "Blocker.Bg.Tonal");
        return track;
    }

    private static Button StepperButton(UiVisualBuilder owner, UiButton node)
    {
        var button = (Button)ControlVisuals.BuildButton(owner, node);
        button.SetResourceReference(FrameworkElement.StyleProperty, "Blocker.Button.Text");
        button.SetResourceReference(FrameworkElement.HeightProperty, "Blocker.Control.Height.Small");
        button.MinWidth = 0;
        button.Width = 40;
        button.Padding = new Thickness(0);
        return button;
    }
}
