using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Blocker.UI.Controls;

namespace Blocker.UI.Views;

/// <summary>
/// Keeps the page that is being navigated away from on screen for a moment: a snapshot of it sits above the content, ignores the pointer and
/// fades out over <see cref="Motion.Exit"/> with the leaving curve, then is removed. A new navigation removes it at once.
/// </summary>
internal sealed class PageGhost
{
    private readonly Canvas _layer;
    private readonly Image _image = new() { Stretch = Stretch.None, IsHitTestVisible = false };
    private EventHandler? _faded;
    private AnimationClock? _fade;

    /// <summary>Creates the ghost on a canvas that covers the content area.</summary>
    /// <param name="layer">Hit-test invisible canvas above the page host.</param>
    public PageGhost(Canvas layer) => _layer = layer;

    /// <summary>Gets the size in device pixels of the snapshot of an element.</summary>
    /// <param name="width">Width in DIPs.</param>
    /// <param name="height">Height in DIPs.</param>
    /// <param name="scaleX">Horizontal DIPs-to-pixels factor.</param>
    /// <param name="scaleY">Vertical DIPs-to-pixels factor.</param>
    /// <returns>Whole pixels, never less than one.</returns>
    internal static (int Width, int Height) PixelSize(double width, double height, double scaleX, double scaleY) =>
        (Math.Max((int)Math.Ceiling(width * scaleX), 1), Math.Max((int)Math.Ceiling(height * scaleY), 1));

    /// <summary>Snapshots a page and fades the snapshot out.</summary>
    /// <param name="page">The page about to be replaced.</param>
    /// <returns><see langword="true"/> when a snapshot is fading; <see langword="false"/> when there was nothing to keep or motion is off.</returns>
    public bool Show(FrameworkElement? page)
    {
        Clear();
        if (!Motion.Enabled || page is not { IsLoaded: true, ActualWidth: > 0, ActualHeight: > 0 } || !_layer.IsLoaded)
        {
            return false;
        }

        DpiScale dpi = VisualTreeHelper.GetDpi(page);
        (int width, int height) = PixelSize(page.ActualWidth, page.ActualHeight, dpi.DpiScaleX, dpi.DpiScaleY);
        RenderTargetBitmap snapshot = new(width, height, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        snapshot.Render(page);
        Point origin = page.TransformToVisual(_layer).Transform(default);

        _image.Source = snapshot;
        _image.Width = page.ActualWidth;
        _image.Height = page.ActualHeight;
        Canvas.SetLeft(_image, origin.X);
        Canvas.SetTop(_image, origin.Y);
        _layer.Children.Add(_image);

        DoubleAnimation fade = Motion.Animate(1, 0, Motion.Exit, leaving: true, hold: true);
        _fade = fade.CreateClock();
        _faded = (_, _) => Clear();
        _fade.Completed += _faded;
        _image.ApplyAnimationClock(UIElement.OpacityProperty, _fade);
        return true;
    }

    /// <summary>Removes the snapshot at once and stops its fade.</summary>
    public void Clear()
    {
        if (_fade is not null)
        {
            _fade.Completed -= _faded;
            _image.ApplyAnimationClock(UIElement.OpacityProperty, null);
            _fade = null;
            _faded = null;
        }

        _layer.Children.Remove(_image);
        _image.Source = null;
    }
}
