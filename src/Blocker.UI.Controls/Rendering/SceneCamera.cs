namespace Blocker.UI.Controls.Rendering;

/// <summary>
/// Platform-neutral camera math of <see cref="SceneMath"/>: a yaw in degrees around the grid centre (counter-clockwise seen from above),
/// the isometric projection and its inverse on the ground plane.
/// </summary>
internal static class SceneCamera
{
    /// <summary>Screen x per unit of (x - z).</summary>
    public const double Cos30 = 0.8660254037844386;

    /// <summary>Screen y per unit of (x + z).</summary>
    public const double Sin30 = 0.5;

    /// <summary>Screen y per unit of height; true isometric foreshortening of the vertical axis.</summary>
    public const double Vertical = 0.8165;

    /// <summary>Degrees of yaw per pixel of horizontal drag.</summary>
    public const double DegreesPerPixel = 0.5;

    private const double QuarterTolerance = 1e-6;

    /// <summary>Normalizes a yaw to 0 (inclusive) .. 360 (exclusive).</summary>
    public static double Normalize(double yaw)
    {
        double wrapped = yaw % 360;
        return wrapped < 0 ? wrapped + 360 : wrapped;
    }

    /// <summary>Turns a point around the vertical axis by <paramref name="yaw"/>.</summary>
    public static (double X, double Z) Rotate(double x, double z, double yaw)
    {
        double normalized = Normalize(yaw);
        double quarters = normalized / 90;
        if (Math.Abs(quarters - Math.Round(quarters)) < QuarterTolerance)
        {
            return ((int)Math.Round(quarters) & 3) switch
            {
                1 => (-z, x),
                2 => (-x, -z),
                3 => (z, -x),
                _ => (x, z),
            };
        }

        double radians = normalized * Math.PI / 180;
        double cos = Math.Cos(radians), sin = Math.Sin(radians);
        return ((x * cos) - (z * sin), (x * sin) + (z * cos));
    }

    /// <summary>Projects a camera-space point (grid centre at the origin) to unscaled screen units.</summary>
    public static (double X, double Y) Screen(double x, double y, double z) =>
        ((x - z) * Cos30, ((x + z) * Sin30) - (y * Vertical));

    /// <summary>Projects a world point of the grid to unscaled screen units.</summary>
    public static (double X, double Y) WorldToScreen(int columns, int rows, double yaw, double x, double y, double z)
    {
        (double cx, double cz) = Rotate(x - (columns / 2.0), z - (rows / 2.0), yaw);
        return Screen(cx, y, cz);
    }

    /// <summary>The world point on the ground plane under an unscaled screen point.</summary>
    public static (double X, double Z) ScreenToGround(int columns, int rows, double yaw, double screenX, double screenY)
    {
        double a = screenX / Cos30;
        double b = screenY / Sin30;
        (double x, double z) = Rotate((a + b) / 2, (b - a) / 2, -yaw);
        return (x + (columns / 2.0), z + (rows / 2.0));
    }

    /// <summary>The tile under an unscaled screen point on the ground plane, or <see langword="null"/> outside the grid.</summary>
    public static (int Column, int Row)? TileAt(int columns, int rows, double yaw, double screenX, double screenY)
    {
        (double x, double z) = ScreenToGround(columns, rows, yaw, screenX, screenY);
        int column = (int)Math.Floor(x);
        int row = (int)Math.Floor(z);
        return column >= 0 && column < columns && row >= 0 && row < rows ? (column, row) : null;
    }

    /// <summary>Distance of a world ground point along the view direction; larger is nearer to the camera.</summary>
    public static double Depth(int columns, int rows, double yaw, double x, double z)
    {
        (double cx, double cz) = Rotate(x - (columns / 2.0), z - (rows / 2.0), yaw);
        return cx + cz;
    }

    /// <summary>The next multiple of 90 degrees in the given turning direction, strictly away from the current yaw.</summary>
    public static double NextQuarter(double yaw, bool counterClockwise)
    {
        double quarters = Normalize(yaw) / 90;
        double next = counterClockwise ? Math.Floor(quarters + QuarterTolerance) + 1 : Math.Ceiling(quarters - QuarterTolerance) - 1;
        return Normalize(next * 90);
    }

    /// <summary>The yaw a turn from <paramref name="fromYaw"/> to <paramref name="toYaw"/> has reached at <paramref name="progress"/> (0 to 1), going the shorter way around.</summary>
    public static double Between(double fromYaw, double toYaw, double progress)
    {
        if (progress >= 1)
        {
            return Normalize(toYaw);
        }

        double shortest = Normalize(toYaw - fromYaw + 180) - 180;
        return Normalize(fromYaw + (shortest * Math.Max(progress, 0)));
    }

    /// <summary>How far, in pixels, a left press may wander and still count as a click rather than a turn.</summary>
    public const double ClickSlop = 4;

    /// <summary>Whether a left press that moved by (<paramref name="deltaX"/>, <paramref name="deltaY"/>) pixels turns the view instead of clicking.</summary>
    public static bool IsTurnDrag(double deltaX, double deltaY) => Math.Abs(deltaX) > ClickSlop || Math.Abs(deltaY) > ClickSlop;

    /// <summary>The yaw after dragging <paramref name="deltaX"/> pixels horizontally from <paramref name="startYaw"/>.</summary>
    public static double Dragged(double startYaw, double deltaX) => Normalize(startYaw - (deltaX * DegreesPerPixel));

    /// <summary>Half the screen width and height the ground occupies at its widest over every yaw.</summary>
    public static (double X, double Y) GroundHalfExtent(int columns, int rows)
    {
        double reach = Math.Sqrt(((double)columns * columns) + ((double)rows * rows)) / 2 * Math.Sqrt(2);
        return (reach * Cos30, reach * Sin30);
    }
}
