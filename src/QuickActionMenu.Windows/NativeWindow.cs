using System.Runtime.InteropServices;

namespace QuickActionMenu.Windows;

/// <summary>Win32 window helpers that WinUI's <c>AppWindow</c> does not cover.</summary>
public static class NativeWindow
{
    private const int OwnerIndex = -8; // GWLP_HWNDPARENT
    private const int StyleIndex = -16; // GWL_STYLE
    private const int ExtendedStyleIndex = -20; // GWL_EXSTYLE
    private const long TopmostStyle = 0x00000008; // WS_EX_TOPMOST
    private const long FrameStyles = 0x00C00000 | 0x00040000; // WS_CAPTION (WS_BORDER | WS_DLGFRAME), WS_THICKFRAME
    private const uint FrameChanged = 0x0020 | 0x0001 | 0x0002 | 0x0004 | 0x0010; // SWP_FRAMECHANGED, NOSIZE, NOMOVE, NOZORDER, NOACTIVATE
    private const int Restore = 9; // SW_RESTORE
    private const uint CornerPreference = 33; // DWMWA_WINDOW_CORNER_PREFERENCE
    private const int RoundCorners = 2; // DWMWCP_ROUND
    private const uint BorderColor = 34; // DWMWA_BORDER_COLOR
    private const uint Cloak = 13; // DWMWA_CLOAK
    private const int NoColor = unchecked((int)0xFFFFFFFE); // DWMWA_COLOR_NONE

    /// <summary>Loads an icon from the executable. The caller owns the returned handle.</summary>
    public static nint LoadApplicationIcon(bool small)
    {
        const int applicationIconResource = 32512; // The .NET app host's ApplicationIcon resource group.
        const uint imageIcon = 1; // IMAGE_ICON
        var width = GetSystemMetrics(small ? 49 : 11); // SM_CXSMICON or SM_CXICON
        var height = GetSystemMetrics(small ? 50 : 12); // SM_CYSMICON or SM_CYICON
        return LoadImage(GetModuleHandle(null), applicationIconResource, imageIcon, width, height, 0);
    }

    /// <summary>Releases an icon loaded by <see cref="LoadApplicationIcon"/>.</summary>
    public static void ReleaseApplicationIcon(nint icon) => _ = DestroyIcon(icon);

    /// <summary>
    /// Restores a minimised window and makes it the foreground window. When Windows' foreground lock refuses a
    /// background process, input is briefly attached to the current foreground thread, which is allowed.
    /// </summary>
    public static void BringToFront(nint window)
    {
        if (IsIconic(window))
        {
            _ = ShowWindow(window, Restore);
        }

        if (SetForegroundWindow(window))
        {
            return;
        }

        var foregroundThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        var currentThread = GetCurrentThreadId();
        if (foregroundThread == 0 || foregroundThread == currentThread || !AttachThreadInput(currentThread, foregroundThread, true))
        {
            return;
        }

        try
        {
            _ = BringWindowToTop(window);
            _ = SetForegroundWindow(window);
        }
        finally
        {
            _ = AttachThreadInput(currentThread, foregroundThread, false);
        }
    }

    /// <summary>
    /// Lets another process take the foreground, so a second launch can hand focus to the running instance.
    /// </summary>
    public static void AllowAnyProcessToTakeForeground() => _ = AllowSetForegroundWindow(-1); // ASFW_ANY

    /// <summary>Pixels per device-independent pixel for the window's display.</summary>
    public static double GetScale(nint window) => GetDpiForWindow(window) is var dpi and > 0 ? dpi / 96.0 : 1;

    /// <summary>Makes <paramref name="window"/> an owned window that stays above its owner.</summary>
    public static void SetOwner(nint window, nint owner) => _ = SetWindowLongPtr(window, OwnerIndex, owner);

    /// <summary>Enables or disables mouse and keyboard input to a window, as a modal dialog does to its owner.</summary>
    public static void SetEnabled(nint window, bool enabled) => _ = EnableWindow(window, enabled);

    /// <summary>Whether the window still exists and is shown; false once it is hidden, closing or destroyed.</summary>
    public static bool IsShown(nint window) => IsWindowVisible(window);

    /// <summary>
    /// Cloaks or uncloaks a window. A cloaked window is laid out, rendered and can be activated, but the desktop window
    /// manager does not display it, so content can be updated before the user sees it.
    /// </summary>
    public static void SetCloaked(nint window, bool cloaked)
    {
        var value = cloaked ? 1 : 0;
        _ = DwmSetWindowAttribute(window, Cloak, ref value, sizeof(int));
    }

    /// <summary>Updates the window's topmost state without activating, resizing or moving it.</summary>
    public static void EnsureTopmost(nint window, bool topmost)
    {
        var isTopmost = ((long)GetWindowLongPtr(window, ExtendedStyleIndex) & TopmostStyle) != 0;
        if (isTopmost != topmost)
        {
            var insertAfter = topmost ? -1 : -2; // HWND_TOPMOST or HWND_NOTOPMOST.
            const uint flags = 0x0001 | 0x0002 | 0x0010; // SWP_NOSIZE, NOMOVE, NOACTIVATE.
            _ = SetWindowPos(window, insertAfter, 0, 0, 0, 0, flags);
        }
    }

    /// <summary>
    /// Removes the classic window frame that a borderless WinUI window keeps (its <c>WS_DLGFRAME</c> draws a three-pixel
    /// light bevel around the content), and asks Windows 11 to round the corners without drawing its one-pixel border.
    /// The DWM attributes are ignored on earlier versions.
    /// </summary>
    public static void UseRoundedBorderlessFrame(nint window)
    {
        var style = (long)GetWindowLongPtr(window, StyleIndex);
        if ((style & FrameStyles) != 0)
        {
            _ = SetWindowLongPtr(window, StyleIndex, (nint)(style & ~FrameStyles));
            _ = SetWindowPos(window, 0, 0, 0, 0, 0, FrameChanged);
        }

        var preference = RoundCorners;
        _ = DwmSetWindowAttribute(window, CornerPreference, ref preference, sizeof(int));
        var color = NoColor;
        _ = DwmSetWindowAttribute(window, BorderColor, ref color, sizeof(int));
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint window);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BringWindowToTop(nint window);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? moduleName);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll", EntryPoint = "LoadImageW", ExactSpelling = true)]
    private static extern nint LoadImage(nint module, nint resource, uint type, int width, int height, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(nint icon);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachThreadInput(uint attach, uint attachTo, [MarshalAs(UnmanagedType.Bool)] bool doAttach);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", ExactSpelling = true)]
    private static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", ExactSpelling = true)]
    private static extern nint SetWindowLongPtr(nint window, int index, nint value);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnableWindow(nint window, [MarshalAs(UnmanagedType.Bool)] bool enable);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetDpiForWindow(nint window);

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(nint window, uint attribute, ref int value, uint size);
}
