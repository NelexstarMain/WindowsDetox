using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Blocker.UI.Controls;

/// <summary>Converters that turn the checked state of a task tick box into the look of its label: struck through and muted once ticked.</summary>
public static class TaskLabelConverters
{
    private static readonly TextDecorationCollection Struck = [new TextDecoration { Location = TextDecorationLocation.Strikethrough }];

    /// <summary>Gets a converter from <c>bool?</c> to the strikethrough decoration; an unticked task keeps its own decorations.</summary>
    public static IValueConverter Strikethrough { get; } = new WhenTicked(Struck);

    /// <summary>Gets a converter from <c>bool?</c> to the label brush: muted text once ticked, primary text otherwise.</summary>
    public static IValueConverter MutedForeground { get; } =
        new FuncValueConverter<bool?, IBrush?>(ticked => ticked == true ? Theme("Blocker.Text.Muted") : Theme("Blocker.Text.Primary"));

    private static IBrush? Theme(string key) =>
        Application.Current?.TryFindResource(key, Application.Current.ActualThemeVariant, out object? brush) == true ? brush as IBrush : null;

    private sealed class WhenTicked(object ticked) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is true ? ticked : AvaloniaProperty.UnsetValue;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
