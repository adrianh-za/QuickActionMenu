using System.Runtime.InteropServices;

namespace QuickActionMenu.Windows;

/// <summary>
/// Limits how far the user can resize a window, in device-independent pixels scaled by the window's current DPI. Handles
/// <c>WM_GETMINMAXINFO</c> directly, because the units of the Windows App SDK presenter limits are not documented.
/// </summary>
public sealed class WindowSizeLimits : IDisposable
{
    private const uint GetMinMaxInfo = 0x0024; // WM_GETMINMAXINFO
    private const uint Destroy = 0x0002; // WM_DESTROY

    private readonly nint _window;
    private readonly SubclassProcedure _procedure;
    private readonly (int MinWidth, int MinHeight, int MaxWidth, int MaxHeight) _limitsDip;
    private bool _attached;

    private WindowSizeLimits(nint window, int minWidthDip, int minHeightDip, int maxWidthDip, int maxHeightDip)
    {
        _window = window;
        _limitsDip = (minWidthDip, minHeightDip, maxWidthDip, maxHeightDip);
        _procedure = ProcessMessage;
        _attached = SetWindowSubclass(window, _procedure, 1, 0);
    }

    /// <summary>Applies the limits until the window is destroyed or the returned object is disposed.</summary>
    public static WindowSizeLimits Attach(nint window, int minWidthDip, int minHeightDip, int maxWidthDip, int maxHeightDip) =>
        new(window, minWidthDip, minHeightDip, maxWidthDip, maxHeightDip);

    private nint ProcessMessage(nint window, uint message, nuint wParam, nint lParam, nuint subclassId, nuint data)
    {
        if (message == GetMinMaxInfo && lParam != 0)
        {
            var result = DefSubclassProc(window, message, wParam, lParam);
            var scale = GetDpiForWindow(window) is var dpi and > 0 ? dpi / 96.0 : 1;
            var info = Marshal.PtrToStructure<MinMaxInfo>(lParam);
            info.MinTrackWidth = (int)Math.Round(_limitsDip.MinWidth * scale);
            info.MinTrackHeight = (int)Math.Round(_limitsDip.MinHeight * scale);
            info.MaxTrackWidth = Math.Min(info.MaxTrackWidth, (int)Math.Round(_limitsDip.MaxWidth * scale));
            info.MaxTrackHeight = Math.Min(info.MaxTrackHeight, (int)Math.Round(_limitsDip.MaxHeight * scale));
            Marshal.StructureToPtr(info, lParam, fDeleteOld: false);
            return result;
        }

        if (message == Destroy)
        {
            Dispose();
        }

        return DefSubclassProc(window, message, wParam, lParam);
    }

    public void Dispose()
    {
        if (_attached)
        {
            _attached = false;
            _ = RemoveWindowSubclass(_window, _procedure, 1);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public int ReservedX;
        public int ReservedY;
        public int MaxSizeWidth;
        public int MaxSizeHeight;
        public int MaxPositionX;
        public int MaxPositionY;
        public int MinTrackWidth;
        public int MinTrackHeight;
        public int MaxTrackWidth;
        public int MaxTrackHeight;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint SubclassProcedure(nint window, uint message, nuint wParam, nint lParam, nuint subclassId, nuint data);

    [DllImport("comctl32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint window, SubclassProcedure procedure, nuint id, nuint data);

    [DllImport("comctl32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint window, SubclassProcedure procedure, nuint id);

    [DllImport("comctl32.dll", ExactSpelling = true)]
    private static extern nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetDpiForWindow(nint window);
}
