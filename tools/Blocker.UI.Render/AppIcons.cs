using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Blocker.UI.Render;

/// <summary>Draws the placeholder application icons of the allowlist picker: a rounded colour tile with the app's initial.</summary>
internal static class AppIcons
{
    private const int Size = 32;

    /// <summary>Creates a 32 px PNG, base64 encoded like the service delivers icons.</summary>
    /// <param name="letter">Initial drawn on the tile.</param>
    /// <param name="rgb">Tile colour as 0xRRGGBB.</param>
    /// <returns>Base64 of the PNG bytes.</returns>
    public static string Png(char letter, int rgb)
    {
        var tile = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        var text = new FormattedText(
            letter.ToString(),
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface("Inter", FontStyle.Normal, FontWeight.SemiBold),
            18,
            Brushes.White);
        var bitmap = new RenderTargetBitmap(new PixelSize(Size, Size), new Vector(96, 96));
        using (DrawingContext context = bitmap.CreateDrawingContext())
        {
            context.DrawRectangle(tile, null, new RoundedRect(new Rect(1, 1, Size - 2, Size - 2), 7));
            context.DrawText(text, new Point((Size - text.Width) / 2, (Size - text.Height) / 2));
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, PngBitmapEncoderOptions.Default);
        return Convert.ToBase64String(stream.ToArray());
    }
}
