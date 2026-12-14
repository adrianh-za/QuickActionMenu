using System.ComponentModel;
using Microsoft.UI.Xaml;
using QuickActionMenu.Core.Activation;
using QuickActionMenu.Windows;
using WinRT.Interop;

namespace QuickActionMenu.App.Views;

public sealed partial class PopupWindow
{
    private GlobalTriggerListener? _trigger;
    private ActivationTrigger? _registeredTrigger;
    private string? _triggerError;

    /// <summary>Registers the configured global trigger, replacing any previous one.</summary>
    private void ApplyTriggerSetting()
    {
        var wanted = _configuration?.Trigger;
        if (wanted == _registeredTrigger && (_trigger is not null || _triggerError is not null || wanted is null))
        {
            return;
        }

        _trigger?.Dispose();
        _trigger = null;
        _registeredTrigger = wanted;
        _triggerError = null;
        if (wanted is null)
        {
            UpdateTriggerHint();
            return;
        }

        try
        {
            _trigger = GlobalTriggerListener.Start(wanted, () => DispatcherQueue.TryEnqueue(Summon));
        }
        catch (Win32Exception)
        {
            _triggerError = $"The global shortcut {wanted} could not be registered. Another app may be using it; choose another in Settings.";
        }

        UpdateTriggerHint();
        UpdateStatus();
    }

    /// <summary>Shows the working global shortcut in the footer.</summary>
    private void UpdateTriggerHint()
    {
        TriggerKeys.Text = _trigger is not null ? _registeredTrigger?.ToString() ?? string.Empty : string.Empty;
        TriggerHint.Visibility = TriggerKeys.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void PauseTrigger(bool paused)
    {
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
        _trigger?.Dispose();
        _trigger = null;
    }
}
