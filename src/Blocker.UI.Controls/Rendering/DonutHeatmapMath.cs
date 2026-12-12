using System.Globalization;

namespace Blocker.UI.Controls.Rendering;

/// <summary>One donut slice as a start angle and sweep in degrees (0 = 12 o'clock, clockwise).</summary>
/// <param name="StartAngle">Start angle in degrees.</param>
/// <param name="Sweep">Sweep in degrees.</param>
/// <param name="Fraction">Share of the total, 0..1.</param>
internal readonly record struct DonutArc(double StartAngle, double Sweep, double Fraction);

/// <summary>Pure geometry for donut charts.</summary>
internal static class DonutMath
{
    /// <summary>Largest sweep drawn for one arc; a full 360 degree arc has identical start and end points and would vanish.</summary>
    public const double MaxSweep = 359.99;

    /// <summary>Splits a circle proportionally to <paramref name="values"/>; negative or non-finite values count as zero.</summary>
    /// <param name="values">Slice values.</param>
    /// <returns>One arc per value; all sweeps are zero when the total is zero.</returns>
    public static IReadOnlyList<DonutArc> Arcs(IReadOnlyList<double> values)
    {
        double[] clean = [.. values.Select(v => double.IsFinite(v) && v > 0 ? v : 0)];
        double total = clean.Sum();
        var arcs = new List<DonutArc>(clean.Length);
        double angle = 0;
        foreach (double value in clean)
        {
            double fraction = total > 0 ? value / total : 0;
            double sweep = Math.Min(fraction * 360, MaxSweep);
            arcs.Add(new DonutArc(angle, sweep, fraction));
            angle += fraction * 360;
        }

        return arcs;
    }

    /// <summary>Gets the point on a circle for an angle measured clockwise from 12 o'clock.</summary>
    /// <param name="centerX">Centre x.</param>
    /// <param name="centerY">Centre y.</param>
    /// <param name="radius">Radius.</param>
    /// <param name="angleDegrees">Angle in degrees.</param>
    /// <returns>The x and y coordinates.</returns>
    public static (double X, double Y) ArcPoint(double centerX, double centerY, double radius, double angleDegrees)
    {
        double radians = angleDegrees * Math.PI / 180;
        return (centerX + (radius * Math.Sin(radians)), centerY - (radius * Math.Cos(radians)));
    }

    /// <summary>Thickness of the ring in pixels.</summary>
    public const double RingThickness = 14;

    /// <summary>Visible gap between two capsule ends in pixels.</summary>
    public const double CapsuleGap = 2;

    /// <summary>Shortens an arc at both ends so the round caps of neighbours leave <see cref="CapsuleGap"/> between them.</summary>
    /// <param name="arc">The slice arc.</param>
    /// <param name="midRadius">Radius of the ring centre line.</param>
    /// <returns>The start angle and sweep to stroke with round caps, or <see langword="null"/> when the slice is too small to show.</returns>
    public static (double Start, double Sweep)? CapsuleSpan(DonutArc arc, double midRadius)
    {
        if (arc.Sweep >= MaxSweep)
        {
            return (arc.StartAngle, arc.Sweep);
        }

        double trim = (RingThickness / 2) + (CapsuleGap / 2);
        double trimDegrees = trim / midRadius * 180 / Math.PI;
        double sweep = arc.Sweep - (2 * trimDegrees);
        return sweep > 0 ? (arc.StartAngle + trimDegrees, sweep) : null;
    }

    /// <summary>Formats a share such as <c>42.5%</c>.</summary>
    /// <param name="fraction">Share, 0..1.</param>
    /// <returns>Display text.</returns>
    public static string Percent(double fraction) =>
        (fraction * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";
}

/// <summary>Pure colour/opacity mapping for heatmaps.</summary>
internal static class HeatmapMath
{
    private const double FaintestStep = 0.16;

    private static readonly (double L, double A, double B) Surface = ToOklab(0x26, 0x26, 0x26);
    private static readonly (double L, double A, double B) Peak = ToOklab(0xF2, 0xF2, 0xF2);

    /// <summary>Gets the 0..1 intensity of a cell; invalid values or maxima give 0.</summary>
    /// <param name="value">Cell value.</param>
    /// <param name="max">Largest value in the grid.</param>
    /// <returns>The intensity.</returns>
    public static double Intensity(double value, double max) => ChartScale.Ratio(value, max);

    /// <summary>Maps a non-zero intensity into <c>FaintestStep..1</c> so the least busy cell stays visible against an empty one.</summary>
    /// <param name="intensity">Intensity from <see cref="Intensity"/>.</param>
    /// <returns>The position on the gradient, 0 for an empty cell.</returns>
    public static double Lift(double intensity) =>
        intensity <= 0 ? 0 : FaintestStep + ((1 - FaintestStep) * Math.Min(intensity, 1));

    /// <summary>Interpolates in OKLab from dark grey to near-white, so the steps look even and stay neutral.</summary>
    /// <param name="intensity">Position on the gradient, 0..1.</param>
    /// <returns>RGB bytes.</returns>
    public static (byte R, byte G, byte B) Blend(double intensity)
    {
        double t = Math.Clamp(intensity, 0, 1);
        return FromOklab(
            Surface.L + ((Peak.L - Surface.L) * t),
            Surface.A + ((Peak.A - Surface.A) * t),
            Surface.B + ((Peak.B - Surface.B) * t));
    }

    /// <summary>Gets the largest finite value in the grid, or 0.</summary>
    /// <param name="values">Rows of values.</param>
    /// <returns>The maximum.</returns>
    public static double Max(IReadOnlyList<IReadOnlyList<double>> values)
    {
        double max = 0;
        foreach (IReadOnlyList<double> row in values)
        {
            foreach (double v in row)
            {
                if (double.IsFinite(v) && v > max)
                {
                    max = v;
                }
            }
        }

        return max;
    }

    private static (double L, double A, double B) ToOklab(byte red, byte green, byte blue)
    {
        double r = ToLinear(red);
        double g = ToLinear(green);
        double b = ToLinear(blue);
        double l = Math.Cbrt((0.4122214708 * r) + (0.5363325363 * g) + (0.0514459929 * b));
        double m = Math.Cbrt((0.2119034982 * r) + (0.6806995451 * g) + (0.1073969566 * b));
        double s = Math.Cbrt((0.0883024619 * r) + (0.2817188376 * g) + (0.6299787005 * b));
        return (
            (0.2104542553 * l) + (0.7936177850 * m) - (0.0040720468 * s),
            (1.9779984951 * l) - (2.4285922050 * m) + (0.4505937099 * s),
            (0.0259040371 * l) + (0.7827717662 * m) - (0.8086757660 * s));
    }

    private static (byte R, byte G, byte B) FromOklab(double lightness, double a, double b)
    {
        double l = Math.Pow(lightness + (0.3963377774 * a) + (0.2158037573 * b), 3);
        double m = Math.Pow(lightness - (0.1055613458 * a) - (0.0638541728 * b), 3);
        double s = Math.Pow(lightness - (0.0894841775 * a) - (1.2914855480 * b), 3);
        return (
            FromLinear((4.0767416621 * l) - (3.3077115913 * m) + (0.2309699292 * s)),
            FromLinear((-1.2684380046 * l) + (2.6097574011 * m) - (0.3413193965 * s)),
            FromLinear((-0.0041960863 * l) - (0.7034186147 * m) + (1.7076147010 * s)));
    }

    private static double ToLinear(byte value)
    {
        double c = value / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private static byte FromLinear(double value)
    {
        double c = Math.Clamp(value, 0, 1);
        double encoded = c <= 0.0031308 ? c * 12.92 : (1.055 * Math.Pow(c, 1 / 2.4)) - 0.055;
        return (byte)Math.Round(encoded * 255);
    }
}
