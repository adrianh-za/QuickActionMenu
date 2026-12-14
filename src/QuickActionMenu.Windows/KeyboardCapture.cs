using System.ComponentModel;
using System.Runtime.InteropServices;
using static QuickActionMenu.Windows.KeyboardInterop;

namespace QuickActionMenu.Windows;

/// <summary>
/// Captures the keyboard while a trigger is being recorded, so shortcuts that Windows would otherwise act on, such as a
/// Win tap opening Start or Win+P, reach the recorder instead. Every key pressed while capturing is swallowed together
/// with its release; releases of keys that were already down when capture started pass through. Keep it short-lived:
/// dispose it as soon as recording stops. Ctrl+Alt+Del and Win+L cannot be captured.
/// </summary>
public sealed class KeyboardCapture : IDisposable
{
    private readonly Action<int, bool> _key;
    private readonly HookProcedure _hookProcedure;
    private readonly HashSet<int> _swallowed = [];
    private readonly Thread _thread;
    private readonly TaskCompletionSource<int> _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private uint _threadId;
    private bool _disposed;

    private KeyboardCapture(Action<int, bool> key)
    {
        _key = key;
        _hookProcedure = OnKeyboard;
        _thread = new Thread(Run) { IsBackground = true, Name = "QAM keyboard capture" };
    }

    /// <summary>
    /// Starts capturing. <paramref name="key"/> receives each virtual key and whether it was pressed, once per press
    /// (auto-repeat is dropped), on the capture thread; marshal to the UI thread before touching controls.
    /// </summary>
    /// <exception cref="Win32Exception">The keyboard hook could not be installed.</exception>
    public static KeyboardCapture Start(Action<int, bool> key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var capture = new KeyboardCapture(key);
        capture._thread.Start();
        var error = capture._started.Task.GetAwaiter().GetResult();
        if (error != 0)
        {
            capture._thread.Join();
            throw new Win32Exception(error);
        }

        return capture;
    }

    private void Run()
    {
        _threadId = GetCurrentThreadId();
        _ = PeekMessage(out _, 0, 0, 0, 0);
        var hook = SetWindowsHookEx(KeyboardLowLevelHook, _hookProcedure, GetModuleHandle(null), 0);
        if (hook == 0)
        {
            _started.SetResult(Math.Max(1, Marshal.GetLastPInvokeError()));
            return;
        }

        _started.SetResult(0);
        try
        {
            while (GetMessage(out _, 0, 0, 0) > 0)
            {
            }
        }
        finally
        {
            _ = UnhookWindowsHookEx(hook);
        }
    }

    private nint OnKeyboard(int code, nint message, nint data)
    {
        if (code < 0)
        {
            return CallNextHookEx(0, code, message, data);
        }

        var (key, isDown, isUp, injected) = ReadEvent(message, data);
        if (injected)
        {
            return CallNextHookEx(0, code, message, data);
        }

        if (isDown)
        {
            if (_swallowed.Add(key))
            {
                _key(key, true);
            }

            return 1;
        }

        if (isUp && _swallowed.Remove(key))
        {
            _key(key, false);
            return 1;
        }

        return CallNextHookEx(0, code, message, data);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _ = PostThreadMessage(_threadId, QuitMessage, 0, 0);
        _thread.Join();
    }
}
