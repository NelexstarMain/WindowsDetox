using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using Blocker.UI.Sdk;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Choices drawn as an iOS segmented control and as picture tiles with a centred caption.</summary>
internal static class ChoiceVisuals
{
    internal const double TileSize = 120;
    private const double TilePicture = 72;
    private const double SegmentInset = 3;
    private const int MinSharedIdPrefix = 8;
    private const string CaptionSeparator = ", ";

    internal static bool IsSegmented(IReadOnlyList<UiNode> children)
    {
        if (children.Count is < 2 or > 5 || children.Any(c => c is not UiButton { Icon: null, ShortLabel: null, Variant: UiButtonVariant.Secondary or UiButtonVariant.Subtle, Label.Length: > 1 }))
        {
            return false;
        }

        UiButton[] buttons = [.. children.Cast<UiButton>()];
        return buttons.Count(b => b.Variant == UiButtonVariant.Secondary) == 1 && SharedIdPrefix(buttons) >= MinSharedIdPrefix;
    }

    internal static bool IsTile(UiNode node) => node is UiStack { Orientation: UiOrientation.Vertical, Children: [UiScene, UiButton] };

    internal static FrameworkElement BuildSegmented(UiVisualBuilder owner, IReadOnlyList<UiNode> children)
    {
        var segments = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (UiButton node in children.Cast<UiButton>())
        {
            bool selected = node.Variant == UiButtonVariant.Secondary;
            var button = new Button { Content = node.Label, IsEnabled = node.IsEnabled };
            button.SetResourceReference(FrameworkElement.StyleProperty, "Blocker.Button.Text");
            button.Template = FaceTemplate(9, SegmentInset);
            button.Padding = new Thickness(16, 0, 16, 0);
            if (selected)
            {
                button.SetResourceReference(Control.BackgroundProperty, "Blocker.Bg.Selected");
            }

            button.SetResourceReference(Control.ForegroundProperty, selected ? "Blocker.Text.Primary" : "Blocker.Text.Secondary");
            Wire(owner, button, node);
            segments.Children.Add(button);
        }

        var track = new Border { Child = segments, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(12) };
        track.SetResourceReference(Border.BackgroundProperty, "Blocker.Bg.Tonal");
        return track;
    }

    internal static FrameworkElement BuildTile(UiVisualBuilder owner, UiStack tile)
    {
        var picture = (UiScene)tile.Children[0];
        var node = (UiButton)tile.Children[1];
        bool selected = node.Variant == UiButtonVariant.Secondary;

        FrameworkElement scene = owner.Build(picture with { Height = TilePicture });
        scene.IsHitTestVisible = false;
        var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        content.Children.Add(scene);
        int split = node.Label.LastIndexOf(CaptionSeparator, StringComparison.Ordinal);
        TextBlock name = Caption(split > 0 ? node.Label[..split] : node.Label);
        name.TextAlignment = TextAlignment.Center;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.TextWrapping = TextWrapping.NoWrap;
        name.SetResourceReference(TextBlock.ForegroundProperty, "Blocker.Text.Primary");
        content.Children.Add(name);
        if (split > 0)
        {
            TextBlock price = Caption(node.Label[(split + CaptionSeparator.Length)..]);
            price.TextAlignment = TextAlignment.Center;
            content.Children.Add(price);
        }

        var button = new Button
        {
            Content = content,
            Width = TileSize,
            Height = TileSize,
            IsEnabled = node.IsEnabled,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        button.SetResourceReference(FrameworkElement.StyleProperty, "Blocker.Button.Text");
        button.Template = FaceTemplate(16, 0);
        button.Padding = new Thickness(4);
        if (selected)
        {
            button.SetResourceReference(Control.BackgroundProperty, "Blocker.Bg.Selected");
        }

        Wire(owner, button, node);
        return button;
    }

    private static void Wire(UiVisualBuilder owner, Button button, UiButton node)
    {
        AutomationProperties.SetName(button, node.Label);
        AutomationProperties.SetAutomationId(button, node.Id);
        string id = node.Id;
        button.Click += (_, _) => owner.Raise(UiAction.Click(id));
    }

    private static int SharedIdPrefix(IReadOnlyList<UiButton> buttons)
    {
        string first = buttons[0].Id;
        int length = first.Length;
        foreach (UiButton button in buttons.Skip(1))
        {
            int i = 0;
            while (i < length && i < button.Id.Length && first[i] == button.Id[i])
            {
                i++;
            }

            length = i;
        }

        int lastDash = first.LastIndexOf('-', Math.Max(length - 1, 0));
        return lastDash >= 0 && lastDash < length ? lastDash + 1 : 0;
    }

    internal static ControlTemplate FaceTemplate(double radius, double inset) => (ControlTemplate)XamlReader.Parse(
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
        $"<Grid SnapsToDevicePixels='True' Margin='{inset.ToString(System.Globalization.CultureInfo.InvariantCulture)}'>" +
        $"<Border x:Name='Face' CornerRadius='{radius.ToString(System.Globalization.CultureInfo.InvariantCulture)}' Background='{{TemplateBinding Background}}' />" +
        $"<Border x:Name='Hover' CornerRadius='{radius.ToString(System.Globalization.CultureInfo.InvariantCulture)}' Background='{{DynamicResource Blocker.Bg.Hover}}' Opacity='0' IsHitTestVisible='False' />" +
        "<ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}' />" +
        "</Grid>" +
        "<ControlTemplate.Triggers>" +
        "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Hover' Property='Opacity' Value='1' /></Trigger>" +
        "<Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.38' /></Trigger>" +
        "</ControlTemplate.Triggers>" +
        "</ControlTemplate>");
}
