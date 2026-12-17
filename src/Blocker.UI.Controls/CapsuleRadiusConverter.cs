using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;

namespace Blocker.UI.Controls;

/// <summary>
/// Turns a height into the corner radius that rounds both ends of a bar into semicircles. A <see cref="Border"/> given a larger radius
/// is clamped per corner and its ends stop being circular.
/// </summary>
public sealed class CapsuleRadiusConverter : IValueConverter
{
    /// <summary>Gets the shared instance for use as <c>{x:Static}</c> in bindings.</summary>
    public static CapsuleRadiusConverter Instance { get; } = new();

    /// <summary>Gets the corner radius of a capsule that is <paramref name="height"/> high.</summary>
    /// <param name="height">The element's height; zero, negative and non-finite values give square corners.</param>
    /// <returns>The same radius on all four corners.</returns>
    public static CornerRadius For(double height) =>
        double.IsFinite(height) && height > 0 ? new CornerRadius(height / 2) : default;

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        For(value is double height ? height : 0);

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
