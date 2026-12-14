using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Navigation;
using QuickActionMenu.Core.Projection;
using QuickActionMenu.Core.Sorting;
using QuickActionMenu.Infrastructure;
using QuickActionMenu.Windows;
using Windows.System;
using Windows.UI.Core;

namespace QuickActionMenu.App.Views;

public sealed partial class PopupWindow : Window
{
    /// <summary>Ctrl+, opens Settings, as in Windows Terminal, Visual Studio Code and other Windows apps.</summary>
    private const VirtualKey SettingsShortcutKey = (VirtualKey)0xBC; // VK_OEM_COMMA
    private const string SettingsShortcutText = "Ctrl+,";

    private readonly string _configurationDirectory;
    private readonly Dictionary<(Guid Id, int PixelSize), Task<ImageSource?>> _icons = [];
    private PopupConfiguration? _configuration;
    private PopupSession? _session;
    private Window? _modal;
    private Guid? _draggedActionId;
    private bool _closed;
    private bool _launching;
    private bool _composing;
    private bool _editing;
    private string? _launchError;

    public PopupWindow(string configurationDirectory)
    {
        InitializeComponent();
        _configurationDirectory = configurationDirectory;
        ConfigureWindow();
        Closed += (_, _) =>
        {
            _closed = true;
            _tray?.Dispose();
            _tray = null;
            DisposeTrigger();
            _modal?.Close();
        };
        Activated += (_, args) =>
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated
                && !_editing && Root.XamlRoot is { } xamlRoot && FocusManager.GetFocusedElement(xamlRoot) is null)
            {
                FocusFilterOrGrid();
            }
        };
        Root.PreviewKeyDown += OnPreviewKeyDown;
        Root.CharacterReceived += OnCharacterReceived;
        FilterBox.TextCompositionStarted += (_, _) => _composing = true;
        FilterBox.TextCompositionEnded += (_, _) => _composing = false;
        FilterBox.LostFocus += (_, _) => _composing = false;
        FilterBox.TextChanged += (_, _) => UpdateSession(_session?.WithQuery(FilterBox.Text));
        ActionTiles.ElementPrepared += OnTilePrepared;
        ActionTiles.ElementClearing += OnTileClearing;
    }

    internal void ShowConfiguration(PopupConfiguration configuration)
    {
        if (_closed)
        {
            return;
        }

        if (configuration.Error is { } error)
        {
            Status.Text = error;
            ActionScroll.Focus(FocusState.Programmatic);
            return;
        }

        ApplyTileLayout(configuration);
        _configuration = configuration;
        ApplyTheme(configuration.Theme);
        ApplyTriggerSetting();
        var session = PopupSession.Open(configuration.Catalog, configuration.Options);

        UpdateSession(session);
        if (session.Options.FilterVisibility == FilterVisibility.Always)
        {
            FilterBar.Visibility = Visibility.Visible;
        }

        FocusFilterOrGrid();
    }

    private void OpenSettings()
    {
        if (_modal is not null)
        {
            OwnedWindow.Show(_modal);
            return;
        }

        if (_editing || _configuration is not { } configuration)
        {
            return;
        }

        var settings = new SettingsWindow(_configurationDirectory, configuration, this);
        settings.Saved += ApplySettings;
        settings.RecordingChanged += PauseTrigger;
        settings.Closed += (_, _) =>
        {
            _modal = null;
            _editing = false;
            PauseTrigger(false);
        };
        _modal = settings;
        _editing = true;
        settings.Show();
    }

    private void ApplySettings(PopupConfiguration updated)
    {
        if (_closed || _session is not { } current)
        {
            return;
        }

        var previous = _configuration!;
        updated = updated with { Catalog = previous.Catalog, ActionsRevision = previous.ActionsRevision };
        _configuration = updated;
        ApplyTheme(updated.Theme);
        ApplyTriggerSetting();
        ApplyTileLayout(updated);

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

    private async void AddShortcut() => await EditShortcutAsync(null);

    /// <summary>Whether tiles can be dragged to rearrange them: manual order and no active filter.</summary>
    private bool CanReorder => !_editing && _session is { Options.Sort.Mode: SortMode.Manual, Projection.IsFiltering: false };

    /// <summary>Opens Shortcut properties and returns whether a shortcut was saved.</summary>
    private async Task<bool> EditShortcutAsync(ActionDefinition? action, ActionDraft? draft = null)
    {
        if (_editing || _configuration is not { } configuration || _session is null)
        {
            return false;
        }

        _editing = true;
        try
        {
            var dialog = new ShortcutPropertiesWindow(this, _configurationDirectory, configuration, action, draft);
            _modal = dialog;
            await dialog.ShowAsync();
            if (_closed || dialog.Saved is not { } saved)
            {
                return false;
            }

            _icons.Clear();
            _configuration = _configuration! with { Catalog = saved.Catalog, ActionsRevision = saved.ActionsRevision };
            var session = _session.WithCatalog(_configuration.Catalog, _session.Options);
            if (action is null)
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
        var message = _launchError ?? _settingsError ?? _triggerError ?? (_session?.Projection switch
        {
            { HasNoResults: true } => "No matching actions.",
            { Items.IsEmpty: true } => "No enabled actions.",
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
        var tile = (ShortcutTile)args.Element;
        var action = _session!.Projection.Items[args.Index];
        tile.IsChecked = args.Index == _session.SelectedIndex;
        AutomationProperties.SetName(tile, action.EffectiveName);
        ToolTipService.SetToolTip(tile, action.EffectiveName);
        var properties = new MenuFlyoutItem { Text = "Properties" };
        properties.Click += async (_, _) => await EditShortcutAsync(action);
        var menu = new MenuFlyout();
        menu.Items.Add(properties);
        tile.ContextFlyout = menu;
        tile.DragStarting += OnTileDragStarting;
        tile.DropCompleted += OnTileDropCompleted;
        tile.Click += OnTileClick;
        tile.PointerEntered += OnTilePointerEntered;
        tile.GotFocus += OnTileFocused;
        var size = _configuration!.IconSizeDip;
        var pixelSize = (int)Math.Ceiling(size * Root.XamlRoot.RasterizationScale);
        var key = (action.Id, pixelSize);
        if (!_icons.TryGetValue(key, out var icon))
        {
            icon = LoadTileIconAsync(action, pixelSize);
            _icons.Add(key, icon);
        }

        await tile.ShowActionAsync(action, size, TileLayout.MinItemWidth, TileLayout.MinItemHeight, icon);
        if (await icon is null && _icons.TryGetValue(key, out var cached) && ReferenceEquals(cached, icon))
        {
            _icons.Remove(key);
        }
    }

    private void OnTileClearing(ItemsRepeater sender, ItemsRepeaterElementClearingEventArgs args)
    {
        var tile = (ShortcutTile)args.Element;
        tile.Click -= OnTileClick;
        tile.DragStarting -= OnTileDragStarting;
        tile.DropCompleted -= OnTileDropCompleted;
        tile.PointerEntered -= OnTilePointerEntered;
        tile.GotFocus -= OnTileFocused;
        tile.ContextFlyout = null;
        tile.ResetIcon();
    }

    private async Task<ImageSource?> LoadTileIconAsync(ActionDefinition action, int pixelSize)
    {
        var custom = action.Icon.Mode == IconMode.Custom;
        var source = custom ? action.Icon.CustomSource?.Path : action.Target;
        var fileTarget = action.Type is ActionType.Application or ActionType.Shortcut or ActionType.File or ActionType.Folder;
        if (action.Icon.CachePath is { } cache && !action.Icon.ShouldRefreshOnStartup)
        {
            var cached = await ShortcutIconLoader.LoadAsync(_configurationDirectory, cache, pixelSize, custom: true);
            if (cached is not null)
            {
                return cached;
            }
        }

        if (custom && action.Icon.AssetPath is { } asset)
        {
            var portable = await ShortcutIconLoader.LoadAsync(_configurationDirectory, asset, pixelSize, custom: true);
            if (portable is not null)
            {
                return portable;
            }
        }

        var image = source is not null && (custom || fileTarget)
            ? await ShortcutIconLoader.LoadAsync(_configurationDirectory, source, pixelSize, custom, !custom && action.Type == ActionType.Folder)
            : null;
        if (image is null && action.Icon.ShouldRefreshOnStartup && action.Icon.CachePath is { } fallbackCache)
        {
            image = await ShortcutIconLoader.LoadAsync(_configurationDirectory, fallbackCache, pixelSize, custom: true);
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
        // Typing anywhere in the launcher goes to the filter, revealing it when configured to.
        var reveal = _session?.Options.FilterVisibility == FilterVisibility.RevealOnTyping && FilterBar.Visibility == Visibility.Collapsed;
        var redirect = FilterBar.Visibility == Visibility.Visible
            && FocusManager.GetFocusedElement(Root.XamlRoot) is not TextBox;
        if (!_editing && (reveal || redirect)
            && !IsKeyDown(VirtualKey.Control) && !IsKeyDown(VirtualKey.Menu)
            && !char.IsControl(args.Character) && !char.IsWhiteSpace(args.Character))
        {
            FilterBar.Visibility = Visibility.Visible;
            FilterBox.Focus(FocusState.Programmatic);
            FilterBox.Text = reveal ? args.Character.ToString() : FilterBox.Text + args.Character;
            FilterBox.SelectionStart = FilterBox.Text.Length;
            args.Handled = true;
        }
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

        if (_session is not { } session)
        {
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

        if (!alt && !control && !shift)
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
        _launchError = await Task.Run(() => ActionLauncher.Launch(action, _configurationDirectory));
        _launching = false;
        if (!_closed)
        {
            if (_launchError is null)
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
