using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Blocker.Core.Feedback;

namespace Blocker.UI.Services;

/// <summary>Takes a picture of the application's main window.</summary>
internal interface IWindowCapture
{
    /// <summary>Renders the main window.</summary>
    /// <returns>PNG bytes, or <see langword="null"/> when the window is not visible.</returns>
    byte[]? CapturePng();
}

/// <summary>Renders the main window's own visual tree; nothing outside the application is captured.</summary>
internal sealed class WindowCapture : IWindowCapture
{
    /// <inheritdoc />
    public byte[]? CapturePng()
    {
        if (MainWindowAccess.Current is not { IsVisible: true, WindowState: not WindowState.Minimized } window || window.Bounds.Width < 1 || window.Bounds.Height < 1)
        {
            return null;
        }

        double scale = window.RenderScaling;
        byte[] png = Render(window, scale);
        return png.Length <= ReportLimits.MaxScreenshotBytes || scale <= 1 ? png : Render(window, 1);
    }

    private static byte[] Render(Window window, double scale)
    {
        PixelSize size = new((int)Math.Ceiling(window.Bounds.Width * scale), (int)Math.Ceiling(window.Bounds.Height * scale));
        using RenderTargetBitmap bitmap = new(size, new Vector(96 * scale, 96 * scale));
        bitmap.Render(window);
        using MemoryStream stream = new();
        bitmap.Save(stream, new PngBitmapEncoderOptions());
        return stream.ToArray();
    }
}
