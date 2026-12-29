using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.Media;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Ticking a task draws its strike-through from left to right; the theme's own decoration takes over when it has landed.</summary>
internal static class StrikeSweep
{
    internal static readonly AttachedProperty<double> SweepProperty =
        AvaloniaProperty.RegisterAttached<TextBlock, double>("Sweep", typeof(StrikeSweep), 1);

    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(300);

    static StrikeSweep()
    {
        SweepProperty.Changed.AddClassHandler<TextBlock>((label, e) => Draw(label, e.GetNewValue<double>()));
        ToggleButton.IsCheckedChangedEvent.AddClassHandler<CheckBox>((box, _) => Play(box));
    }

    public static void EnsureApplied()
    {
    }

    private static void Play(CheckBox box)
    {
        TextBlock? label = box.Content as TextBlock ?? (box.Content as Panel)?.Children.OfType<TextBlock>().FirstOrDefault();
        if (label is null || !label.Classes.Contains("taskLabel"))
        {
            return;
        }

        Motion.Stop(label, SweepProperty);
        if (box.IsChecked == true && box.IsLoaded && Motion.Enabled)
        {
            _ = Motion.Animate(label, SweepProperty, 0, 1, Duration);
        }
        else
        {
            label.ClearValue(SweepProperty);
            label.ClearValue(TextBlock.TextDecorationsProperty);
        }
    }

    private static void Draw(TextBlock label, double sweep)
    {
        if (sweep >= 1)
        {
            label.ClearValue(TextBlock.TextDecorationsProperty);
            return;
        }

        label.TextDecorations =
        [
            new TextDecoration
            {
                Location = TextDecorationLocation.Strikethrough,
                StrokeThickness = 1,
                StrokeThicknessUnit = TextDecorationUnit.Pixel,
                StrokeDashArray = new AvaloniaList<double> { Math.Max(label.TextLayout.WidthIncludingTrailingWhitespace * sweep, 0.01), 10000 },
            },
        ];
    }
}
