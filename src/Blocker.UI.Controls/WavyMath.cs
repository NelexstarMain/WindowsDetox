using System.Windows;

namespace Blocker.UI.Controls;

internal static class WavyMath
{
    public const double Height = 12;
    public const double StrokeThickness = 4;
    public const double Amplitude = 3;
    public const double Wavelength = 28;
    public const double Gap = 4;
    public const double TrackThickness = 4;
    public const double DotSize = 4;

    private const double SampleStep = 1.5;

    public readonly record struct Layout(double WaveStart, double WaveEnd, double TrackStart, double TrackEnd, bool ShowDot)
    {
        public bool HasWave => WaveEnd > WaveStart;

        public bool HasTrack => TrackEnd > TrackStart;
    }

    public static double Fraction(double value, double maximum) =>
        maximum > 0 && double.IsFinite(value) ? Math.Clamp(value / maximum, 0, 1) : 0;

    public static Layout Compute(double width, double fraction)
    {
        double cap = StrokeThickness / 2;
        double reach = width * Math.Clamp(fraction, 0, 1);
        bool hasWave = reach > StrokeThickness;
        double waveEnd = hasWave ? reach - cap : cap;
        double trackStart = hasWave ? reach + Gap : 0;
        bool hasTrack = trackStart < width - 0.5;
        return new Layout(cap, waveEnd, trackStart, hasTrack ? width : trackStart, hasTrack && hasWave && trackStart + DotSize < width);
    }

    public static IReadOnlyList<Point> WavePoints(double startX, double endX, double centreY, double phase)
    {
        List<Point> points = [];
        for (double x = startX; x < endX; x += SampleStep)
        {
            points.Add(Sample(x, centreY, phase));
        }

        points.Add(Sample(endX, centreY, phase));
        return points;
    }

    public static (double Start, double End) Segment(double width, double travel)
    {
        double length = width * 0.4;
        double start = -length + (travel * (width + length));
        return (Math.Max(start, 0), Math.Min(start + length, width));
    }

    private static Point Sample(double x, double centreY, double phase) =>
        new(x, centreY + (Amplitude * Math.Sin(2 * Math.PI * (x - phase) / Wavelength)));
}
