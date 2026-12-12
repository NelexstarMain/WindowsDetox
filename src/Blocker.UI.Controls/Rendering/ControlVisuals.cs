using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Blocker.UI.Sdk;
using SymbolIcon = Wpf.Ui.Controls.SymbolIcon;
using ToggleSwitch = Wpf.Ui.Controls.ToggleSwitch;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Buttons, switches and tick boxes.</summary>
internal static class ControlVisuals
{
    private static bool RemovesItsRow(UiButton node) =>
        node.Icon == UiIcon.Delete || node.Label.Equals("Remove", StringComparison.OrdinalIgnoreCase) || node.Label.Equals("Delete", StringComparison.OrdinalIgnoreCase);

    internal static FrameworkElement BuildButton(UiVisualBuilder owner, UiButton node)
    {
        var button = new Button { IsEnabled = node.IsEnabled, HorizontalAlignment = HorizontalAlignment.Left };
        button.SetResourceReference(FrameworkElement.StyleProperty, ToneMap.ButtonStyleKey(node.Variant));
        if (node is { IconOnly: true, Icon: { } onlyIcon })
        {
            button.Content = Icon(onlyIcon, 18);
            button.SetResourceReference(FrameworkElement.StyleProperty, node.Variant == UiButtonVariant.Subtle ? "Blocker.Button.IconSmall" : ToneMap.ButtonStyleKey(node.Variant));
            button.SetResourceReference(FrameworkElement.HeightProperty, "Blocker.Control.Height.Small");
            button.SetResourceReference(FrameworkElement.MinWidthProperty, "Blocker.Control.Height.Small");
            button.Padding = new Thickness(8, 0, 8, 0);
            button.ToolTip = node.Label;
        }
        else if (node.ShortLabel is { } shortLabel)
        {
            button.Content = shortLabel;
            button.SetResourceReference(FrameworkElement.HeightProperty, "Blocker.Control.Height.Small");
            button.SetResourceReference(FrameworkElement.MinWidthProperty, "Blocker.Control.Height.Small");
            button.Padding = new Thickness(12, 0, 12, 0);
            button.ToolTip = node.Label;
        }
        else
        {
            button.Content = ButtonContent(node.Label, node.Icon);
        }

        AutomationProperties.SetName(button, node.Label);
        AutomationProperties.SetAutomationId(button, node.Id);
        KeyShortcuts.SetIsDeleteButton(button, RemovesItsRow(node));
        string id = node.Id;
        button.Click += (_, _) => owner.Raise(UiAction.Click(id));
        return button;
    }

    internal static object ButtonContent(string label, UiIcon? icon)
    {
        if (icon is not { } value)
        {
            return label;
        }

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        SymbolIcon symbol = Icon(value, 16);
        symbol.Margin = new Thickness(0, 0, 8, 0);
        symbol.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(symbol);
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    internal static FrameworkElement BuildToggle(UiVisualBuilder owner, UiToggle node)
    {
        if (node.Style == UiToggleStyle.Checkbox)
        {
            return BuildTickBox(owner, node);
        }

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        texts.Children.Add(Styled(new TextBlock { Text = node.Label }, "Blocker.Text.Body"));
        if (!string.IsNullOrEmpty(node.Description))
        {
            TextBlock description = Caption(node.Description);
            description.Margin = new Thickness(0, 2, 0, 0);
            texts.Children.Add(description);
        }

        row.Children.Add(texts);

        ToggleSwitch toggle = owner.KeepToggle(node, () => new ToggleSwitch { VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(toggle, 1);
        AutomationProperties.SetName(toggle, node.Label);
        AutomationProperties.SetAutomationId(toggle, node.Id);
        row.Children.Add(toggle);
        return row;
    }

    internal static FrameworkElement BuildTickBox(UiVisualBuilder owner, UiToggle node)
    {
        var label = Styled(new TextBlock { Text = node.Label }, "Blocker.Text.TaskLabel");
        object content = label;
        if (!string.IsNullOrEmpty(node.Description))
        {
            TextBlock description = Caption(node.Description);
            description.Margin = new Thickness(0, 2, 0, 0);
            description.TextTrimming = TextTrimming.CharacterEllipsis;
            content = new StackPanel { Children = { label, description } };
        }

        CheckBox box = owner.KeepToggle(node, () => Styled(new CheckBox(), "Blocker.Check.Task"));
        box.Content = content;
        AutomationProperties.SetName(box, node.Label);
        AutomationProperties.SetAutomationId(box, node.Id);
        return box;
    }

}
