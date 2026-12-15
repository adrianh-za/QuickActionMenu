using System.Runtime.InteropServices;

namespace QuickActionMenu.Windows;

/// <summary>A notification-area menu command; <see cref="IsDefault"/> is shown in bold as the double-click action.</summary>
public sealed record TrayMenuItem(string Text, Action Invoke, bool IsEnabled = true, bool IsDefault = false);

/// <summary>Owns the notification icon and its hidden top-level message window on the UI thread.</summary>
public sealed class NotificationAreaIcon : IDisposable
{
    private const uint CallbackMessage = 0x8001; // WM_APP + 1
    private const uint AddIcon = 0;
    private const uint DeleteIcon = 2;
    private const uint SetIconFocus = 3;
    private const uint SetIconVersion = 4;
    private const uint DoubleClick = 0x0203; // WM_LBUTTONDBLCLK
    private const uint KeyboardSelect = 0x0401; // NIN_KEYSELECT
    private const uint ContextMenu = 0x007B; // WM_CONTEXTMENU

    private readonly SubclassProcedure _procedure;
    private readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private NotifyIconData _icon;
    private nint _window;
    private nint _applicationIcon;
    private bool _showingMenu;

    private NotificationAreaIcon(string title)
    {
        _procedure = ProcessMessage;
        // A top-level window receives Explorer's TaskbarCreated broadcast while the launcher is hidden.
        _window = CreateWindowEx(0, "STATIC", string.Empty, 0x80000000, 0, 0, 0, 0, 0, 0, 0, 0);
        _applicationIcon = NativeWindow.LoadApplicationIcon(small: true);
        _icon = new NotifyIconData
        {
            Size = (uint)Marshal.SizeOf<NotifyIconData>(),
            Window = _window,
            Flags = 0x87, // NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP
            CallbackMessage = CallbackMessage,
            Icon = _applicationIcon != 0 ? _applicationIcon : LoadIcon(0, 32512), // Shared system fallback
            Tip = title,
            Version = 4,
        };
    }

    public event Action? OpenRequested;
    public event Action<int, int>? MenuRequested;
    public event Action? IconUnavailable;

    public static NotificationAreaIcon? TryCreate(string title)
    {
        var tray = new NotificationAreaIcon(title);
        if (tray._window != 0 && SetWindowSubclass(tray._window, tray._procedure, 0, 0) && tray.RegisterIcon())
        {
            return tray;
        }

        tray.Dispose();
        return null;
    }

    private bool RegisterIcon() => ShellNotifyIcon(AddIcon, ref _icon) && ShellNotifyIcon(SetIconVersion, ref _icon);

    /// <summary>Shows the context menu at a screen point, drawn in the light or dark menu theme to match the app.</summary>
    public void ShowMenu(IReadOnlyList<TrayMenuItem?> items, int x, int y, bool dark)
    {
        if (_window == 0 || _showingMenu)
        {
            return;
        }

        var menu = CreatePopupMenu();
        if (menu == 0)
        {
            return;
        }

        uint command;
        _showingMenu = true;
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                const uint separator = 0x800;
                const uint grayed = 0x001;
                var flags = item is null ? separator : item.IsEnabled ? 0 : grayed;
                if (!AppendMenu(menu, flags, (nuint)(i + 1), item?.Text))
                {
                    return;
                }

                if (item is { IsDefault: true })
                {
                    _ = SetMenuDefaultItem(menu, (uint)i, 1);
                }
            }

            MenuTheme.Apply(dark);

            // The foreground owner and the follow-up WM_NULL allow the menu to dismiss on outside clicks.
            _ = SetForegroundWindow(_window);
            const uint menuFlags = 0x0100 | 0x0080 | 0x0002; // TPM_RETURNCMD | TPM_NONOTIFY | TPM_RIGHTBUTTON
            command = TrackPopupMenuEx(menu, menuFlags, x, y, _window, 0);
            _ = PostMessage(_window, 0, 0, 0);
        }
        finally
        {
            _showingMenu = false;
            _ = DestroyMenu(menu);
        }

        if (command > 0 && command <= items.Count && items[(int)command - 1] is { IsEnabled: true } chosen)
        {
            chosen.Invoke();
        }
        else if (_window != 0)
        {
            _ = ShellNotifyIcon(SetIconFocus, ref _icon);
        }
    }

    private nint ProcessMessage(nint window, uint message, nuint wParam, nint lParam, nuint subclassId, nuint data)
    {
        if (message == CallbackMessage)
        {
            switch ((uint)lParam & 0xffff)
            {
                case DoubleClick:
                case KeyboardSelect:
                    OpenRequested?.Invoke();
                    break;
                case ContextMenu:
                    var (x, y) = WindowPointer.GetScreenPosition()
                        ?? (unchecked((short)wParam), unchecked((short)(wParam >> 16)));
                    MenuRequested?.Invoke(x, y);
                    break;
            }

            return 0;
        }

        if (_taskbarCreated != 0 && message == _taskbarCreated && !RegisterIcon())
        {
            IconUnavailable?.Invoke();
        }

        return DefSubclassProc(window, message, wParam, lParam);
    }

    public void Dispose()
    {
        if (_window != 0)
        {
            _ = ShellNotifyIcon(DeleteIcon, ref _icon);
            _ = RemoveWindowSubclass(_window, _procedure, 0);
            _ = DestroyWindow(_window);
            _window = 0;
        }

        if (_applicationIcon != 0)
        {
            NativeWindow.ReleaseApplicationIcon(_applicationIcon);
            _applicationIcon = 0;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint Size;
        public nint Window;
        public uint Id;
        public uint Flags;
        public uint CallbackMessage;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tip;
        public uint State;
        public uint StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string InfoTitle;
        public uint InfoFlags;
        public Guid IconId;
        public nint BalloonIcon;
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

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellNotifyIcon(uint message, ref NotifyIconData data);

    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowEx(uint extendedStyle, string className, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(nint window);

    [DllImport("user32.dll", EntryPoint = "RegisterWindowMessageW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll", EntryPoint = "LoadIconW", ExactSpelling = true)]
    private static extern nint LoadIcon(nint instance, nint iconName);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint CreatePopupMenu();

    [DllImport("user32.dll", EntryPoint = "AppendMenuW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AppendMenu(nint menu, uint flags, nuint id, string? text);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, nint parameters);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyMenu(nint menu);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetMenuDefaultItem(nint menu, uint item, uint byPosition);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll", EntryPoint = "PostMessageW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(nint window, uint message, nuint wParam, nint lParam);
}
