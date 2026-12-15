using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace QuickActionMenu.Windows;

[SupportedOSPlatform("windows")]
public static class ShellIcon
{
    private const int IconOnly = 0x04;

    // Two threads, so one slow icon (for example on a sleeping network drive) does not hold up all the others.
    private static readonly StaWorker Worker = new(2, "QAM shell icons");

    /// <summary>
    /// Gets the shell icon as top-down, premultiplied BGRA pixels, read on a single-threaded apartment worker thread as
    /// shell icon handlers expect.
    /// </summary>
    public static Task<(int Width, int Height, byte[] Pixels)?> ReadAsync(string path, int pixelSize) =>
        Worker.RunAsync(() => Read(path, pixelSize));

    /// <summary>Gets the shell icon as top-down, premultiplied BGRA pixels. Call from a single-threaded apartment worker thread.</summary>
    public static (int Width, int Height, byte[] Pixels)? Read(string path, int pixelSize)
    {
        var interfaceId = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName(path, 0, in interfaceId, out var factory) < 0)
        {
            return null;
        }

        try
        {
            if (factory.GetImage(new NativeSize(pixelSize, pixelSize), IconOnly, out var bitmap) < 0)
            {
                return null;
            }

            try
            {
                return ReadPixels(bitmap);
            }
            finally
            {
                DeleteObject(bitmap);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
    }

    private static (int Width, int Height, byte[] Pixels)? ReadPixels(nint bitmap)
    {
        if (GetObject(bitmap, Marshal.SizeOf<NativeBitmap>(), out var bounds) == 0 || bounds.Width <= 0 || bounds.Height <= 0)
        {
            return null;
        }

        var info = new BitmapInfoHeader
        {
            Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
            Width = bounds.Width,
            Height = -bounds.Height,
            Planes = 1,
            BitCount = 32,
        };
        var pixels = new byte[checked(bounds.Width * bounds.Height * 4)];
        var dc = CreateCompatibleDC(0);
        if (dc == 0)
        {
            return null;
        }

        try
        {
            return GetDIBits(dc, bitmap, 0, (uint)bounds.Height, pixels, ref info, 0) == bounds.Height
                ? (bounds.Width, bounds.Height, pixels)
                : null;
        }
        finally
        {
            DeleteDC(dc);
        }
    }

    [ComImport]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(NativeSize size, int flags, out nint bitmap);
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct NativeSize(int width, int height)
    {
        public readonly int Width = width;
        public readonly int Height = height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeBitmap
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

    [DllImport("shell32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string path, nint bindContext, in Guid interfaceId,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);

    [DllImport("gdi32.dll", EntryPoint = "GetObjectW", ExactSpelling = true)]
    private static extern int GetObject(nint bitmap, int bytes, out NativeBitmap info);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern int GetDIBits(nint dc, nint bitmap, uint start, uint lines, [Out] byte[] pixels,
        ref BitmapInfoHeader header, uint usage);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern nint CreateCompatibleDC(nint dc);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(nint dc);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(nint bitmap);
}