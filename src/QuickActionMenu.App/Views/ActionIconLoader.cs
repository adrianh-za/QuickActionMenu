using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Windows;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Streams;

namespace QuickActionMenu.App.Views;

internal static class ActionIconLoader
{
    internal static Task<ImageSource?> LoadDefaultAsync(
        string directory, string target, int pixelSize, ActionType type, CancellationToken cancellationToken) => type switch
    {
        ActionType.Website => WebsiteIconLoader.LoadAsync(target, pixelSize, cancellationToken),
        ActionType.PackagedApplication => LoadAsync(directory, InstalledApps.ShellPath(target), pixelSize, custom: false, shellItem: true),
        ActionType.Application or ActionType.Shortcut or ActionType.File or ActionType.Folder
            => LoadAsync(directory, target, pixelSize, custom: false, isFolder: type == ActionType.Folder),
        _ => Task.FromResult<ImageSource?>(null),
    };

    internal static async Task<ImageSource?> LoadAsync(
        string directory, string source, int pixelSize, bool custom, bool isFolder = false, bool shellItem = false)
    {
        try
        {
            var path = shellItem ? source : Path.GetFullPath(Environment.ExpandEnvironmentVariables(source), directory);
            var extension = Path.GetExtension(path);
            var isApplication = string.Equals(extension, ".exe", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".lnk", StringComparison.OrdinalIgnoreCase);
            if (!custom && !isFolder && (shellItem || isApplication) && await ShellIcon.ReadAsync(path, pixelSize) is { } icon)
            {
                // Use an image source that owns its pixels so the cached icon can be attached to a tile again.
                var result = new WriteableBitmap(icon.Width, icon.Height);
                icon.Pixels.CopyTo(result.PixelBuffer);
                result.Invalidate();
                return result;
            }

            if (shellItem)
            {
                return null;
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
                return await DecodeSvgAsync(stream, pixelSize);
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

    internal static async Task<SvgImageSource?> DecodeSvgAsync(IRandomAccessStream stream, int pixelSize)
    {
        var svg = new SvgImageSource { RasterizePixelWidth = pixelSize, RasterizePixelHeight = pixelSize };
        return await svg.SetSourceAsync(stream) == SvgImageSourceLoadStatus.Success ? svg : null;
    }

    internal static async Task<BitmapImage> DecodeBitmapAsync(IRandomAccessStream stream, int pixelSize)
    {
        var bitmap = new BitmapImage { DecodePixelWidth = pixelSize };
        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }
}
