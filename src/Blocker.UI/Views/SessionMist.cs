using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Blocker.UI.Views;

/// <summary>
/// The haze and mist between the landscape and the text of the session card. At rest it is only <see cref="Haze"/>; while the card changes,
/// two banks and two wisps of baked mist (<c>eng/look/mist.py</c>) drift over it at different speeds.
/// </summary>
internal sealed class SessionMist : Control
{
    public static readonly StyledProperty<IBrush?> HazeProperty = AvaloniaProperty.Register<SessionMist, IBrush?>(nameof(Haze));

    public static readonly StyledProperty<SessionPose> PoseProperty = AvaloniaProperty.Register<SessionMist, SessionPose>(nameof(Pose), SessionPose.Idle);

    private static Bitmap? _tiles;

    static SessionMist() => AffectsRender<SessionMist>(HazeProperty, PoseProperty);

    public SessionMist()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
    }

    /// <summary>Gets or sets the haze behind the text.</summary>
    public IBrush? Haze
    {
        get => GetValue(HazeProperty);
        set => SetValue(HazeProperty, value);
    }

    /// <summary>Gets or sets where the mist is.</summary>
    public SessionPose Pose
    {
        get => GetValue(PoseProperty);
        set => SetValue(PoseProperty, value);
    }

    private static Bitmap Tiles
    {
        get
        {
            if (_tiles is null)
            {
                using Stream stream = AssetLoader.Open(new Uri("avares://Blocker.UI/Assets/mist.png"));
                _tiles = new Bitmap(stream);
            }

            return _tiles;
        }
    }

    public override void Render(DrawingContext context)
    {
        SessionPose pose = Pose;
        var card = new Rect(Bounds.Size);
        if (pose.Haze >= 1)
        {
            context.FillRectangle(Haze ?? Brushes.Transparent, card);
        }
        else
        {
            using (context.PushOpacityMask(Clearing(pose.Haze), card))
            {
                context.FillRectangle(Haze ?? Brushes.Transparent, card);
            }
        }

        Drift(context, 0, new Rect(-0.24 - (1.3 * pose.Spread), -0.24 - (0.16 * pose.Lift), 1.5, 1.52), pose.Bank);
        Drift(context, 1, new Rect(-0.26 + (1.3 * pose.Spread), -0.2 - (0.12 * pose.Lift), 1.5, 1.52), pose.Bank);
        Drift(context, 2, new Rect(-0.3 - (1.75 * pose.Spread), -0.18 - (0.3 * pose.Lift), 1.3, 0.95), pose.Wisps);
        Drift(context, 2, new Rect(0.05 + (1.6 * pose.Spread), 0.3 - (0.22 * pose.Lift), 1.2, 0.85), pose.Wisps, mirrored: true);
    }

    private static RadialGradientBrush Clearing(double haze) => new()
    {
        Center = new RelativePoint(0.37, 0.47, RelativeUnit.Relative),
        GradientOrigin = new RelativePoint(0.37, 0.47, RelativeUnit.Relative),
        RadiusX = new RelativeScalar(0.52, RelativeUnit.Relative),
        RadiusY = new RelativeScalar(0.42, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Veil(haze), 0),
            new GradientStop(Veil(double.Lerp(haze, 1, 0.12)), 0.35),
            new GradientStop(Veil(double.Lerp(haze, 1, 0.72)), 0.72),
            new GradientStop(Colors.White, 1),
        },
    };

    private static Color Veil(double opacity) => new((byte)Math.Round(255 * Math.Clamp(opacity, 0, 1)), 255, 255, 255);

    private void Drift(DrawingContext context, int tile, Rect place, double opacity, bool mirrored = false)
    {
        var target = new Rect(place.X * Bounds.Width, place.Y * Bounds.Height, place.Width * Bounds.Width, place.Height * Bounds.Height);
        if (opacity <= 0.003 || !target.Intersects(new Rect(Bounds.Size)))
        {
            return;
        }

        double height = Tiles.Size.Height / 3;
        Matrix flip = mirrored ? Matrix.CreateScale(-1, 1) * Matrix.CreateTranslation(target.X + target.Right, 0) : Matrix.Identity;
        using (context.PushTransform(flip))
        using (context.PushOpacity(opacity))
        {
            context.DrawImage(Tiles, new Rect(0, tile * height, Tiles.Size.Width, height), target);
        }
    }
}
