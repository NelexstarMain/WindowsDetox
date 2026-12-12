using System.Globalization;
using System.Windows;

namespace Blocker.UI.Controls.Tests;

public sealed class CapsuleRadiusConverterTests
{
    [Theory]
    [InlineData(32, 16)]
    [InlineData(36, 18)]
    [InlineData(44, 22)]
    public void The_radius_is_half_the_height_so_the_ends_are_semicircles(double height, double radius)
    {
        Assert.Equal(new CornerRadius(radius), CapsuleRadiusConverter.For(height));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void A_height_that_is_not_laid_out_gives_square_corners(double height)
    {
        Assert.Equal(default, CapsuleRadiusConverter.For(height));
    }

    [Fact]
    public void The_converter_reads_the_height_from_the_binding_value()
    {
        object radius = new CapsuleRadiusConverter().Convert(36.0, typeof(CornerRadius), null!, CultureInfo.InvariantCulture);

        Assert.Equal(new CornerRadius(18), radius);
    }
}
