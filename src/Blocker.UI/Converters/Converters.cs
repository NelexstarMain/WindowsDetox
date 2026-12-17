using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Blocker.UI.Converters;

/// <summary>Decodes PNG bytes (the 32 px app icons from the service) into a bitmap; <see langword="null"/> when absent or invalid.</summary>
internal sealed class PngBytesToImageConverter : IValueConverter
{
    private const int IconWidth = 32;

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not byte[] { Length: > 0 } bytes)
        {
            return null;
        }

        try
        {
            using MemoryStream stream = new(bytes);
            return Bitmap.DecodeToWidth(stream, IconWidth);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException or IOException)
        {
            // A corrupt icon only costs the icon: the row still shows the app name.
            return null;
        }
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>
/// Redraws an app icon in the theme: desaturated to neutral grey so every icon sits quietly in the same palette.
/// <see cref="Active"/> icons (selected apps) are brighter than the muted default. Transparency is kept.
/// </summary>
internal sealed class PngBytesToThemedIconConverter : IValueConverter
{
    private static readonly PngBytesToImageConverter Decoder = new();

    /// <summary>Gets or sets whether the icon is drawn in the brighter, selected look.</summary>
    public bool Active { get; set; }

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (Decoder.Convert(value, typeof(Bitmap), null, culture) is not Bitmap decoded)
        {
            return null;
        }

        WriteableBitmap themed = new(decoded.PixelSize, decoded.Dpi, PixelFormat.Bgra8888, AlphaFormat.Premul);
        using ILockedFramebuffer buffer = themed.Lock();
        decoded.CopyPixels(buffer);
        Desaturate(buffer, Active ? 1.0 : 0.7);
        return themed;
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();

    private static unsafe void Desaturate(ILockedFramebuffer buffer, double brightness)
    {
        for (int y = 0; y < buffer.Size.Height; y++)
        {
            byte* row = (byte*)buffer.Address + (y * buffer.RowBytes);
            for (int x = 0; x < buffer.Size.Width; x++)
            {
                byte* pixel = row + (x * 4);
                double luma = (0.114 * pixel[0]) + (0.587 * pixel[1]) + (0.299 * pixel[2]);
                byte gray = (byte)Math.Clamp(luma * brightness, 0, 255);
                pixel[0] = gray;
                pixel[1] = gray;
                pixel[2] = gray;
            }
        }
    }
}
