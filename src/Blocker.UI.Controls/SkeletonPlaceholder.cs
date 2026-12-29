using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;

namespace Blocker.UI.Controls;

/// <summary>The kind of list a <see cref="SkeletonPlaceholder"/> stands in for.</summary>
public enum SkeletonShape
{
    /// <summary>A wrapping grid of 80 x 82 app tiles (icon over name).</summary>
    Tiles,

    /// <summary>A list of app rows (icon, name and a muted line).</summary>
    Rows,
}

/// <summary>
/// Stand-in for a list that is still loading: faint shapes where the icons and names will be, fading out towards the bottom, with light
/// moving over them as over water: a slanted band that ripples from row to row and a fainter one behind it. Calm and colourless; when
/// Windows has animations switched off the shapes stay still.
/// </summary>
public sealed class SkeletonPlaceholder : Control
{
    /// <summary>Identifies the <see cref="Shape"/> styled property.</summary>
    public static readonly StyledProperty<SkeletonShape> ShapeProperty =
        AvaloniaProperty.Register<SkeletonPlaceholder, SkeletonShape>(nameof(Shape), SkeletonShape.Tiles);

    /// <summary>Identifies the <see cref="Elapsed"/> styled property.</summary>
    public static readonly StyledProperty<double> ElapsedProperty =
        AvaloniaProperty.Register<SkeletonPlaceholder, double>(nameof(Elapsed));

    /// <summary>One sweep of the shimmer plus its pause.</summary>
    public static readonly TimeSpan SweepPeriod = TimeSpan.FromMilliseconds(1600);

    private const double SweepShare = 0.7;
    private const double Lean = 0.35;
    private const double Waver = 10;
    private const double TileWidth = 80;
    private const double TileHeight = 82;
    private const double TileGap = 8;
    private const double RowHeight = 40;
    private const double RowGap = 2;
    private static readonly double[] TitleShares = [0.72, 0.5, 0.86, 0.62];

    private long? _shownAt;
    private bool _leaving;
    private bool _gone;
    private int _departure;
    private bool _ticking;

    static SkeletonPlaceholder()
    {
        IsVisibleProperty.OverrideMetadata<SkeletonPlaceholder>(new StyledPropertyMetadata<bool>(true, coerce: CoerceIsVisible));
        AffectsRender<SkeletonPlaceholder>(ShapeProperty, ElapsedProperty);
        IsVisibleProperty.Changed.AddClassHandler<SkeletonPlaceholder>((skeleton, _) => skeleton.UpdateTicking());
    }

    /// <summary>Initializes a new instance of the <see cref="SkeletonPlaceholder"/> class.</summary>
    public SkeletonPlaceholder()
    {
        IsHitTestVisible = false;
        AttachedToVisualTree += (_, _) => UpdateTicking();
        DetachedFromVisualTree += (_, _) => StopTicking();
    }

    /// <summary>Gets or sets which list the placeholder stands in for.</summary>
    public SkeletonShape Shape
    {
        get => GetValue(ShapeProperty);
        set => SetValue(ShapeProperty, value);
    }

    /// <summary>Gets or sets how long the light has been moving, in seconds.</summary>
    public double Elapsed
    {
        get => GetValue(ElapsedProperty);
        set => SetValue(ElapsedProperty, value);
    }

    /// <summary>One placeholder shape.</summary>
    /// <param name="Bounds">Where it is drawn.</param>
    /// <param name="IsIcon">Whether it stands for an icon rather than a line of text.</param>
    public readonly record struct Bone(Rect Bounds, bool IsIcon);

    /// <summary>The placeholder shapes for a list of <paramref name="shape"/> in <paramref name="size"/>, every one inside it.</summary>
    /// <param name="shape">The list kind.</param>
    /// <param name="size">The space to fill.</param>
    /// <returns>Icons and text lines, top to bottom.</returns>
    public static IReadOnlyList<Bone> Layout(SkeletonShape shape, Size size) =>
        shape == SkeletonShape.Tiles ? TileBones(size) : RowBones(size);

    /// <summary>
    /// The x of the shimmer band's centre <paramref name="elapsed"/> after it started: it travels from a band's width left of the edge to a
    /// band's width right of it during the first part of every <see cref="SweepPeriod"/>, then rests out of sight.
    /// </summary>
    /// <param name="elapsed">Time since the shimmer started.</param>
    /// <param name="width">Width of the placeholder.</param>
    /// <returns>The centre x.</returns>
    public static double BandCenter(TimeSpan elapsed, double width)
    {
        double band = BandHalfWidth(width);
        double phase = (elapsed.Ticks % SweepPeriod.Ticks) / (double)SweepPeriod.Ticks;
        double progress = Motion.EaseInOut(Math.Min(phase / SweepShare, 1));
        return -band + (progress * (width + (2 * band)));
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() => new ControlAutomationPeer(this);

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        Size size = Bounds.Size;
        bool moving = Motion.Enabled;
        Color bone = Shade("Blocker.Skeleton.Bone");
        Color glint = Shade("Blocker.Skeleton.Glint");
        IBrush still = new ImmutableSolidColorBrush(bone);
        TimeSpan elapsed = TimeSpan.FromSeconds(Elapsed);
        double half = BandHalfWidth(size.Width);
        double top = double.NaN;
        IBrush fill = still;
        foreach (Bone shape in Layout(Shape, size))
        {
            if (moving && shape.Bounds.Top != top)
            {
                top = shape.Bounds.Top;
                fill = WaterBrush(Ripple(elapsed, size, top), half, bone, glint);
            }

            double fade = 1 - (0.75 * (shape.Bounds.Top / Math.Max(size.Height, 1)));
            double radius = shape.IsIcon ? 6 : shape.Bounds.Height / 2;
            using (context.PushOpacity(fade))
            {
                context.DrawRectangle(fill, null, new RoundedRect(shape.Bounds, radius));
            }
        }
    }

    /// <summary>
    /// Where the crest of light is in the row at <paramref name="top"/>: the band leans and wavers as it goes down, like a reflection on
    /// water, and leaves every row dark while it rests.
    /// </summary>
    /// <param name="elapsed">Time since the light started.</param>
    /// <param name="size">Size of the placeholder.</param>
    /// <param name="top">Top of the row.</param>
    /// <returns>The centre x of the band in that row.</returns>
    public static double Ripple(TimeSpan elapsed, Size size, double top)
    {
        double half = BandHalfWidth(size.Width);
        double progress = (BandCenter(elapsed, size.Width) + half) / (size.Width + (2 * half));
        double reach = size.Width + (size.Height * Lean) + (3 * half) + (2 * Waver);
        return -half - Waver + (progress * reach) - (top * Lean) + (Waver * Math.Sin((top / 23) + (elapsed.TotalSeconds * 5)));
    }

    private static bool CoerceIsVisible(AvaloniaObject d, bool value)
    {
        var skeleton = (SkeletonPlaceholder)d;
        if (value)
        {
            skeleton.Show();
            return true;
        }

        return skeleton.ShouldLinger();
    }

    private static double BandHalfWidth(double width) => Math.Max(width * 0.25, 60);

    private static LinearGradientBrush WaterBrush(double center, double half, Color bone, Color glint)
    {
        Color echo = Color.FromArgb(
            (byte)((bone.A + glint.A) / 2),
            (byte)((bone.R + glint.R) / 2),
            (byte)((bone.G + glint.G) / 2),
            (byte)((bone.B + glint.B) / 2));
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(center - (2 * half), 0, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(center + half, 0, RelativeUnit.Absolute),
            GradientStops =
            {
                new GradientStop(bone, 0),
                new GradientStop(echo, 0.22),
                new GradientStop(bone, 0.4),
                new GradientStop(glint, 0.667),
                new GradientStop(bone, 1),
            },
        };
    }

    private Color Shade(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out object? found) && found is ISolidColorBrush brush ? brush.Color : Colors.Transparent;

    private static List<Bone> TileBones(Size size)
    {
        List<Bone> bones = [];
        for (double top = 0; top + TileHeight <= size.Height; top += TileHeight + TileGap)
        {
            for (double left = 0; left + TileWidth <= size.Width; left += TileWidth + TileGap)
            {
                bones.Add(new Bone(new Rect(left + 26, top + 8, 28, 28), IsIcon: true));
                bones.Add(new Bone(new Rect(left + 16, top + 46, 48, 8), IsIcon: false));
            }
        }

        return bones;
    }

    private static List<Bone> RowBones(Size size)
    {
        List<Bone> bones = [];
        double textWidth = Math.Max(size.Width - 44 - 32, 0);
        int index = 0;
        for (double top = 0; top + RowHeight <= size.Height; top += RowHeight + RowGap, index++)
        {
            double title = textWidth * TitleShares[index % TitleShares.Length];
            bones.Add(new Bone(new Rect(10, top + 8, 24, 24), IsIcon: true));
            bones.Add(new Bone(new Rect(44, top + 10, title, 10), IsIcon: false));
            bones.Add(new Bone(new Rect(44, top + 25, title * 0.6, 7), IsIcon: false));
        }

        return bones;
    }

    private void Show()
    {
        _departure++;
        Motion.Stop(this, OpacityProperty);
        ClearValue(OpacityProperty);
        _leaving = false;
        _gone = false;
        _shownAt = TimeProvider.System.GetTimestamp();
    }

    private bool ShouldLinger()
    {
        if (_gone || !this.IsAttachedToVisualTree() || !Motion.Enabled || _shownAt is null)
        {
            _leaving = false;
            return false;
        }

        if (!_leaving)
        {
            _leaving = true;
            _ = FadeOutAsync(++_departure, Motion.SkeletonHold(TimeProvider.System.GetElapsedTime(_shownAt.Value)));
        }

        return true;
    }

    private async Task FadeOutAsync(int departure, TimeSpan hold)
    {
        await Motion.Animate(this, OpacityProperty, 1, 0, Motion.Normal, leaving: true, hold: true, delay: hold);
        if (departure != _departure)
        {
            return;
        }

        _gone = true;
        CoerceValue(IsVisibleProperty);
        ClearValue(OpacityProperty);
    }

    private void UpdateTicking()
    {
        if (IsVisible && this.IsAttachedToVisualTree() && Motion.Enabled)
        {
            if (!_ticking)
            {
                _ticking = true;
                _ = Motion.Tween(this, ElapsedProperty, 0, 3600, TimeSpan.FromHours(1), t => t, hold: true);
            }
        }
        else
        {
            StopTicking();
        }
    }

    private void StopTicking()
    {
        _ticking = false;
        Motion.Stop(this, ElapsedProperty);
    }
}
