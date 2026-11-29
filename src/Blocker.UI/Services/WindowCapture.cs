using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Blocker.Core.Feedback;

namespace Blocker.UI.Services;

/// <summary>Takes a picture of the application's main window.</summary>
internal interface IWindowCapture
{
    /// <summary>Renders the main window.</summary>
    /// <returns>PNG bytes, or <see langword="null"/> when the window is not visible.</returns>
    byte[]? CapturePng();
}

/// <summary>Renders the main window through WPF; nothing outside the application is captured.</summary>
internal sealed class WindowCapture : IWindowCapture
{
    /// <inheritdoc />
    public byte[]? CapturePng()
    {
        Window? window = Application.Current?.MainWindow;
        if (window is not { IsVisible: true, WindowState: not WindowState.Minimized } || window.ActualWidth < 1 || window.ActualHeight < 1)
        {
            return null;
        }

        double scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
        byte[] png = Render(window, scale);
        return png.Length <= ReportLimits.MaxScreenshotBytes || scale <= 1 ? png : Render(window, 1);
    }

    private static byte[] Render(Window window, double scale)
    {
        int width = (int)Math.Ceiling(window.ActualWidth * scale);
        int height = (int)Math.Ceiling(window.ActualHeight * scale);
        DrawingVisual visual = new();
        using (DrawingContext context = visual.RenderOpen())
        {
            context.DrawRectangle(
                new VisualBrush(window) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top },
                null,
                new Rect(0, 0, window.ActualWidth, window.ActualHeight));
        }

        RenderTargetBitmap bitmap = new(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        PngBitmapEncoder encoder = new();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using MemoryStream stream = new();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
