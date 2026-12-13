using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Blocker.UI.Controls;

/// <summary>Converters that turn the checked state of a task tick box into the look of its label: struck through and muted once ticked.</summary>
public static class TaskLabelConverters
{
    private static readonly TextDecorationCollection Struck = [new TextDecoration { Location = TextDecorationLocation.Strikethrough }];
    private static readonly ImmutableSolidColorBrush Muted = new(Color.Parse("#85858F"));

    /// <summary>Gets a converter from <c>bool?</c> to the strikethrough decoration, or null when not ticked.</summary>
    public static IValueConverter Strikethrough { get; } =
        new FuncValueConverter<bool?, TextDecorationCollection?>(ticked => ticked == true ? Struck : null);

    /// <summary>Gets a converter from <c>bool?</c> to the muted text brush, or null when not ticked.</summary>
    public static IValueConverter MutedForeground { get; } =
        new FuncValueConverter<bool?, IBrush?>(ticked => ticked == true ? Muted : null);
}
