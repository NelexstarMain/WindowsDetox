using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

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
/// Stand-in for a list that is still loading: faint shapes where the icons and names will be, fading out towards the bottom, with one
/// soft light band sweeping across all of them. Calm and colourless; when Windows has animations switched off the shapes stay still.
/// </summary>
public sealed class SkeletonPlaceholder : FrameworkElement
{
    /// <summary>Identifies the <see cref="Shape"/> dependency property.</summary>
    public static readonly DependencyProperty ShapeProperty = DependencyProperty.Register(
        nameof(Shape), typeof(SkeletonShape), typeof(SkeletonPlaceholder),
        new FrameworkPropertyMetadata(SkeletonShape.Tiles, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>One sweep of the shimmer plus its pause.</summary>
    public static readonly TimeSpan SweepPeriod = TimeSpan.FromMilliseconds(1600);

    private const double SweepShare = 0.7;
    private const double TileWidth = 80;
    private const double TileHeight = 82;
    private const double TileGap = 8;
    private const double RowHeight = 40;
    private const double RowGap = 2;
    private static readonly double[] TitleShares = [0.72, 0.5, 0.86, 0.62];
    private static readonly Color BoneColor = Color.FromArgb(0x10, 0xFF, 0xFF, 0xFF);
    private static readonly Color GlintColor = Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF);

    private long? _shownAt;
    private bool _leaving;
    private bool _gone;
    private DispatcherTimer? _holdTimer;
    private TimeSpan? _start;
    private TimeSpan _elapsed;
    private bool _ticking;

    static SkeletonPlaceholder() =>
        VisibilityProperty.OverrideMetadata(typeof(SkeletonPlaceholder), new FrameworkPropertyMetadata(Visibility.Visible, null, CoerceVisibility));

    /// <summary>Initializes a new instance of the <see cref="SkeletonPlaceholder"/> class.</summary>
    public SkeletonPlaceholder()
    {
        IsHitTestVisible = false;
        IsVisibleChanged += (_, _) => UpdateTicking();
        Loaded += (_, _) => UpdateTicking();
        Unloaded += (_, _) => StopTicking();
    }

    /// <summary>Gets or sets which list the placeholder stands in for.</summary>
    public SkeletonShape Shape
    {
        get => (SkeletonShape)GetValue(ShapeProperty);
        set => SetValue(ShapeProperty, value);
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
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        Size size = RenderSize;
        Brush fill = Motion.Enabled ? Glint(size.Width) : new SolidColorBrush(BoneColor);
        foreach (Bone bone in Layout(Shape, size))
        {
            double fade = 1 - (0.75 * (bone.Bounds.Top / Math.Max(size.Height, 1)));
            double radius = bone.IsIcon ? 6 : bone.Bounds.Height / 2;
            drawingContext.PushOpacity(fade);
            drawingContext.DrawRoundedRectangle(fill, null, bone.Bounds, radius, radius);
            drawingContext.Pop();
        }
    }

    private static object CoerceVisibility(DependencyObject d, object value)
    {
        var skeleton = (SkeletonPlaceholder)d;
        if ((Visibility)value == Visibility.Visible)
        {
            skeleton.Show();
            return value;
        }

        return skeleton.ShouldLinger() ? Visibility.Visible : value;
    }

    private static double BandHalfWidth(double width) => Math.Max(width * 0.25, 60);

    private Brush Glint(double width)
    {
        double center = BandCenter(_elapsed, width);
        double half = BandHalfWidth(width);
        var brush = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(center - half, 0),
            EndPoint = new Point(center + half, 0),
            GradientStops =
            {
                new GradientStop(BoneColor, 0),
                new GradientStop(GlintColor, 0.5),
                new GradientStop(BoneColor, 1),
            },
        };
        brush.Freeze();
        return brush;
    }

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
        _holdTimer?.Stop();
        BeginAnimation(OpacityProperty, null);
        _leaving = false;
        _gone = false;
        _shownAt = TimeProvider.System.GetTimestamp();
    }

    private bool ShouldLinger()
    {
        if (_gone || !IsLoaded || !Motion.Enabled || _shownAt is null)
        {
            _leaving = false;
            return false;
        }

        if (!_leaving)
        {
            _leaving = true;
            TimeSpan hold = Motion.SkeletonHold(TimeProvider.System.GetElapsedTime(_shownAt.Value));
            _holdTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher) { Interval = hold };
            _holdTimer.Tick += (_, _) =>
            {
                _holdTimer.Stop();
                FadeOut();
            };
            _holdTimer.Start();
        }

        return true;
    }

    private void FadeOut()
    {
        DoubleAnimation fade = Motion.Animate(1, 0, Motion.Normal, leaving: true, hold: true);
        fade.Completed += (_, _) =>
        {
            if (!_leaving)
            {
                return;
            }

            _gone = true;
            CoerceValue(VisibilityProperty);
            BeginAnimation(OpacityProperty, null);
        };
        BeginAnimation(OpacityProperty, fade);
    }

    private void UpdateTicking()
    {
        if (IsVisible && IsLoaded && Motion.Enabled)
        {
            if (!_ticking)
            {
                _ticking = true;
                _start = null;
                CompositionTarget.Rendering += OnFrame;
            }
        }
        else
        {
            StopTicking();
        }
    }

    private void StopTicking()
    {
        if (_ticking)
        {
            _ticking = false;
            CompositionTarget.Rendering -= OnFrame;
        }
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
        _start ??= now;
        _elapsed = now - _start.Value;
        InvalidateVisual();
    }
}
