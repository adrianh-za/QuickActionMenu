using System.Text.Json;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Navigation;
using QuickActionMenu.Core.Placement;
using QuickActionMenu.Core.Projection;
using QuickActionMenu.Core.Sorting;
using QuickActionMenu.Infrastructure;
using QuickActionMenu.Windows;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

namespace QuickActionMenu.App.Views;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "A Window has no dispose step and lives as long as the process. The semaphore never allocates its wait "
        + "handle and the cancellation source has no timer, so neither holds an unmanaged resource.")]
public sealed partial class PopupWindow : Window
{
    /// <summary>Ctrl+, opens Settings, as in Windows Terminal, Visual Studio Code and other Windows apps.</summary>
    private const VirtualKey SettingsShortcutKey = (VirtualKey)0xBC; // VK_OEM_COMMA
    private const string SettingsShortcutText = "Ctrl+,";

    /// <summary>Error status after a lost race with an edit made outside the app, while the latest version is shown.</summary>
    private const string ChangedOutsideMessage = "Quick Action Menu now shows the latest version; make the change again.";

    private readonly string _localDirectory;
    private readonly Dictionary<(Guid Id, int PixelSize), Task<TileIcon>> _icons = [];
    private readonly TimeProvider _time = TimeProvider.System;

    // Saves of actions.json and settings.json run one at a time, each against the configuration current when it starts, so
    // a second save never uses the revision the first is replacing. Saves are not cancelled when the window closes: each
    // replaces its document atomically, and finishing a change the user made beats dropping it.
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    // Cancels loads and checks, never saves, when the launcher closes.
    private readonly CancellationTokenSource _lifetime = new();
    private long _configurationShownAt;
    private string? _loadError;
    private string _configurationDirectory;
    private PopupConfiguration? _configuration;
    private PopupSession? _session;
    private SavedPlacement? _savedPlacement;
    private Window? _modal;
    private Guid? _draggedActionId;
    private bool _closed;
    private bool _launching;
    private bool _composing;
    private bool _editing;
    private bool _settingsDirty;
    private bool _savingSettings;
    private Task _startupRegistration = Task.CompletedTask;
    private string? _launchError;

    /// <param name="localDirectory">Machine-local folder: bootstrap file and window position.</param>
    /// <param name="configurationDirectory">Folder holding actions.json and settings.json.</param>
    public PopupWindow(string localDirectory, string configurationDirectory)
    {
        InitializeComponent();
        _localDirectory = localDirectory;
        _configurationDirectory = configurationDirectory;
        ConfigureWindow();
        FocusManager.GettingFocus += OnGettingFocus;
        Closed += (_, _) =>
        {
            FocusManager.GettingFocus -= OnGettingFocus;
            _closed = true;
            _lifetime.Cancel();
            _tray?.Dispose();
            _tray = null;
            DisposeTrigger();
            _modal?.Close();
        };
        Activated += (_, args) =>
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated
                && !_editing && Root.XamlRoot is { } xamlRoot && FocusManager.GetFocusedElement(xamlRoot) is var focused
                && (focused is null || IsAncestorOfRoot(focused)))
            {
                FocusFilterOrGrid();
            }
        };
        Root.PreviewKeyDown += OnPreviewKeyDown;
        // Also when handled: a focused scroll viewer or tile may mark typed characters handled.
        Root.AddHandler(UIElement.CharacterReceivedEvent,
            new TypedEventHandler<UIElement, CharacterReceivedRoutedEventArgs>(OnCharacterReceived), handledEventsToo: true);
        FilterBox.TextCompositionStarted += (_, _) => _composing = true;
        FilterBox.TextCompositionEnded += (_, _) => _composing = false;
        FilterBox.LostFocus += (_, _) => _composing = false;
        FilterBox.TextChanged += (_, _) => UpdateSession(_session?.WithQuery(FilterBox.Text));
        ActionTiles.ElementPrepared += OnTilePrepared;
        ActionTiles.ElementClearing += OnTileClearing;
    }

    /// <summary>Applies a loaded configuration and the remembered window position.</summary>
    internal void ShowConfiguration(PopupConfiguration configuration, SavedPlacement? savedPlacement = null)
    {
        if (_closed)
        {
            return;
        }

        _savedPlacement = savedPlacement ?? _savedPlacement;
        _icons.Clear();
        _configurationShownAt = _time.GetTimestamp();
        if (configuration.Error is { } error)
        {
            _configuration = null;
            _session = null;
            _loadError = error;
            ActionTiles.ItemsSource = null;
            // The default shortcut keeps the launcher reachable, so the error can be seen and fixed from Settings.
            ApplyTriggerSetting();
            UpdateStatus();
            ActionScroll.Focus(FocusState.Programmatic);
            return;
        }

        _loadError = null;
        ApplyTileLayout(configuration);
        _configuration = configuration;
        ApplyTheme(configuration.Theme);
        ApplyTriggerSetting();
        ApplyWindowSettings(configuration);
        // A development build can register itself on first use without replacing an installed copy's entry.
#if DEBUG
        ApplyStartupRegistration(configuration.StartWithWindows, preserveOtherExecutable: true);
#else
        ApplyStartupRegistration(configuration.StartWithWindows);
#endif
        var session = PopupSession.Open(configuration.Catalog, configuration.Options);

        _session = null;
        UpdateSession(session);
        ResetFilter();
        FocusFilterOrGrid();
    }

    private void ResetFilter()
    {
        UpdateSession(_session?.WithQuery(string.Empty));
        FilterBox.Text = string.Empty;
        FilterBar.Visibility = _session?.Options.FilterVisibility == FilterVisibility.Always ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OpenSettings()
    {
        if (_modal is not null)
        {
            OwnedWindow.Show(_modal);
            return;
        }

        if (_editing)
        {
            return;
        }

        _editing = true;
        // Let a sort or theme change finish saving, so Settings starts from the current settings.json revision.
        await WaitForWritesAsync();
        if (_closed)
        {
            _editing = false;
            return;
        }

        // With a broken configuration, Settings still opens so the folder can be changed or an export imported.
        var settings = new SettingsWindow(_configurationDirectory, _localDirectory, _configuration, this, _time, ReloadLatestAsync);
        settings.Saved += ApplySettings;
        settings.RecordingChanged += PauseTrigger;
        settings.IconsRefreshRequested += RefreshAllIcons;
        settings.ConfigurationReplaced += directory => DispatcherQueue.TryEnqueue(async () => await ReloadConfigurationAsync(directory));
        settings.Closed += (_, _) =>
        {
            _modal = null;
            _editing = false;
            PauseTrigger(false);
        };
        _modal = settings;
        settings.Show();
    }

    private async void OpenAbout()
    {
        if (_modal is not null)
        {
            OwnedWindow.Show(_modal);
            return;
        }

        if (_editing)
        {
            return;
        }

        var about = new AboutWindow(this);
        _modal = about;
        _editing = true;
        try
        {
            await about.ShowAsync();
        }
        finally
        {
            _modal = null;
            _editing = false;
        }
    }

    /// <summary>Loads the configuration again, for example from a new folder or after an import.</summary>
    private async Task ReloadConfigurationAsync(string directory)
    {
        if (_closed)
        {
            return;
        }

        _configurationDirectory = directory;
        Status.Text = "Loading actions…";
        Status.Visibility = Visibility.Visible;
        PopupConfiguration configuration;
        try
        {
            var localDirectory = _localDirectory;
            var cancellationToken = _lifetime.Token;
            configuration = await Task.Run(() => ConfigurationDocuments.LoadAsync(directory, localDirectory, cancellationToken), cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        ShowConfiguration(configuration);
    }

    /// <summary>For a dialog whose save was refused: loads the latest configuration and returns it; null when it has an error.</summary>
    private async Task<PopupConfiguration?> ReloadLatestAsync()
    {
        await ReloadConfigurationAsync(_configurationDirectory);
        return _configuration;
    }

    /// <summary>After a save was refused because a document changed on disk, loads the latest version and says so.</summary>
    private async Task ReloadAfterConflictAsync(ConfigurationChangedException conflict)
    {
        await ReloadConfigurationAsync(_configurationDirectory);
        if (!_closed && _configuration is not null)
        {
            _launchError = $"{conflict.Message} {ChangedOutsideMessage}";
            UpdateStatus();
        }
    }

    /// <summary>
    /// Picks up edits made outside the app, such as by hand or in a synchronised folder, when the launcher is shown, and
    /// tries again to load a configuration that failed to load.
    /// </summary>
    private async Task ReloadIfChangedOnDiskAsync()
    {
        if (_closed || _editing || IsWriting)
        {
            return;
        }

        var directory = _configurationDirectory;
        if (_configuration is { } configuration)
        {
            bool changed;
            try
            {
                var cancellationToken = _lifetime.Token;
                changed = await Task.Run(() => ConfigurationDocuments.HasChangedOnDiskAsync(directory, configuration, cancellationToken),
                    cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            // An edit or save that started meanwhile checks the revision itself.
            if (!changed || _closed || _editing || IsWriting || !ReferenceEquals(_configuration, configuration))
            {
                return;
            }
        }
        else if (_time.GetElapsedTime(_configurationShownAt) < TimeSpan.FromSeconds(2))
        {
            // The failed load was only just shown, for example at start-up; do not read it again straight away.
            return;
        }

        await ReloadConfigurationAsync(directory);
    }

    /// <summary>Whether a save of actions.json or settings.json is running.</summary>
    private bool IsWriting => _savingSettings || _writeGate.CurrentCount == 0;

    /// <summary>Completes once no save is running.</summary>
    private async Task WaitForWritesAsync()
    {
        await _writeGate.WaitAsync();
        _writeGate.Release();
    }

    /// <summary>Reports an unexpected error that the app recovered from; the details are not shown, as they can hold arguments.</summary>
    internal void ShowUnexpectedError()
    {
        if (_closed)
        {
            return;
        }

        // A launch that failed unexpectedly must not block every later launch.
        _launching = false;
        _launchError = "Something went wrong. If it keeps happening, restart Quick Action Menu.";
        UpdateStatus();
    }

    private void ApplySettings(PopupConfiguration updated)
    {
        if (_closed)
        {
            return;
        }

        if (_session is not { } current || _configuration is not { } previous)
        {
            // Saved over a configuration that failed to load: read it again.
            DispatcherQueue.TryEnqueue(async () => await ReloadConfigurationAsync(_configurationDirectory));
            return;
        }

        updated = updated with { Catalog = previous.Catalog, ActionsRevision = previous.ActionsRevision };
        _configuration = updated;
        ApplyTheme(updated.Theme);
        ApplyTriggerSetting();
        ApplyTileLayout(updated);
        ApplyWindowSettings(updated);
        if (updated.StartWithWindows != previous.StartWithWindows)
        {
            ApplyStartupRegistration(updated.StartWithWindows);
        }

        // A new projection resets the items, so every tile is prepared again at the new size.
        var session = current.WithCatalog(updated.Catalog, updated.Options);

        UpdateSession(session);
        FilterBox.Text = session.Query;
        FilterBar.Visibility = session.Options.FilterVisibility switch
        {
            FilterVisibility.Always => Visibility.Visible,
            FilterVisibility.RevealOnTyping when session.Projection.IsFiltering
                || current.Options.FilterVisibility == FilterVisibility.RevealOnTyping => FilterBar.Visibility,
            _ => Visibility.Collapsed,
        };
    }

    /// <summary>Sizes tiles to the icon: room for the label below it and a label width that grows with the icon.</summary>
    private void ApplyTileLayout(PopupConfiguration configuration)
    {
        var icon = configuration.IconSizeDip;
        TileLayout.MinItemWidth = icon * 2 + 56;
        TileLayout.MinItemHeight = icon + 48;
    }

    /// <summary>Always on top and the footer.</summary>
    private void ApplyWindowSettings(PopupConfiguration configuration)
    {
        ApplyAlwaysOnTop();
        Footer.Visibility = configuration.ShowFooter ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Registers or removes start with Windows, off the UI thread; also refreshes a stale path after an upgrade.</summary>
    private void ApplyStartupRegistration(bool enabled, bool preserveOtherExecutable = false)
    {
        if (Environment.ProcessPath is not { } executable)
        {
            return;
        }

        var previous = _startupRegistration;
        _startupRegistration = Task.Run(async () =>
        {
            await previous;
            try
            {
                new StartupRegistration().Apply(enabled, executable, preserveOtherExecutable);
            }
            catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    _settingsError = "Start with Windows could not be changed.";
                    UpdateStatus();
                });
            }
        });
    }

    /// <summary>Changes the sort order from the grid's menu and saves it.</summary>
    private void ChangeSort(SortMode mode)
    {
        if (_configuration is not { } configuration || _session is not { } session || configuration.Options.Sort.Mode == mode)
        {
            return;
        }

        var options = configuration.Options with { Sort = configuration.Options.Sort with { Mode = mode } };
        _configuration = configuration with { Options = options };
        UpdateSession(session.WithCatalog(configuration.Catalog, options));
        QueueSettingsSave();
    }

    /// <summary>
    /// Saves the settings in <see cref="_configuration"/> to settings.json. Changes made while a save runs are saved once it
    /// finishes.
    /// </summary>
    private async void QueueSettingsSave()
    {
        _settingsDirty = true;
        if (_savingSettings)
        {
            return;
        }

        _savingSettings = true;
        ConfigurationChangedException? conflict = null;
        try
        {
            while (_settingsDirty && !_closed && _configuration is not null)
            {
                _settingsDirty = false;
                await _writeGate.WaitAsync();
                try
                {
                    if (_closed || _configuration is not { } configuration)
                    {
                        break;
                    }

                    var directory = _configurationDirectory;
                    string revision;
                    try
                    {
                        revision = await Task.Run(() => ConfigurationDocuments.SaveSettingsAsync(directory, configuration, CancellationToken.None));
                    }
                    catch (ConfigurationChangedException exception)
                    {
                        conflict = exception;
                        break;
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException
                        or InvalidDataException)
                    {
                        _settingsError = exception is InvalidDataException
                            ? exception.Message
                            : "The change could not be saved to settings.json.";
                        UpdateStatus();
                        break;
                    }

                    if (_settingsError is not null)
                    {
                        _settingsError = null;
                        UpdateStatus();
                    }

                    if (_configuration is not null && string.Equals(directory, _configurationDirectory, StringComparison.Ordinal))
                    {
                        _configuration = _configuration with { SettingsRevision = revision };
                    }
                }
                finally
                {
                    _writeGate.Release();
                }
            }
        }
        finally
        {
            _savingSettings = false;
        }

        if (conflict is not null)
        {
            await ReloadAfterConflictAsync(conflict);
        }
    }

    private async void AddAction() => await EditActionAsync(null);

    /// <summary>Whether tiles can be dragged to rearrange them: manual order and no active filter.</summary>
    private bool CanReorder => !_editing && _session is { Options.Sort.Mode: SortMode.Manual, Projection.IsFiltering: false };

    /// <summary>Opens Action properties and returns whether an action was saved.</summary>
    private async Task<bool> EditActionAsync(ActionDefinition? action, ActionDraft? draft = null)
    {
        if (_editing || _configuration is null || _session is null)
        {
            return false;
        }

        _editing = true;
        try
        {
            // Let a reorder that is still saving finish, then edit the current version of the action.
            await WaitForWritesAsync();
            if (_closed || _configuration is not { } configuration || _session is null)
            {
                return false;
            }

            var isNew = action is null;
            if (action is not null)
            {
                action = configuration.Catalog.Actions.FirstOrDefault(candidate => candidate.Id == action.Id);
                if (action is null)
                {
                    return false;
                }
            }

            var dialog = new ActionPropertiesWindow(this, _configurationDirectory, configuration, action, draft, ReloadLatestAsync);
            _modal = dialog;
            await dialog.ShowAsync();
            if (_closed)
            {
                return false;
            }

            if (dialog.Saved is not { } saved)
            {
                if (dialog.IconRefreshed && action is not null)
                {
                    ReloadTiles(action.Id);
                }

                return false;
            }

            if (_configuration is not { } latest || _session is not { } current)
            {
                // The latest configuration, loaded after a conflict, failed to load; read the saved one.
                await ReloadConfigurationAsync(_configurationDirectory);
                return true;
            }

            _icons.Clear();
            _configuration = latest with { Catalog = saved.Catalog, ActionsRevision = saved.ActionsRevision };
            var session = current.WithCatalog(_configuration.Catalog, current.Options);
            if (isNew)
            {
                session = session.WithQuery(string.Empty);
            }

            UpdateSession(session);
            FilterBox.Text = session.Query;
            return true;
        }
        finally
        {
            _modal = null;
            _editing = false;
        }
    }

    /// <summary>Asks for confirmation, then deletes an action from actions.json.</summary>
    private async Task DeleteActionAsync(ActionDefinition action)
    {
        if (_editing || _configuration is null || Root.XamlRoot is null)
        {
            return;
        }

        _editing = true;
        ConfigurationChangedException? conflict = null;
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = Root.XamlRoot,
                RequestedTheme = Root.ActualTheme,
                Title = "Delete action?",
                Content = $"“{action.EffectiveName}” will be removed from Quick Action Menu. Its target is not deleted.",
                PrimaryButtonText = "Delete",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close,
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary || _closed)
            {
                return;
            }

            await _writeGate.WaitAsync();
            try
            {
                // Delete from the configuration as it is now, which a save may have replaced while the dialog was open.
                if (_closed || _configuration is not { } latest)
                {
                    return;
                }

                var directory = _configurationDirectory;
                var (catalog, revision) = await Task.Run(() =>
                    ConfigurationDocuments.DeleteActionAsync(directory, latest, action.Id, CancellationToken.None));
                if (_closed || _configuration is not { } current || !current.HasSameActionsAs(latest) || _session is not { } session)
                {
                    return;
                }

                _configuration = current with { Catalog = catalog, ActionsRevision = revision };
                UpdateSession(session.WithCatalog(catalog, session.Options));
            }
            finally
            {
                _writeGate.Release();
            }
        }
        catch (ConfigurationChangedException exception)
        {
            conflict = exception;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            _launchError = exception is InvalidDataException
                ? exception.Message
                : "Could not delete the action. Check that actions.json is writable and try again.";
            UpdateStatus();
        }
        finally
        {
            _editing = false;
        }

        if (conflict is not null)
        {
            await ReloadAfterConflictAsync(conflict);
        }
    }

    /// <summary>Drops cached icons, for one action or all, and prepares the tiles again so they read their icons afresh.</summary>
    private void ReloadTiles(Guid? actionId = null)
    {
        if (actionId is { } id)
        {
            foreach (var key in _icons.Keys.Where(key => key.Id == id).ToList())
            {
                _icons.Remove(key);
            }
        }
        else
        {
            _icons.Clear();
        }

        if (_session is { } session)
        {
            ActionTiles.ItemsSource = session.Projection.Items.ToArray();
            SetTileSelected(session.SelectedIndex, true);
        }
    }

    /// <summary>Reads every default icon again and drops any cached icon files of default-icon actions.</summary>
    private async void RefreshAllIcons()
    {
        ReloadTiles();
        ConfigurationChangedException? conflict = null;
        await _writeGate.WaitAsync();
        try
        {
            if (_closed || _configuration is not { } configuration)
            {
                return;
            }

            var stale = configuration.Catalog.Actions
                .Where(static action => action.Icon is { Mode: IconMode.Default, CachePath: not null })
                .Select(static action => action with { Icon = action.Icon with { CachePath = null } })
                .ToList();
            if (stale.Count == 0)
            {
                return;
            }

            var directory = _configurationDirectory;
            var (catalog, revision) = await Task.Run(() =>
                ConfigurationDocuments.UpdateActionsAsync(directory, configuration, stale, CancellationToken.None));
            if (!_closed && _configuration is { } current && current.HasSameActionsAs(configuration) && _session is { } session)
            {
                _configuration = current with { Catalog = catalog, ActionsRevision = revision };
                UpdateSession(session.WithCatalog(catalog, session.Options));
            }
        }
        catch (ConfigurationChangedException exception)
        {
            conflict = exception;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            _launchError = "Cached icons could not be cleared in actions.json.";
            UpdateStatus();
        }
        finally
        {
            _writeGate.Release();
        }

        if (conflict is not null)
        {
            await ReloadAfterConflictAsync(conflict);
        }
    }

    private void UpdateSession(PopupSession? session, bool bringIntoView = false)
    {
        if (session is null || ReferenceEquals(_session, session))
        {
            return;
        }

        var previous = _session;
        _session = session;
        if (!ReferenceEquals(previous?.Projection, session.Projection))
        {
            _launchError = null;
            ActionTiles.ItemsSource = session.Projection.Items.ToArray();
            ActionScroll.ChangeView(null, 0, null, disableAnimation: true);
            UpdateStatus();
        }
        else if (previous is not null)
        {
            SetTileSelected(previous.SelectedIndex, false);
        }

        SetTileSelected(session.SelectedIndex, true);
        if (bringIntoView && session.SelectedIndex >= 0)
        {
            ScrollToSelection(session.SelectedIndex);
        }
    }

    private void UpdateStatus()
    {
        var message = _launchError ?? _loadError ?? _settingsError ?? _triggerError ?? (_session?.Projection switch
        {
            { HasNoResults: true } => "No matching actions.",
            { Items.IsEmpty: true } => "No actions yet. Right-click here to add one, or drop files, folders or links.",
            _ => string.Empty,
        });
        Status.Text = message;
        Status.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SetTileSelected(int index, bool selected)
    {
        if (index >= 0 && ActionTiles.TryGetElement(index) is ToggleButton tile)
        {
            tile.IsChecked = selected;
        }
    }

    private async void OnTilePrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        var tile = (ActionTile)args.Element;
        var action = _session!.Projection.Items[args.Index];
        tile.IsChecked = args.Index == _session.SelectedIndex;
        AutomationProperties.SetName(tile, action.EffectiveName);
        ToolTipService.SetToolTip(tile, action.EffectiveName);
        tile.ContextFlyout = CreateTileMenu(action);
        tile.DragStarting += OnTileDragStarting;
        tile.DropCompleted += OnTileDropCompleted;
        tile.Click += OnTileClick;
        tile.PointerEntered += OnTilePointerEntered;
        tile.GotFocus += OnTileFocused;
        var size = _configuration!.IconSizeDip;
        var pixelSize = (int)Math.Ceiling(size * (Root.XamlRoot?.RasterizationScale ?? 1));
        var key = (action.Id, pixelSize);
        if (!_icons.TryGetValue(key, out var icon))
        {
            icon = LoadTileIconAsync(action, pixelSize);
            _icons.Add(key, icon);
        }

        await tile.ShowActionAsync(action, size, TileLayout.MinItemWidth, TileLayout.MinItemHeight, icon);
        // Retry failed loads and missing targets next time so a restored target recovers its icon.
        if (await icon is { Image: null } or { IsTargetMissing: true }
            && _icons.TryGetValue(key, out var cached) && ReferenceEquals(cached, icon))
        {
            _icons.Remove(key);
        }
    }

    private MenuFlyout CreateTileMenu(ActionDefinition action)
    {
        var open = new MenuFlyoutItem { Text = "Open", Icon = new FontIcon { Glyph = "" } };
        open.Click += (_, _) => LaunchSelected(action);
        var properties = new MenuFlyoutItem { Text = "Properties", Icon = new FontIcon { Glyph = "" } };
        properties.Click += async (_, _) => await EditActionAsync(action);
        var delete = new MenuFlyoutItem { Text = "Delete", Icon = new FontIcon { Glyph = "" } };
        delete.Click += async (_, _) => await DeleteActionAsync(action);
        var menu = new MenuFlyout();
        menu.Items.Add(open);
        menu.Items.Add(properties);
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(delete);
        return menu;
    }

    private void OnTileClearing(ItemsRepeater sender, ItemsRepeaterElementClearingEventArgs args)
    {
        var tile = (ActionTile)args.Element;
        tile.Click -= OnTileClick;
        tile.DragStarting -= OnTileDragStarting;
        tile.DropCompleted -= OnTileDropCompleted;
        tile.PointerEntered -= OnTilePointerEntered;
        tile.GotFocus -= OnTileFocused;
        tile.ContextFlyout = null;
        tile.ResetIcon();
    }

    private async Task<TileIcon> LoadTileIconAsync(ActionDefinition action, int pixelSize)
    {
        var directory = _configurationDirectory;
        var missing = Task.Run(() => ActionLauncher.IsTargetMissing(action, directory));
        return new TileIcon(await LoadTileImageAsync(action, pixelSize, directory, _lifetime.Token), await missing);
    }

    private static async Task<ImageSource?> LoadTileImageAsync(
        ActionDefinition action, int pixelSize, string directory, CancellationToken cancellationToken)
    {
        var custom = action.Icon.Mode == IconMode.Custom;
        if (action.Icon.CachePath is { } cache && !action.Icon.ShouldRefreshOnStartup)
        {
            var cached = await ActionIconLoader.LoadAsync(directory, cache, pixelSize, custom: true);
            if (cached is not null)
            {
                return cached;
            }
        }

        if (custom && action.Icon.AssetPath is { } asset)
        {
            var portable = await ActionIconLoader.LoadAsync(directory, asset, pixelSize, custom: true);
            if (portable is not null)
            {
                return portable;
            }
        }

        var image = custom
            ? action.Icon.CustomSource?.Path is { } source
                ? await ActionIconLoader.LoadAsync(directory, source, pixelSize, custom: true)
                : null
            : await ActionIconLoader.LoadDefaultAsync(directory, action.Target, pixelSize, action.Type, cancellationToken);
        if (image is null && action.Icon.ShouldRefreshOnStartup && action.Icon.CachePath is { } fallbackCache)
        {
            image = await ActionIconLoader.LoadAsync(directory, fallbackCache, pixelSize, custom: true);
        }

        return image;
    }

    private void OnTilePointerEntered(object sender, PointerRoutedEventArgs args) => SelectTile(sender);

    private void OnTileFocused(object sender, RoutedEventArgs args) => SelectTile(sender);

    private void OnTileClick(object sender, RoutedEventArgs args)
    {
        var index = SelectTile(sender);
        if (_session is { } session && index >= 0)
        {
            SetTileSelected(index, true);
            LaunchSelected(session.SelectedAction);
        }
    }

    private int SelectTile(object sender)
    {
        var index = ActionTiles.GetElementIndex((UIElement)sender);
        if (index >= 0)
        {
            UpdateSession(_session?.WithSelectedIndex(index));
        }

        return index;
    }

    private int ColumnCount => Math.Max(1,
        (int)((ActionScroll.ViewportWidth + TileLayout.MinColumnSpacing) / (TileLayout.MinItemWidth + TileLayout.MinColumnSpacing)));

    private void ScrollToSelection(int index)
    {
        if (ActionTiles.TryGetElement(index) is UIElement tile)
        {
            tile.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
            return;
        }

        var row = index / ColumnCount;
        var top = row * (TileLayout.MinItemHeight + TileLayout.MinRowSpacing);
        var bottom = top + TileLayout.MinItemHeight;
        var offset = top < ActionScroll.VerticalOffset ? top : bottom - ActionScroll.ViewportHeight;
        ActionScroll.ChangeView(null, Math.Max(0, offset), null, disableAnimation: true);
    }

    private void OnCharacterReceived(UIElement sender, CharacterReceivedRoutedEventArgs args)
    {
        // Typing anywhere in the launcher goes to the filter, revealing it when configured to. Characters typed into the
        // filter box itself, or into another text field, are left alone.
        if (_editing || _session is not { } session || FocusManager.GetFocusedElement(Root.XamlRoot) is TextBox
            || (FilterBar.Visibility == Visibility.Collapsed && session.Options.FilterVisibility != FilterVisibility.RevealOnTyping)
            || IsKeyDown(VirtualKey.Control) || IsKeyDown(VirtualKey.Menu)
            || char.IsControl(args.Character) || char.IsWhiteSpace(args.Character))
        {
            return;
        }

        var reveal = FilterBar.Visibility == Visibility.Collapsed;
        FilterBar.Visibility = Visibility.Visible;
        FilterBox.Focus(FocusState.Programmatic);
        FilterBox.Text = reveal ? args.Character.ToString() : FilterBox.Text + args.Character;
        FilterBox.SelectionStart = FilterBox.Text.Length;
        args.Handled = true;
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (_editing || _composing)
        {
            return;
        }

        if (args.Key == VirtualKey.Escape)
        {
            args.Handled = true;
            Dismiss();
            return;
        }

        var alt = IsKeyDown(VirtualKey.Menu);
        var control = IsKeyDown(VirtualKey.Control);
        var shift = IsKeyDown(VirtualKey.Shift);
        if (control && !alt && !shift && args.Key == SettingsShortcutKey)
        {
            args.Handled = true;
            OpenSettings();
            return;
        }

        if (_session is { } session && !alt && !control && !shift)
        {
            HandleGridKey(session, args);
        }
    }

    private void HandleGridKey(PopupSession session, KeyRoutedEventArgs args)
    {
        var focus = FocusManager.GetFocusedElement(Root.XamlRoot);
        var filterOrGridFocused = focus is null || ReferenceEquals(focus, FilterBox) || ReferenceEquals(focus, ActionScroll)
            || ReferenceEquals(focus, Root);
        var tileFocused = focus is ToggleButton button && ActionTiles.GetElementIndex(button) >= 0;
        // Arrow keys move the selection from anywhere except other text fields, such as from the settings button.
        var canNavigate = focus is not TextBox || ReferenceEquals(focus, FilterBox);
        if (args.Key == VirtualKey.Enter && filterOrGridFocused)
        {
            args.Handled = true;
            if (!args.KeyStatus.WasKeyDown)
            {
                LaunchSelected(session.SelectedAction);
            }

            return;
        }

        var direction = args.Key switch
        {
            VirtualKey.Left => GridDirection.Left,
            VirtualKey.Right => GridDirection.Right,
            VirtualKey.Up => GridDirection.Up,
            VirtualKey.Down => GridDirection.Down,
            _ => (GridDirection?)null,
        };
        if (direction is { } movement && canNavigate)
        {
            args.Handled = true;
            UpdateSession(session.Navigate(movement, ColumnCount), bringIntoView: true);
            if (!filterOrGridFocused || tileFocused)
            {
                FocusFilterOrGrid();
            }
        }
    }

    /// <summary>
    /// Keeps keyboard focus inside the launcher's content. Clicking the background can hand focus to the window's own
    /// root host, an ancestor of <see cref="Root"/>: typed characters then never reach the filter, while arrow keys still
    /// do. Such focus moves are redirected to the filter, or the grid when the filter is hidden.
    /// </summary>
    private void OnGettingFocus(object? sender, GettingFocusEventArgs args)
    {
        if (_closed || _editing || args.NewFocusedElement is not { } element || !IsAncestorOfRoot(element))
        {
            return;
        }

        Control target = FilterBar.Visibility == Visibility.Visible ? FilterBox : ActionScroll;
        if (!args.TrySetNewFocusedElement(target))
        {
            DispatcherQueue.TryEnqueue(FocusFilterOrGrid);
        }
    }

    private bool IsAncestorOfRoot(object element)
    {
        for (var parent = VisualTreeHelper.GetParent(Root); parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (ReferenceEquals(parent, element))
            {
                return true;
            }
        }

        return false;
    }

    private void FocusFilterOrGrid()
    {
        if (FilterBar.Visibility == Visibility.Visible)
        {
            FilterBox.Focus(FocusState.Programmatic);
        }
        else
        {
            ActionScroll.Focus(FocusState.Programmatic);
        }
    }

    private static bool IsKeyDown(VirtualKey key) =>
        (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;

    private async void LaunchSelected(ActionDefinition? action)
    {
        if (_launching || action is null)
        {
            return;
        }

        _launching = true;
        var directory = _configurationDirectory;
        _launchError = await Task.Run(() => ActionLauncher.Launch(action, directory));
        _launching = false;
        if (!_closed)
        {
            if (_launchError is null && _configuration?.MinimiseAfterLaunch != false)
            {
                Dismiss();
            }
            else
            {
                UpdateStatus();
            }
        }
    }
}
