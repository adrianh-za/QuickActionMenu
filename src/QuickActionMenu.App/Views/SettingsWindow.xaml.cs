using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using QuickActionMenu.Core.Activation;
using QuickActionMenu.Core.Projection;
using QuickActionMenu.Core.Sorting;
using QuickActionMenu.Infrastructure;
using QuickActionMenu.Windows;
using Windows.System;

namespace QuickActionMenu.App.Views;

public sealed partial class SettingsWindow : Window
{
    private readonly string _directory;
    private readonly PopupConfiguration _configuration;
    private readonly TriggerRecorder _recorder = new(TimeProvider.System);
    private ActivationTrigger? _trigger;
    private KeyboardCapture? _capture;
    private bool _recording;
    private bool _closed;
    private bool _saving;

    internal SettingsWindow(string directory, PopupConfiguration configuration, Window parent)
    {
        InitializeComponent();
        _directory = directory;
        _configuration = configuration;
        OwnedWindow.Configure(this, parent, Root, 560, 700, resizable: false);

        int[] iconSizes = [16, 24, 32, 48, 64];
        foreach (var size in iconSizes.Append(configuration.IconSizeDip).Distinct().Order())
        {
            var choice = new ComboBoxItem { Content = size.ToString(CultureInfo.CurrentCulture) + " px", Tag = size };
            IconSize.Items.Add(choice);
            if (size == configuration.IconSizeDip)
            {
                IconSize.SelectedItem = choice;
            }
        }

        SortOrder.SelectedIndex = (int)configuration.Options.Sort.Mode;
        NameSource.SelectedIndex = (int)configuration.Options.Sort.NameSource;
        FilterVisibilityChoice.SelectedIndex = (int)configuration.Options.FilterVisibility;
        Fuzzy.IsChecked = configuration.Options.FuzzyEnabled;
        ThemeChoice.SelectedIndex = (int)configuration.Theme;
        _trigger = configuration.Trigger;
        ShowTrigger();
        TriggerBox.GotFocus += (_, _) => SetRecording(true);
        TriggerBox.LostFocus += (_, _) => SetRecording(false);
        TriggerBox.PreviewKeyDown += (_, args) => OnTriggerBoxKey(args, isDown: true);
        TriggerBox.PreviewKeyUp += (_, args) => OnTriggerBoxKey(args, isDown: false);

        Activated += (_, args) =>
        {
            // The capture swallows keys system-wide, so it only runs while this window is in front.
            var active = args.WindowActivationState != WindowActivationState.Deactivated;
            SetRecording(active && Root.XamlRoot is { } xamlRoot && ReferenceEquals(
                Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(xamlRoot), TriggerBox));
        };
        Closed += (_, _) =>
        {
            _closed = true;
            SetRecording(false);
        };
        AppWindow.Closing += (_, args) => args.Cancel = _saving;
        Root.PreviewKeyDown += (_, args) =>
        {
            if (args.Key == VirtualKey.Escape && !_saving && !_recording)
            {
                args.Handled = true;
                Close();
            }
        };
    }

    internal event Action<PopupConfiguration>? Saved;

    /// <summary>Raised when trigger recording starts or stops, so the live global trigger can be paused.</summary>
    internal event Action<bool>? RecordingChanged;

    internal void Show() => OwnedWindow.Show(this);

    private void SetRecording(bool recording)
    {
        if (_recording == recording)
        {
            return;
        }

        _recording = recording;
        _recorder.Reset();
        TriggerBox.Text = recording ? "Press a shortcut…" : _trigger?.ToString() ?? string.Empty;
        RecordingChanged?.Invoke(recording);
        _capture?.Dispose();
        _capture = null;
        if (recording)
        {
            try
            {
                // Capture below the shell, so Win taps and Win shortcuts are recorded instead of acted on.
                _capture = KeyboardCapture.Start((key, isDown) => DispatcherQueue.TryEnqueue(() => RecordKey(key, isDown)));
            }
            catch (Win32Exception)
            {
                // Fall back to the window's own key events; Win shortcuts then cannot be recorded.
            }
        }
    }

    private void OnTriggerBoxKey(Microsoft.UI.Xaml.Input.KeyRoutedEventArgs args, bool isDown)
    {
        if (!_recording)
        {
            return;
        }

        args.Handled = true;
        if (_capture is null && !(isDown && args.KeyStatus.WasKeyDown))
        {
            RecordKey((int)args.Key, isDown);
        }
    }

    private void RecordKey(int key, bool isDown)
    {
        if (!_recording || _closed)
        {
            return;
        }

        if (isDown && key == (int)VirtualKey.Escape)
        {
            ClearTrigger.Focus(FocusState.Keyboard);
            return;
        }

        if (_recorder.Process(key, isDown) is { } trigger)
        {
            _trigger = trigger;
            ClearTrigger.Focus(FocusState.Keyboard);
        }
    }

    private void ShowTrigger() => TriggerBox.Text = _trigger?.ToString() ?? string.Empty;

    private void OnClearTrigger(object sender, RoutedEventArgs args)
    {
        _trigger = null;
        ShowTrigger();
    }

    private void OnDefaultTrigger(object sender, RoutedEventArgs args)
    {
        _trigger = ActivationTrigger.Default;
        ShowTrigger();
    }

    private void OnCancel(object sender, RoutedEventArgs args) => Close();

    private async void OnSave(object sender, RoutedEventArgs args)
    {
        if (_saving)
        {
            return;
        }

        var options = new PopupOptions(
            new SortOptions((SortMode)SortOrder.SelectedIndex, (SortNameSource)NameSource.SelectedIndex),
            (FilterVisibility)FilterVisibilityChoice.SelectedIndex,
            Fuzzy.IsChecked == true);
        var draft = _configuration with
        {
            Options = options,
            IconSizeDip = (int)((ComboBoxItem)IconSize.SelectedItem).Tag,
            Theme = (ThemePreference)ThemeChoice.SelectedIndex,
            Trigger = _trigger,
        };

        SetSaving(true);
        Status.Text = string.Empty;
        string revision;
        try
        {
            revision = await Task.Run(() => ConfigurationDocuments.SaveSettingsAsync(_directory, draft, CancellationToken.None));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException
            or InvalidDataException)
        {
            if (!_closed)
            {
                Status.Text = exception is InvalidDataException
                    ? exception.Message
                    : "Could not save settings.json. Check that the file is writable and try again.";
                SetSaving(false);
            }

            return;
        }

        Saved?.Invoke(draft with { SettingsRevision = revision });
        if (!_closed)
        {
            Close();
        }
    }

    private void SetSaving(bool saving)
    {
        _saving = saving;
        Fields.IsEnabled = !saving;
        SaveButton.IsEnabled = !saving;
        CancelButton.IsEnabled = !saving;
    }
}
