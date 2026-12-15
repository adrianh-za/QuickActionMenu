using System.ComponentModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using QuickActionMenu.Core.Activation;
using QuickActionMenu.Windows;
using WinRT.Interop;

namespace QuickActionMenu.App.Views;

public sealed partial class PopupWindow
{
    private GlobalTriggerListener? _trigger;
    private ActivationTrigger? _registeredTrigger;
    private TimeSpan _registeredInterval;
    private string? _triggerError;
    private DispatcherQueueTimer? _triggerRetry;
    private bool _triggerPaused;

    /// <summary>How often a trigger that could not be registered, for example while another app held it, is tried again.</summary>
    private static readonly TimeSpan TriggerRetryInterval = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Registers the configured global trigger, replacing any previous one. Without a configuration, because it failed to
    /// load, the default trigger keeps the launcher reachable.
    /// </summary>
    /// <param name="force">Register again even when the trigger is unchanged: a retry, or replacing a hook Windows removed.</param>
    private void ApplyTriggerSetting(bool force = false)
    {
        var wanted = _configuration is null ? ActivationTrigger.Default : _configuration.Trigger;
        var interval = _configuration?.DoubleTapInterval ?? DoubleTapDetector.DefaultInterval;
        if (!force && wanted == _registeredTrigger && (interval == _registeredInterval || wanted?.Kind != TriggerKind.DoubleTap)
            && (_trigger is not null || _triggerError is not null || wanted is null))
        {
            return;
        }

        _triggerRetry?.Stop();
        _trigger?.Dispose();
        _trigger = null;
        _registeredTrigger = wanted;
        _registeredInterval = interval;
        _triggerError = null;
        if (wanted is null)
        {
            UpdateTriggerHint();
            return;
        }

        try
        {
            _trigger = GlobalTriggerListener.Start(wanted, () => DispatcherQueue.TryEnqueue(Summon), interval, _time);
            _trigger.IsPaused = _triggerPaused;
        }
        catch (Win32Exception)
        {
            _triggerError = $"The global shortcut {wanted} could not be registered. Another app may be using it; choose another in Settings.";
            ScheduleTriggerRetry();
        }

        UpdateTriggerHint();
        UpdateStatus();
    }

    /// <summary>Tries the trigger again later: the app holding it at sign-in may have released it since.</summary>
    private void ScheduleTriggerRetry()
    {
        if (_closed)
        {
            return;
        }

        if (_triggerRetry is null)
        {
            _triggerRetry = DispatcherQueue.CreateTimer();
            _triggerRetry.Interval = TriggerRetryInterval;
            _triggerRetry.IsRepeating = false;
            _triggerRetry.Tick += (_, _) =>
            {
                if (!_closed && _triggerError is not null)
                {
                    ApplyTriggerSetting(force: true);
                }
            };
        }

        _triggerRetry.Start();
    }

    /// <summary>
    /// Windows silently removes a low-level keyboard hook that once failed to answer in time, which leaves a double-tap or
    /// Win shortcut dead without any notice. Opening the launcher from the notification area is the likely sign of that, so
    /// a hook-based trigger is installed afresh then.
    /// </summary>
    private void RenewHookTrigger()
    {
        if (_trigger is not null && _registeredTrigger?.UsesKeyboardHook == true && _modal is null)
        {
            ApplyTriggerSetting(force: true);
        }
    }

    /// <summary>Shows the working global shortcut in the footer.</summary>
    private void UpdateTriggerHint()
    {
        TriggerKeys.Text = _trigger is not null ? _registeredTrigger?.ToString() ?? string.Empty : string.Empty;
        TriggerHint.Visibility = TriggerKeys.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void PauseTrigger(bool paused)
    {
        _triggerPaused = paused;
        if (_trigger is not null)
        {
            _trigger.IsPaused = paused;
        }
    }

    /// <summary>Brings the launcher, or its open modal window, to the front: global trigger or a second app launch.</summary>
    internal void Summon()
    {
        if (_closed)
        {
            return;
        }

        if (_modal is { } modal)
        {
            // The launcher is disabled while a modal window is open, so surface that window instead.
            modal.Activate();
            NativeWindow.BringToFront(WindowNative.GetWindowHandle(modal));
            return;
        }

        ShowLauncher();
        if (!_editing)
        {
            FocusFilterOrGrid();
        }
    }

    private void DisposeTrigger()
    {
        _triggerRetry?.Stop();
        _trigger?.Dispose();
        _trigger = null;
    }
}
