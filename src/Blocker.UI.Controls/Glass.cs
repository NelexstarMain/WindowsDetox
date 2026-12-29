using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;

namespace Blocker.UI.Controls;

/// <summary>What a pane of glass is made of.</summary>
public enum GlassMaterial
{
    /// <summary>No glass; the border keeps its own background.</summary>
    None,

    /// <summary>Milky glass, the default surface.</summary>
    Paper,

    /// <summary>Clearer glass that lets more of the landscape's colour through.</summary>
    Mist,

    /// <summary>Smoked dark glass.</summary>
    Ink,
}

/// <summary>
/// Frosted glass. A <see cref="Border"/> with a <see cref="MaterialProperty"/> shows the blurred, tinted copy of the window's
/// <see cref="GlassLandscape"/> that lies exactly behind it, and follows when it moves. Without a landscape it keeps its own background.
/// </summary>
public static class Glass
{
    /// <summary>Identifies the material of a border.</summary>
    public static readonly AttachedProperty<GlassMaterial> MaterialProperty =
        AvaloniaProperty.RegisterAttached<Border, GlassMaterial>("Material", typeof(Glass));

    private static readonly AttachedProperty<Pane?> PaneProperty =
        AvaloniaProperty.RegisterAttached<Border, Pane?>("Pane", typeof(Glass));

    private static readonly Dictionary<GlassMaterial, Bitmap> Frosts = [];

    static Glass() => MaterialProperty.Changed.AddClassHandler<Border>((border, _) =>
    {
        border.GetValue(PaneProperty)?.Dispose();
        border.SetValue(PaneProperty, GetMaterial(border) == GlassMaterial.None ? null : new Pane(border, GetMaterial(border)));
    });

    /// <summary>Reads <see cref="MaterialProperty"/>.</summary>
    /// <param name="border">The border.</param>
    /// <returns>Its material.</returns>
    public static GlassMaterial GetMaterial(Border border) => border.GetValue(MaterialProperty);

    /// <summary>Sets <see cref="MaterialProperty"/>.</summary>
    /// <param name="border">The border.</param>
    /// <param name="value">Its material.</param>
    public static void SetMaterial(Border border, GlassMaterial value) => border.SetValue(MaterialProperty, value);

    /// <summary>Gets the rectangle an image covers when it fills <paramref name="area"/> without distortion, centred.</summary>
    /// <param name="image">Image size.</param>
    /// <param name="area">Area to fill.</param>
    /// <returns>The rectangle, at least as large as the area.</returns>
    public static Rect Cover(Size image, Size area)
    {
        double scale = Math.Max(area.Width / image.Width, area.Height / image.Height);
        Size covered = image * scale;
        return new Rect(new Point((area.Width - covered.Width) / 2, (area.Height - covered.Height) / 2), covered);
    }

    private static Bitmap Frost(GlassMaterial material)
    {
        if (!Frosts.TryGetValue(material, out Bitmap? frost))
        {
            string name = material switch { GlassMaterial.Ink => "ink", GlassMaterial.Mist => "mist", _ => "paper" };
            using Stream stream = AssetLoader.Open(new Uri($"avares://Blocker.UI.Controls/Assets/frost-{name}.jpg"));
            Frosts[material] = frost = new Bitmap(stream);
        }

        return frost;
    }

    private sealed class Pane : IDisposable
    {
        private readonly Border _border;
        private readonly ImageBrush _brush;
        private GlassLandscape? _landscape;
        private IDisposable? _background;

        public Pane(Border border, GlassMaterial material)
        {
            _border = border;
            _brush = new ImageBrush(Frost(material)) { Stretch = Stretch.Fill };
            border.AttachedToVisualTree += OnAttached;
            border.DetachedFromVisualTree += OnDetached;
            border.LayoutUpdated += OnLayoutUpdated;
            Follow();
        }

        public void Dispose()
        {
            _border.AttachedToVisualTree -= OnAttached;
            _border.DetachedFromVisualTree -= OnDetached;
            _border.LayoutUpdated -= OnLayoutUpdated;
            Clear();
        }

        private void OnAttached(object? sender, VisualTreeAttachmentEventArgs e) => Follow();

        private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e) => Clear();

        private void OnLayoutUpdated(object? sender, EventArgs e) => Follow();

        private void Clear()
        {
            _background?.Dispose();
            (_background, _landscape) = (null, null);
        }

        // Positions are added up from layout only: an entrance slide moves the pane for a moment and must not leave the frost shifted.
        private void Follow()
        {
            _landscape ??= TopLevel.GetTopLevel(_border) is { } window ? GlassLandscape.Of(window) : null;
            if (_landscape is null || _landscape.Bounds.Width <= 0)
            {
                return;
            }

            Point offset = Origin(_border) - Origin(_landscape);
            var rect = new RelativeRect(_landscape.ImageRect.Translate(new Vector(-offset.X, -offset.Y)), RelativeUnit.Absolute);
            if (_brush.DestinationRect != rect)
            {
                _brush.DestinationRect = rect;
            }

            _background ??= _border.SetValue(Border.BackgroundProperty, _brush, BindingPriority.Animation);
        }

        private static Point Origin(Visual visual)
        {
            double x = 0;
            double y = 0;
            for (Visual? current = visual; current is not null; current = current.GetVisualParent())
            {
                x += current.Bounds.X;
                y += current.Bounds.Y;
            }

            return new Point(x, y);
        }
    }
}

/// <summary>The misty lake behind the window's content: the picture every pane of <see cref="Glass"/> in the window blurs.</summary>
public sealed class GlassLandscape : Control
{
    private static readonly AttachedProperty<GlassLandscape?> InstanceProperty =
        AvaloniaProperty.RegisterAttached<TopLevel, GlassLandscape?>("Instance", typeof(GlassLandscape));

    private static Bitmap? _picture;

    /// <summary>Initializes a new instance of the <see cref="GlassLandscape"/> class.</summary>
    public GlassLandscape()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);
    }

    internal Rect ImageRect => Glass.Cover(Picture.Size, Bounds.Size);

    private static Bitmap Picture
    {
        get
        {
            if (_picture is null)
            {
                using Stream stream = AssetLoader.Open(new Uri("avares://Blocker.UI.Controls/Assets/landscape.jpg"));
                _picture = new Bitmap(stream);
            }

            return _picture;
        }
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context) => context.DrawImage(Picture, ImageRect);

    internal static GlassLandscape? Of(TopLevel window) => window.GetValue(InstanceProperty);

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        TopLevel.GetTopLevel(this)?.SetValue(InstanceProperty, this);
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        TopLevel.GetTopLevel(this)?.ClearValue(InstanceProperty);
    }
}
