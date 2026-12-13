using System.Globalization;
using Avalonia.Data.Converters;

namespace Blocker.Stub;

/// <summary>Is <see langword="true"/> only when the bound text is not empty.</summary>
internal sealed class HasTextToVisibilityConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is string { Length: > 0 };

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
