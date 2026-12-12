namespace Blocker.UI.Controls.Tests;

public sealed class WavyProgressMathTests
{
    [Fact]
    public void Empty_progress_shows_only_the_track()
    {
        WavyMath.Layout layout = WavyMath.Compute(200, 0);

        Assert.False(layout.HasWave);
        Assert.Equal(0, layout.TrackStart);
        Assert.Equal(200, layout.TrackEnd);
        Assert.False(layout.ShowDot);
    }

    [Fact]
    public void Complete_progress_shows_only_the_wave()
    {
        WavyMath.Layout layout = WavyMath.Compute(200, 1);

        Assert.True(layout.HasWave);
        Assert.False(layout.HasTrack);
        Assert.False(layout.ShowDot);
    }

    [Fact]
    public void Partial_progress_leaves_a_gap_between_wave_and_track()
    {
        WavyMath.Layout layout = WavyMath.Compute(200, 0.35);
        double waveTip = layout.WaveEnd + (WavyMath.StrokeThickness / 2);

        Assert.True(layout.HasWave);
        Assert.True(layout.HasTrack);
        Assert.Equal(WavyMath.Gap, layout.TrackStart - waveTip, 6);
        Assert.Equal(70, waveTip, 6);
        Assert.True(layout.ShowDot);
    }

    [Theory]
    [InlineData(-5, 100, 0)]
    [InlineData(150, 100, 1)]
    [InlineData(25, 100, 0.25)]
    [InlineData(10, 0, 0)]
    [InlineData(double.NaN, 100, 0)]
    public void Fraction_is_clamped_to_the_unit_range(double value, double maximum, double expected)
    {
        Assert.Equal(expected, WavyMath.Fraction(value, maximum), 9);
    }

    [Fact]
    public void Wave_stays_within_its_amplitude_around_the_centre()
    {
        IReadOnlyList<System.Windows.Point> points = WavyMath.WavePoints(2, 150, 6, 0);

        Assert.All(points, p => Assert.InRange(p.Y, 6 - WavyMath.Amplitude - 1e-9, 6 + WavyMath.Amplitude + 1e-9));
        Assert.Equal(2, points[0].X);
        Assert.Equal(150, points[^1].X);
    }

    [Fact]
    public void Wave_repeats_after_one_wavelength()
    {
        IReadOnlyList<System.Windows.Point> start = WavyMath.WavePoints(2, 60, 6, 0);
        IReadOnlyList<System.Windows.Point> shifted = WavyMath.WavePoints(2, 60, 6, WavyMath.Wavelength);

        Assert.Equal(start.Select(p => p.Y), shifted.Select(p => p.Y).ToArray(), (a, b) => Math.Abs(a - b) < 1e-9);
    }

    [Fact]
    public void Phase_moves_the_wave_sideways()
    {
        IReadOnlyList<System.Windows.Point> start = WavyMath.WavePoints(2, 60, 6, 0);
        IReadOnlyList<System.Windows.Point> shifted = WavyMath.WavePoints(2, 60, 6, WavyMath.Wavelength / 4);

        Assert.NotEqual(start[10].Y, shifted[10].Y);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.5)]
    [InlineData(1)]
    public void Indeterminate_segment_stays_inside_the_bar(double travel)
    {
        (double start, double end) = WavyMath.Segment(200, travel);

        Assert.InRange(start, 0, 200);
        Assert.InRange(end, start, 200);
    }

    [Fact]
    public void Indeterminate_segment_enters_from_the_left_and_leaves_to_the_right()
    {
        Assert.Equal(0, WavyMath.Segment(200, 0).End, 9);
        Assert.Equal(200, WavyMath.Segment(200, 1).Start, 9);
    }
}
