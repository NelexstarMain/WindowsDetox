using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Blocker.Stub;

/// <summary>Turns an executable path into its icon; <see langword="null"/> when the file has none, cannot be read or the platform is not Windows.</summary>
internal sealed partial class ExecutableIconConverter : IValueConverter
{
    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (!OperatingSystem.IsWindows() || value is not string { Length: > 0 } path || !File.Exists(path))
        {
            return null;
        }

        try
        {
            return ExtractIcon(path);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static WriteableBitmap? ExtractIcon(string path)
    {
        nint[] large = new nint[1];
        if (ExtractIconEx(path, 0, large, null, 1) < 1 || large[0] == 0)
        {
            return null;
        }

        nint icon = large[0];
        IconInfo info = default;
        try
        {
            if (!GetIconInfo(icon, out info) || info.ColorBitmap == 0)
            {
                return null;
            }

            return ReadColorBitmap(info.ColorBitmap);
        }
        finally
        {
            if (info.ColorBitmap != 0)
            {
                DeleteObject(info.ColorBitmap);
            }

            if (info.MaskBitmap != 0)
            {
                DeleteObject(info.MaskBitmap);
            }

            DestroyIcon(icon);
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static WriteableBitmap? ReadColorBitmap(nint colorBitmap)
    {
        if (GetObject(colorBitmap, Marshal.SizeOf<BitmapDescription>(), out BitmapDescription description) == 0 || description.Width <= 0 || description.Height <= 0)
        {
            return null;
        }

        int width = description.Width;
        int height = description.Height;
        BitmapInfoHeader header = new()
        {
            Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
            Width = width,
            Height = -height,
            Planes = 1,
            BitCount = 32,
        };
        byte[] pixels = new byte[width * height * 4];
        nint deviceContext = GetDC(0);
        try
        {
            if (GetDIBits(deviceContext, colorBitmap, 0, (uint)height, pixels, ref header, 0) == 0)
            {
                return null;
            }
        }
        finally
        {
            _ = ReleaseDC(0, deviceContext);
        }

        if (!HasAlpha(pixels))
        {
            for (int i = 3; i < pixels.Length; i += 4)
            {
                pixels[i] = 255;
            }
        }

        WriteableBitmap bitmap = new(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Unpremul);
        using ILockedFramebuffer frame = bitmap.Lock();
        for (int y = 0; y < height; y++)
        {
            Marshal.Copy(pixels, y * width * 4, frame.Address + (y * frame.RowBytes), width * 4);
        }

        return bitmap;
    }

    private static bool HasAlpha(byte[] pixels)
    {
        for (int i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] != 0)
            {
                return true;
            }
        }

        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        public int IsIcon;
        public uint HotspotX;
        public uint HotspotY;
        public nint MaskBitmap;
        public nint ColorBitmap;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapDescription
    {
        public int Type;
        public int Width;
        public int Height;
        public int WidthBytes;
        public ushort Planes;
        public ushort BitsPixel;
        public nint Bits;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ColorsUsed;
        public uint ColorsImportant;
    }

    [LibraryImport("shell32.dll", EntryPoint = "ExtractIconExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint ExtractIconEx(string fileName, int iconIndex, [Out] nint[]? large, [Out] nint[]? small, uint icons);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetIconInfo(nint icon, out IconInfo info);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint icon);

    [LibraryImport("user32.dll")]
    private static partial nint GetDC(nint window);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(nint window, nint deviceContext);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(nint handle);

    [LibraryImport("gdi32.dll", EntryPoint = "GetObjectW")]
    private static partial int GetObject(nint handle, int size, out BitmapDescription description);

    [LibraryImport("gdi32.dll")]
    private static partial int GetDIBits(nint deviceContext, nint bitmap, uint startScan, uint scanLines, [Out] byte[] bits, ref BitmapInfoHeader info, uint usage);
}
