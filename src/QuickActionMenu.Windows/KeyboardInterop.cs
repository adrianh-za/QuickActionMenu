using System.Runtime.InteropServices;
using QuickActionMenu.Core.Activation;

namespace QuickActionMenu.Windows;

/// <summary>Low-level keyboard hook, message loop and input injection calls shared by the trigger listener and capture.</summary>
internal static class KeyboardInterop
{
    public const int KeyboardLowLevelHook = 13; // WH_KEYBOARD_LL
    public const uint QuitMessage = 0x0012; // WM_QUIT
    public const uint TimerMessage = 0x0113; // WM_TIMER
    public const uint InjectedFlag = 0x10; // LLKHF_INJECTED

    /// <summary>An unassigned virtual key. Pressing it while Win is down stops the Start menu opening on release.</summary>
    private const ushort MenuMaskKey = 0xE8;
    private const uint KeyUpFlag = 0x0002; // KEYEVENTF_KEYUP
    private const uint ExtendedKeyFlag = 0x0001; // KEYEVENTF_EXTENDEDKEY
    private const uint KeyboardInputType = 1; // INPUT_KEYBOARD

    /// <summary>Reads a hook event: the virtual key, whether it is a press or release, and whether software injected it.</summary>
    public static (int Key, bool IsDown, bool IsUp, bool Injected) ReadEvent(nint message, nint data)
    {
        var key = Marshal.PtrToStructure<KeyboardHookData>(data);
        var kind = (uint)message;
        return ((int)key.VirtualKey,
            kind is 0x0100 or 0x0104, // WM_KEYDOWN, WM_SYSKEYDOWN
            kind is 0x0101 or 0x0105, // WM_KEYUP, WM_SYSKEYUP
            (key.Flags & InjectedFlag) != 0);
    }

    /// <summary>
    /// The modifiers held now. Inside a low-level hook this is the state before the current event, which is what a
    /// chord check needs, and it cannot drift when a release is missed (for example across Win+L).
    /// </summary>
    public static TriggerModifiers HeldModifiers()
    {
        static bool Down(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

        var held = TriggerModifiers.None;
        if (Down(VirtualKeys.Control))
        {
            held |= TriggerModifiers.Control;
        }

        if (Down(VirtualKeys.Alt))
        {
            held |= TriggerModifiers.Alt;
        }

        if (Down(VirtualKeys.Shift))
        {
            held |= TriggerModifiers.Shift;
        }

        if (Down(VirtualKeys.LeftWindows) || Down(VirtualKeys.RightWindows))
        {
            held |= TriggerModifiers.Windows;
        }

        return held;
    }

    /// <summary>Presses and releases the mask key so that releasing Win does not open the Start menu.</summary>
    public static bool MaskWindowsKey() => Send([Key(MenuMaskKey, up: false), Key(MenuMaskKey, up: true)]);

    /// <summary>
    /// Masks, then releases the given Win key: replaces a swallowed Win release without opening Start. Returns whether every
    /// event was injected. Windows can refuse injection, for example while an elevated window is in front (UIPI); the
    /// caller must then let the real release through, or Win would stay down.
    /// </summary>
    public static bool ReleaseWindowsKeyMasked(int windowsKey) =>
        Send([Key(MenuMaskKey, up: false), Key(MenuMaskKey, up: true), Key((ushort)windowsKey, up: true, extended: true)]);

    /// <summary>Taps the left Win key, which opens the Start menu.</summary>
    public static bool TapWindowsKey() =>
        Send([Key(VirtualKeys.LeftWindows, up: false, extended: true), Key(VirtualKeys.LeftWindows, up: true, extended: true)]);

    private static Input Key(ushort key, bool up, bool extended = false) => new()
    {
        Type = KeyboardInputType,
        Data = new InputData
        {
            Keyboard = new KeyboardInput
            {
                VirtualKey = key,
                Flags = (up ? KeyUpFlag : 0) | (extended ? ExtendedKeyFlag : 0),
            },
        },
    };

    /// <summary>Injects the events and returns whether all of them were inserted into the input stream.</summary>
    private static bool Send(Input[] inputs) => SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) == inputs.Length;

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardHookData
    {
        public uint VirtualKey;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputData Data;
    }

    /// <summary>The INPUT union; the mouse member is only there to give the union its native size.</summary>
    [StructLayout(LayoutKind.Explicit)]
    private struct InputData
    {
        [FieldOffset(0)]
        public KeyboardInput Keyboard;

        [FieldOffset(0)]
        public MouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X;
        public int Y;
        public uint Data;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct NativeMessage
    {
        public nint Window;
        public uint Message;
        public nuint WParam;
        public nint LParam;
        public uint Time;
        public int X;
        public int Y;
        public uint Private;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    public delegate nint HookProcedure(int code, nint message, nint data);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnregisterHotKey(nint window, int id);

    [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", ExactSpelling = true, SetLastError = true)]
    public static extern nint SetWindowsHookEx(int hook, HookProcedure procedure, nint module, uint threadId);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnhookWindowsHookEx(nint hook);

    [DllImport("user32.dll", ExactSpelling = true)]
    public static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    public static extern nint GetModuleHandle(string? name);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    public static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", EntryPoint = "GetMessageW", ExactSpelling = true)]
    public static extern int GetMessage(out NativeMessage message, nint window, uint min, uint max);

    [DllImport("user32.dll", EntryPoint = "PeekMessageW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PeekMessage(out NativeMessage message, nint window, uint min, uint max, uint remove);

    [DllImport("user32.dll", EntryPoint = "PostThreadMessageW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PostThreadMessage(uint threadId, uint message, nuint wParam, nint lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    public static extern nuint SetTimer(nint window, nuint id, uint milliseconds, nint callback);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool KillTimer(nint window, nuint id);
}
