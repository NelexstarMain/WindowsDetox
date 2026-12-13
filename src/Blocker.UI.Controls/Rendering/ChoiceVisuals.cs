using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Blocker.UI.Sdk;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Choices drawn as an iOS segmented control and as picture tiles with a centred caption.</summary>
internal static class ChoiceVisuals
{
    internal const double TileSize = 120;
    private const double TilePicture = 72;
    private const double SegmentInset = 3;
    private const double DisabledOpacity = 0.38;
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

    internal static Control BuildSegmented(UiVisualBuilder owner, IReadOnlyList<UiNode> children)
    {
        var segments = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (UiButton node in children.Cast<UiButton>())
        {
            bool selected = node.Variant == UiButtonVariant.Secondary;
            var button = new Button { Content = node.Label, IsEnabled = node.IsEnabled };
            Styled(button, "Blocker.Button.Text");
            button.Template = FaceTemplate(9, SegmentInset);
            button.Padding = new Thickness(16, 0, 16, 0);
            if (selected)
            {
                BindResource(button, TemplatedControl.BackgroundProperty, "Blocker.Bg.Selected");
            }

            BindResource(button, TemplatedControl.ForegroundProperty, selected ? "Blocker.Text.Primary" : "Blocker.Text.Secondary");
            Wire(owner, button, node);
            segments.Children.Add(button);
        }

        var track = new Border { Child = segments, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(12) };
        BindResource(track, Border.BackgroundProperty, "Blocker.Bg.Tonal");
        return track;
    }

    internal static Control BuildTile(UiVisualBuilder owner, UiStack tile)
    {
        var picture = (UiScene)tile.Children[0];
        var node = (UiButton)tile.Children[1];
        bool selected = node.Variant == UiButtonVariant.Secondary;

        Control scene = owner.Build(picture with { Height = TilePicture });
        scene.IsHitTestVisible = false;
        var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        content.Children.Add(scene);
        int split = node.Label.LastIndexOf(CaptionSeparator, StringComparison.Ordinal);
        TextBlock name = Caption(split > 0 ? node.Label[..split] : node.Label);
        name.TextAlignment = TextAlignment.Center;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.TextWrapping = TextWrapping.NoWrap;
        BindResource(name, TextBlock.ForegroundProperty, "Blocker.Text.Primary");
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
        Styled(button, "Blocker.Button.Text");
        button.Template = FaceTemplate(16, 0);
        button.Padding = new Thickness(4);
        if (selected)
        {
            BindResource(button, TemplatedControl.BackgroundProperty, "Blocker.Bg.Selected");
        }

        Wire(owner, button, node);
        return button;
    }

    private static void Wire(UiVisualBuilder owner, Button button, UiButton node)
    {
        AutomationProperties.SetName(button, node.Label);
        AutomationProperties.SetAutomationId(button, node.Id);
        if (!node.IsEnabled)
        {
            button.Opacity = DisabledOpacity;
        }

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

    internal static FuncControlTemplate<Button> FaceTemplate(double radius, double inset) => new((button, _) =>
    {
        var corners = new CornerRadius(radius);
        var face = new Border { CornerRadius = corners, [!Border.BackgroundProperty] = new TemplateBinding(TemplatedControl.BackgroundProperty) };
        var hover = new Border { CornerRadius = corners, Opacity = 0, IsHitTestVisible = false };
        BindResource(hover, Border.BackgroundProperty, "Blocker.Bg.Hover");
        button.PointerEntered += (_, _) => hover.Opacity = 1;
        button.PointerExited += (_, _) => hover.Opacity = 0;
        var presenter = new ContentPresenter
        {
            Name = "PART_ContentPresenter",
            [!ContentPresenter.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty),
            [!ContentPresenter.PaddingProperty] = new TemplateBinding(TemplatedControl.PaddingProperty),
            [!ContentPresenter.HorizontalContentAlignmentProperty] = new TemplateBinding(ContentControl.HorizontalContentAlignmentProperty),
            [!ContentPresenter.VerticalContentAlignmentProperty] = new TemplateBinding(ContentControl.VerticalContentAlignmentProperty),
        };
        var root = new Grid { Margin = new Thickness(inset) };
        root.Children.Add(face);
        root.Children.Add(hover);
        root.Children.Add(presenter);
        return root;
    });
}
