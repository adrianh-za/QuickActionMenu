using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using QuickActionMenu.Windows;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Streams;

namespace QuickActionMenu.App.Views;

internal static class ShortcutIconLoader
{
    internal static async Task<ImageSource?> LoadAsync(
        string directory, string source, int pixelSize, bool custom, bool isFolder = false)
    {
        try
        {
            var path = Path.GetFullPath(Environment.ExpandEnvironmentVariables(source), directory);
            var extension = Path.GetExtension(path);
            var isApplication = string.Equals(extension, ".exe", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".lnk", StringComparison.OrdinalIgnoreCase);
            if (!custom && !isFolder && isApplication && await Task.Run(() => ShellIcon.Read(path, pixelSize)) is { } icon)
            {
                // Use an image source that owns its pixels so the cached icon can be attached to a tile again.
                var result = new WriteableBitmap(icon.Width, icon.Height);
                icon.Pixels.CopyTo(result.PixelBuffer);
                result.Invalidate();
                return result;
            }

            if (isFolder)
            {
                var folder = await StorageFolder.GetFolderFromPathAsync(path);
                using var thumbnail = await folder.GetThumbnailAsync(ThumbnailMode.SingleItem, (uint)pixelSize);
                return thumbnail is null ? null : await DecodeBitmapAsync(thumbnail, pixelSize);
            }

            var file = await StorageFile.GetFileFromPathAsync(path);
            if (custom && string.Equals(file.FileType, ".svg", StringComparison.OrdinalIgnoreCase))
            {
                using var stream = await file.OpenReadAsync();
                var svg = new SvgImageSource { RasterizePixelWidth = pixelSize, RasterizePixelHeight = pixelSize };
                return await svg.SetSourceAsync(stream) == SvgImageSourceLoadStatus.Success ? svg : null;
            }

            using var bitmapStream = custom ? await file.OpenReadAsync()
                : await file.GetThumbnailAsync(ThumbnailMode.SingleItem, (uint)pixelSize);
            return bitmapStream is null ? null : await DecodeBitmapAsync(bitmapStream, pixelSize);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException or COMException)
        {
            // Unavailable or unsupported sources use the tile's type icon.
            return null;
        }
    }

    private static async Task<BitmapImage> DecodeBitmapAsync(IRandomAccessStream stream, int pixelSize)
    {
        var bitmap = new BitmapImage { DecodePixelWidth = pixelSize };
        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }
}
