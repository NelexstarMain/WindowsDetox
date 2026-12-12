using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Blocker.UI.Controls;

/// <summary>
/// Turns a height into the corner radius that rounds both ends of a bar into semicircles. A <see cref="Border"/> given a larger radius
/// does not stay circular: it scales each corner's horizontal and vertical radius separately and the ends turn into ellipses.
/// </summary>
internal sealed class CapsuleRadiusConverter : IValueConverter
{
    /// <summary>Gets the corner radius of a capsule that is <paramref name="height"/> high.</summary>
    /// <param name="height">The element's height; zero, negative and non-finite values give square corners.</param>
    /// <returns>The same radius on all four corners.</returns>
    public static CornerRadius For(double height) =>
        double.IsFinite(height) && height > 0 ? new CornerRadius(height / 2) : default;

    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        For(value is double height ? height : 0);

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
