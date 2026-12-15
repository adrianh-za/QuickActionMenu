using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using QuickActionMenu.Core.Activation;
using QuickActionMenu.Core.Placement;
using QuickActionMenu.Core.Projection;
using QuickActionMenu.Core.Sorting;
using QuickActionMenu.Infrastructure;
using QuickActionMenu.Windows;
using Windows.Storage.Pickers;
using Windows.System;
using WinRT.Interop;

namespace QuickActionMenu.App.Views;

public sealed partial class SettingsWindow : Window
{
    private readonly string _directory;
    private readonly string _localDirectory;
    private readonly TriggerRecorder _recorder;
    private readonly nint _window;
    private readonly Func<Task<PopupConfiguration?>> _reloadLatest;
    private bool _canSave;
    private PopupConfiguration _configuration;
    private string? _rejectionMessage;
    private ActivationTrigger? _trigger;
    private KeyboardCapture? _capture;
    private bool _recording;
    private bool _closed;
    private bool _saving;

    /// <param name="directory">The configuration folder.</param>
    /// <param name="localDirectory">The machine-local folder.</param>
    /// <param name="loaded">
    /// The loaded configuration; <see langword="null"/> when it failed to load. Settings then still opens, so the folder can
    /// be changed or an export imported, but cannot save settings over a document it could not read.
    /// </param>
    /// <param name="parent">The launcher, which owns this window.</param>
    /// <param name="timeProvider">Clock for recording double-tap shortcuts.</param>
    /// <param name="reloadLatest">Loads the latest configuration after a save found settings.json changed on disk.</param>
    internal SettingsWindow(string directory, string localDirectory, PopupConfiguration? loaded, Window parent, TimeProvider timeProvider,
        Func<Task<PopupConfiguration?>> reloadLatest)
    {
        InitializeComponent();
        var configuration = loaded ?? PopupConfiguration.Default;
        _directory = directory;
        _localDirectory = localDirectory;
        _configuration = configuration;
        _canSave = loaded is not null;
        _reloadLatest = reloadLatest;
        _window = WindowNative.GetWindowHandle(this);
        _recorder = new TriggerRecorder(timeProvider, configuration.DoubleTapInterval);
        OwnedWindow.Configure(this, parent, Root, new DialogSize(600, 720, MinimumWidth: 480, MinimumHeight: 480, MaximumWidth: 1000, MaximumHeight: 1400));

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
        ShowFooter.IsChecked = configuration.ShowFooter;
        MinimiseAfterLaunch.IsChecked = configuration.MinimiseAfterLaunch;
        ThemeChoice.SelectedIndex = (int)configuration.Theme;
        MonitorChoice.SelectedIndex = (int)configuration.Placement.Monitor;
        PositionChoice.SelectedIndex = (int)configuration.Placement.Position;
        AlwaysOnTop.IsChecked = configuration.AlwaysOnTop;
        StartWithWindows.IsChecked = configuration.StartWithWindows;
        FolderPath.Text = directory;
        DefaultFolder.IsEnabled = !ConfigurationLocation.IsSameDirectory(directory, localDirectory);
        DoubleTapInterval.Minimum = DoubleTapDetector.MinimumInterval.TotalMilliseconds;
        DoubleTapInterval.Maximum = DoubleTapDetector.MaximumInterval.TotalMilliseconds;
        DoubleTapInterval.Value = configuration.DoubleTapInterval.TotalMilliseconds;
        DoubleTapIntervalHint.Text = string.Create(CultureInfo.CurrentCulture,
            $"Longest gap between the two taps of a double-tap shortcut such as Alt Alt, and longest each tap may be held. "
            + $"{DoubleTapDetector.MinimumInterval.TotalMilliseconds:0} to {DoubleTapDetector.MaximumInterval.TotalMilliseconds:0} ms; "
            + $"default {DoubleTapDetector.DefaultInterval.TotalMilliseconds:0} ms.");
        _trigger = configuration.Trigger;
        ShowTrigger();
        SaveButton.IsEnabled = _canSave;
        if (!_canSave)
        {
            Status.Text = "Settings cannot be saved while the configuration has an error. Fix the file, choose another folder, "
                + "or import an export.";
        }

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

    /// <summary>Raised when the launcher should read every default icon again.</summary>
    internal event Action? IconsRefreshRequested;

    /// <summary>
    /// Raised after the configuration folder changed or an import replaced the files; carries the folder to load.
    /// Settings closes afterwards, discarding unsaved edits.
    /// </summary>
    internal event Action<string>? ConfigurationReplaced;

    internal void Show() => OwnedWindow.Show(this);

    private void OnTabChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        var app = ReferenceEquals(sender.SelectedItem, AppTab);
        GridPage.Visibility = app ? Visibility.Collapsed : Visibility.Visible;
        AppPage.Visibility = app ? Visibility.Visible : Visibility.Collapsed;
        Fields.ChangeView(null, 0, null, disableAnimation: true);
    }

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
            ClearRejection();
            ClearTrigger.Focus(FocusState.Keyboard);
        }
        else if (isDown && _recorder.Rejected is { } rejected)
        {
            _rejectionMessage = $"{rejected} cannot be used: it would stop working in other apps. Use Ctrl, Alt or Win with "
                + "another key, F13 to F24, or a double tap such as Alt Alt.";
            Status.Text = _rejectionMessage;
        }
    }

    private void ClearRejection()
    {
        if (_rejectionMessage is not null && string.Equals(Status.Text, _rejectionMessage, StringComparison.Ordinal))
        {
            Status.Text = string.Empty;
        }

        _rejectionMessage = null;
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

    private void OnRefreshIcons(object sender, RoutedEventArgs args)
    {
        IconsRefreshRequested?.Invoke();
        Status.Text = "Default icons are being read again.";
    }

    private async void OnOpenFolder(object sender, RoutedEventArgs args) => await OpenFolderAsync(_directory);

    private async void OnOpenBackups(object sender, RoutedEventArgs args)
    {
        var folder = ConfigurationBackups.GetFolder(_directory);
        if (!Directory.Exists(folder))
        {
            Status.Text = "No backups yet. One is made before the first change each day.";
            return;
        }

        await OpenFolderAsync(folder);
    }

    private async Task OpenFolderAsync(string folder)
    {
        if (!await Launcher.LaunchFolderPathAsync(folder))
        {
            Status.Text = "The folder could not be opened.";
        }
    }

    private async void OnChangeFolder(object sender, RoutedEventArgs args)
    {
        string? folder;
        try
        {
            var picker = new FolderPicker();
            picker.FileTypeFilter.Add("*");
            InitializeWithWindow.Initialize(picker, _window);
            folder = (await picker.PickSingleFolderAsync())?.Path;
        }
        catch (COMException)
        {
            Status.Text = "The folder picker could not be opened.";
            return;
        }

        if (!string.IsNullOrEmpty(folder))
        {
            await ChangeFolderAsync(folder);
        }
    }

    private async void OnDefaultFolder(object sender, RoutedEventArgs args) => await ChangeFolderAsync(_localDirectory);

    private async Task ChangeFolderAsync(string folder)
    {
        if (ConfigurationLocation.IsSameDirectory(folder, _directory))
        {
            Status.Text = "That is already the configuration folder.";
            return;
        }

        var copy = true;
        if (ConfigurationLocation.HasConfiguration(folder))
        {
            var dialog = new ContentDialog
            {
                XamlRoot = Root.XamlRoot,
                RequestedTheme = Root.ActualTheme,
                Title = "Folder already has configuration files",
                Content = $"{folder} already contains actions.json or settings.json. Replace them with your current files (a backup "
                    + "is kept), or start using the files already there?",
                PrimaryButtonText = "Replace with current",
                SecondaryButtonText = "Use existing",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close,
            };
            var choice = await dialog.ShowAsync();
            if (choice == ContentDialogResult.None)
            {
                return;
            }

            copy = choice == ContentDialogResult.Primary;
        }

        await RunReplacingOperationAsync(
            () => ConfigurationLocation.ChangeAsync(_localDirectory, _directory, folder, copy, CancellationToken.None),
            Path.GetFullPath(folder),
            "The configuration folder could not be changed. Check that the folder is writable.");
    }

    private async void OnImport(object sender, RoutedEventArgs args)
    {
        string? path;
        try
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(ConfigurationArchive.FileExtension);
            InitializeWithWindow.Initialize(picker, _window);
            path = (await picker.PickSingleFileAsync())?.Path;
        }
        catch (COMException)
        {
            Status.Text = "The file picker could not be opened.";
            return;
        }

        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            RequestedTheme = Root.ActualTheme,
            Title = "Import actions and settings?",
            Content = "Your current actions and settings will be replaced by the ones in the export. A backup of the current files is "
                + "kept. Check imported actions before running them.",
            PrimaryButtonText = "Import",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        await RunReplacingOperationAsync(
            () => ConfigurationArchive.ImportAsync(path, _directory, CancellationToken.None),
            _directory,
            "The export could not be imported.");
    }

    private async void OnExport(object sender, RoutedEventArgs args)
    {
        string? path;
        try
        {
            var picker = new FileSavePicker { SuggestedFileName = $"QuickActionMenu-{DateTime.Now:yyyy-MM-dd}" };
            picker.FileTypeChoices.Add("Quick Action Menu export", [ConfigurationArchive.FileExtension]);
            InitializeWithWindow.Initialize(picker, _window);
            path = (await picker.PickSaveFileAsync())?.Path;
        }
        catch (COMException)
        {
            Status.Text = "The file picker could not be opened.";
            return;
        }

        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        SetSaving(true);
        try
        {
            await Task.Run(() => ConfigurationArchive.ExportAsync(_directory, path, CancellationToken.None));
            Status.Text = $"Exported to {Path.GetFileName(path)}.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Status.Text = "The export could not be written.";
        }
        finally
        {
            if (!_closed)
            {
                SetSaving(false);
            }
        }
    }

    /// <summary>Runs an operation that replaces the configuration files, then hands the folder to the launcher and closes.</summary>
    private async Task RunReplacingOperationAsync(Func<Task> operation, string directory, string failure)
    {
        SetSaving(true);
        Status.Text = string.Empty;
        try
        {
            await Task.Run(operation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException
            or InvalidDataException or JsonException)
        {
            if (!_closed)
            {
                Status.Text = exception is InvalidDataException ? exception.Message : failure;
                SetSaving(false);
            }

            return;
        }

        SetSaving(false);
        ConfigurationReplaced?.Invoke(directory);
        if (!_closed)
        {
            Close();
        }
    }

    private void OnCancel(object sender, RoutedEventArgs args) => Close();

    private async void OnSave(object sender, RoutedEventArgs args)
    {
        if (_saving || !_canSave)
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
            DoubleTapInterval = ReadDoubleTapInterval(),
            Placement = new PlacementOptions((MonitorPreference)MonitorChoice.SelectedIndex, (PositionPreference)PositionChoice.SelectedIndex),
            AlwaysOnTop = AlwaysOnTop.IsChecked == true,
            ShowFooter = ShowFooter.IsChecked == true,
            MinimiseAfterLaunch = MinimiseAfterLaunch.IsChecked == true,
            StartWithWindows = StartWithWindows.IsChecked == true,
        };

        SetSaving(true);
        Status.Text = string.Empty;
        string revision;
        try
        {
            revision = await Task.Run(() => ConfigurationDocuments.SaveSettingsAsync(_directory, draft, CancellationToken.None));
        }
        catch (ConfigurationChangedException)
        {
            await RebaseAfterConflictAsync();
            return;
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

    /// <summary>
    /// settings.json changed on disk since Settings opened. The launcher loads the latest version; the settings shown here
    /// are kept, so saving again replaces the outside change with them, and Cancel keeps it.
    /// </summary>
    private async Task RebaseAfterConflictAsync()
    {
        var latest = await _reloadLatest();
        if (_closed)
        {
            return;
        }

        if (latest is null)
        {
            Status.Text = "settings.json was changed outside Quick Action Menu and now has an error. Close Settings and check the file.";
            _canSave = false;
            SetSaving(false);
            return;
        }

        _configuration = latest;
        Status.Text = "settings.json was changed outside Quick Action Menu. Save again to replace that change with the settings "
            + "shown here, or Cancel to keep it.";
        SetSaving(false);
    }

    /// <summary>The entered delay limited to the allowed range; the default when the box is empty.</summary>
    private TimeSpan ReadDoubleTapInterval() => double.IsNaN(DoubleTapInterval.Value)
        ? DoubleTapDetector.DefaultInterval
        : DoubleTapDetector.ClampInterval(TimeSpan.FromMilliseconds(Math.Round(DoubleTapInterval.Value)));

    private void SetSaving(bool saving)
    {
        _saving = saving;
        Fields.IsEnabled = !saving;
        Tabs.IsEnabled = !saving;
        SaveButton.IsEnabled = !saving && _canSave;
        CancelButton.IsEnabled = !saving;
    }
}
