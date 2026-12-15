using System.ComponentModel;
using System.Runtime.InteropServices;
using QuickActionMenu.Core.Activation;
using static QuickActionMenu.Windows.KeyboardInterop;

namespace QuickActionMenu.Windows;

/// <summary>
/// Listens for one global trigger on a dedicated message-pumping thread (spec §5.1). Chords without Win use
/// <c>RegisterHotKey</c>. Double taps and Win chords use a low-level keyboard hook: it passes all other input through,
/// swallows only the keys of a Win chord, and masks the Win release so the Start menu does not also open. For Win+Win
/// a single Win tap still opens Start, after the double-tap interval has passed without a second tap.
/// The activation callback runs on the listener thread; marshal to the UI thread before touching windows.
/// </summary>
public sealed class GlobalTriggerListener : IDisposable
{
    private const uint HotKeyMessage = 0x0312; // WM_HOTKEY
    private const uint NoRepeat = 0x4000; // MOD_NOREPEAT
    private const int HotKeyId = 1;

    private readonly ActivationTrigger _trigger;
    private readonly Action _activated;
    private readonly HookProcedure _hookProcedure;
    private readonly DoubleTapDetector? _taps;
    private readonly ChordDetector? _chord;
    private readonly Thread _thread;
    private readonly TaskCompletionSource<int> _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private uint _threadId;
    private volatile bool _paused;
    private bool _disposed;

    // Hook-thread state for Win+Win.
    private nuint _startMenuTimer;
    private bool _maskWindowsRelease;

    private GlobalTriggerListener(ActivationTrigger trigger, Action activated, TimeSpan? doubleTapInterval, TimeProvider timeProvider)
    {
        _trigger = trigger;
        _activated = activated;
        _hookProcedure = OnKeyboard;
        if (trigger.Kind == TriggerKind.DoubleTap)
        {
            _taps = new DoubleTapDetector(trigger.Key, timeProvider, doubleTapInterval);
        }
        else if (trigger.UsesKeyboardHook)
        {
            _chord = new ChordDetector(trigger);
        }

        _thread = new Thread(Run) { IsBackground = true, Name = "QAM global trigger" };
    }

    /// <summary>Ignore input while recording a new trigger or while an owned dialog handles keys.</summary>
    public bool IsPaused
    {
        get => _paused;
        set => _paused = value;
    }

    private bool IsWindowsTap => _taps?.Key == VirtualKeys.LeftWindows;

    /// <summary>
    /// Starts listening. Throws <see cref="Win32Exception"/> when the trigger cannot be registered, for example
    /// because another application already owns the key combination.
    /// </summary>
    /// <param name="trigger">The trigger to listen for.</param>
    /// <param name="activated">Called on the listener thread when the trigger fires.</param>
    /// <param name="doubleTapInterval">
    /// The double-tap interval; <see cref="DoubleTapDetector.DefaultInterval"/> when <see langword="null"/>.
    /// </param>
    /// <param name="timeProvider">Clock for double-tap timing; <see cref="TimeProvider.System"/> when <see langword="null"/>.</param>
    public static GlobalTriggerListener Start(ActivationTrigger trigger, Action activated, TimeSpan? doubleTapInterval = null,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(activated);
        if (!trigger.IsValid)
        {
            throw new ArgumentException("The trigger is not valid.", nameof(trigger));
        }

        var listener = new GlobalTriggerListener(trigger, activated, doubleTapInterval, timeProvider ?? TimeProvider.System);
        listener._thread.Start();
        var error = listener._started.Task.GetAwaiter().GetResult();
        if (error != 0)
        {
            listener._thread.Join();
            throw new Win32Exception(error);
        }

        return listener;
    }

    private void Run()
    {
        _threadId = GetCurrentThreadId();
        // Create the thread's message queue before reporting readiness so Dispose can post WM_QUIT.
        _ = PeekMessage(out _, 0, 0, 0, 0);
        nint hook = 0;
        var registered = false;
        if (_trigger.UsesKeyboardHook)
        {
            hook = SetWindowsHookEx(KeyboardLowLevelHook, _hookProcedure, GetModuleHandle(null), 0);
        }
        else
        {
            registered = RegisterHotKey(0, HotKeyId, (uint)_trigger.Modifiers | NoRepeat, (uint)_trigger.Key);
        }

        if (!registered && hook == 0)
        {
            _started.SetResult(Math.Max(1, Marshal.GetLastPInvokeError()));
            return;
        }

        _started.SetResult(0);
        try
        {
            while (GetMessage(out var message, 0, 0, 0) > 0)
            {
                if (message.Message == HotKeyMessage && !_paused)
                {
                    _activated();
                }
                else if (message.Message == TimerMessage && message.WParam == _startMenuTimer && _startMenuTimer != 0)
                {
                    // A single Win tap: no second tap came, so open Start as Windows would have.
                    CancelStartMenu();
                    _ = TapWindowsKey();
                }
            }
        }
        finally
        {
            CancelStartMenu();
            if (registered)
            {
                _ = UnregisterHotKey(0, HotKeyId);
            }

            if (hook != 0)
            {
                _ = UnhookWindowsHookEx(hook);
            }
        }
    }

    private nint OnKeyboard(int code, nint message, nint data)
    {
        if (code < 0)
        {
            return CallNextHookEx(0, code, message, data);
        }

        var (key, isDown, isUp, injected) = ReadEvent(message, data);
        if (injected || (!isDown && !isUp))
        {
            return CallNextHookEx(0, code, message, data);
        }

        if (_paused)
        {
            _taps?.Reset();
            _chord?.Reset();
            _maskWindowsRelease = false;
            return CallNextHookEx(0, code, message, data);
        }

        var suppress = _chord is not null ? OnChordKey(key, isDown) : OnTapKey(key, isDown);
        return suppress ? 1 : CallNextHookEx(0, code, message, data);
    }

    /// <summary>Returns whether to swallow the event.</summary>
    private bool OnChordKey(int key, bool isDown)
    {
        switch (_chord!.Process(key, isDown, HeldModifiers()))
        {
            case KeyDisposition.Activate:
                if (_trigger.Modifiers.HasFlag(TriggerModifiers.Windows))
                {
                    // Windows saw Win go down but not the swallowed key, so it would open Start on release. If injection is
                    // refused, Start opens on release instead; the release itself still passes, so Win cannot stick.
                    _ = MaskWindowsKey();
                }

                // Keep the hook fast: the handler only queues work for the UI thread.
                _activated();
                return true;
            case KeyDisposition.Suppress:
                return true;
            default:
                return false;
        }
    }

    /// <summary>Returns whether to swallow the event.</summary>
    private bool OnTapKey(int key, bool isDown)
    {
        var isWindowsKey = VirtualKeys.Normalise(key) == VirtualKeys.LeftWindows;
        if (_taps!.Process(key, isDown))
        {
            CancelStartMenu();
            _maskWindowsRelease = IsWindowsTap;
            _activated();
            return false;
        }

        if (!IsWindowsTap)
        {
            return false;
        }

        if (!isWindowsKey)
        {
            // Another key ends the gesture. A pending single tap is dropped rather than opening Start mid-typing.
            if (isDown)
            {
                CancelStartMenu();
                _maskWindowsRelease = false;
            }

            return false;
        }

        if (isDown)
        {
            return false;
        }

        // The real release is only swallowed once its masked replacement was injected. When Windows refuses injection,
        // for example while an elevated window is in front, the real release passes instead: Start may open, but Win
        // must never be left down, or later keys would act as Win shortcuts.
        if (_maskWindowsRelease)
        {
            // Release of the second tap: the launcher is opening, so do not toggle Start as well.
            _maskWindowsRelease = false;
            return ReleaseWindowsKeyMasked(key);
        }

        if (_taps.IsAwaitingSecondTap)
        {
            // Possibly the first of two taps: hold Start back until the interval shows whether a second tap follows.
            CancelStartMenu();
            if (!ReleaseWindowsKeyMasked(key))
            {
                return false;
            }

            _startMenuTimer = SetTimer(0, 0, (uint)Math.Ceiling(_taps.Interval.TotalMilliseconds), 0);
            return true;
        }

        return false;
    }

    private void CancelStartMenu()
    {
        if (_startMenuTimer != 0)
        {
            _ = KillTimer(0, _startMenuTimer);
            _startMenuTimer = 0;
        }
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
