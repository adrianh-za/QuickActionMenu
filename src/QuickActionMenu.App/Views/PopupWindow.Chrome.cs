using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using QuickActionMenu.Core.Placement;
using QuickActionMenu.Core.Sorting;
using QuickActionMenu.Infrastructure;
using QuickActionMenu.Windows;
using Windows.Foundation;
using Windows.Graphics;
using Windows.UI.ViewManagement;
using WinRT.Interop;

namespace QuickActionMenu.App.Views;

public sealed partial class PopupWindow
{
    private const int InitialWidthDip = 672;
    private const int InitialHeightDip = 389;
    private const int MinimumWidthDip = 413;
    private const int MinimumHeightDip = 299;

    // Pointer zones along the window edges that resize the borderless window; corners grab a little further in.
    private const double ResizeBorderDip = 6;
    private const double ResizeCornerDip = 16;

    // Kept as a field: the colour-change event stops firing once the UISettings instance is collected.
    private readonly UISettings _systemColours = new();
    private ThemePreference _theme = ThemePreference.Auto;
    private string? _settingsError;
    private NotificationAreaIcon? _tray;
    private ((int X, int Y) Pointer, PointInt32 Window)? _dragStart;
    private (ResizeEdges Edges, (int X, int Y) Pointer, RectInt32 Window)? _resizeStart;
    private ButtonBase? _pressedButton;
    private bool _movingWindow;
    private bool _exiting;

    [Flags]
    private enum ResizeEdges
    {
        None = 0,
        Left = 1,
        Top = 2,
        Right = 4,
        Bottom = 8,
    }

    private void ConfigureWindow()
    {
        OwnedWindow.UseApplicationIcon(this);
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            // A resizable borderless window keeps an unpainted resize strip along its top edge, so the launcher resizes
            // itself from pointer input along its edges instead.
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
        }

        NativeWindow.UseRoundedBorderlessFrame(WindowNative.GetWindowHandle(this));        ApplyTheme(ThemePreference.Auto);
        _systemColours.ColorValuesChanged += OnSystemColoursChanged;
        Closed += (_, _) => _systemColours.ColorValuesChanged -= OnSystemColoursChanged;

        Root.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnDragPressed), handledEventsToo: true);
        Root.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnDragMoved), handledEventsToo: true);
        Root.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OnDragEnded), handledEventsToo: true);
        Root.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler(OnDragEnded), handledEventsToo: true);
        Root.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(OnDragCaptureLost), handledEventsToo: true);
        AppWindow.Closing += (_, args) =>
        {
            RememberPlacement();
            if (!_exiting && KeepsRunningWhenHidden)
            {
                args.Cancel = true;
                AppWindow.Hide();
            }
        };

        // Created up front so a background start at sign-in is reachable from the notification area.
        EnsureTrayIcon();
    }

    /// <summary>Hiding instead of closing keeps the tray icon and global trigger alive.</summary>
    internal bool KeepsRunningWhenHidden => _tray is not null || _trigger is not null;

    /// <summary>Applies Always on top to the visible launcher and verifies its native stacking state.</summary>
    private void ApplyAlwaysOnTop()
    {
        if (_closed || AppWindow.Presenter is not OverlappedPresenter presenter)
        {
            return;
        }

        var window = WindowNative.GetWindowHandle(this);
        if (!NativeWindow.IsShown(window))
        {
            return;
        }

        var topmost = _configuration?.AlwaysOnTop ?? PopupConfiguration.Default.AlwaysOnTop;
        presenter.IsAlwaysOnTop = topmost;
        // The presenter can retain its setting even when the HWND loses its topmost style.
        NativeWindow.EnsureTopmost(window, topmost);
    }

    private void BringToFront()
    {
        Activate();
        NativeWindow.BringToFront(WindowNative.GetWindowHandle(this));
    }

    /// <summary>Moves the launcher to where it should open: main or last display, centred or at its last position.</summary>
    private void PlaceWindow()
    {
        var bounds = WindowPlacement.Calculate(DisplayMonitors.GetAll(), _savedPlacement, _configuration?.Placement ?? PlacementOptions.Default,
            InitialWidthDip, InitialHeightDip, MinimumWidthDip, MinimumHeightDip);
        AppWindow.MoveAndResize(new RectInt32(bounds.X, bounds.Y, bounds.Width, bounds.Height));
    }

    /// <summary>Records where the visible launcher is, in memory and in the machine-local window-state.json.</summary>
    private void RememberPlacement()
    {
        if (!AppWindow.IsVisible)
        {
            return;
        }

        var window = new ScreenRect(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height);
        if (WindowPlacement.Capture(DisplayMonitors.GetAll(), window) is { } placement && placement != _savedPlacement)
        {
            _savedPlacement = placement;
            var directory = _localDirectory;
            _ = Task.Run(() => WindowStateStore.SaveAsync(directory, placement, CancellationToken.None));
        }
    }

    private ResizeEdges EdgesAt(Point point)
    {
        var width = Root.ActualWidth;
        var height = Root.ActualHeight;
        var left = point.X < ResizeBorderDip;
        var right = point.X >= width - ResizeBorderDip;
        var top = point.Y < ResizeBorderDip;
        var bottom = point.Y >= height - ResizeBorderDip;
        if (left || right)
        {
            top |= point.Y < ResizeCornerDip;
            bottom |= point.Y >= height - ResizeCornerDip;
        }

        if (top || bottom)
        {
            left |= point.X < ResizeCornerDip;
            right |= point.X >= width - ResizeCornerDip;
        }

        return (left ? ResizeEdges.Left : ResizeEdges.None) | (right ? ResizeEdges.Right : ResizeEdges.None)
            | (top ? ResizeEdges.Top : ResizeEdges.None) | (bottom ? ResizeEdges.Bottom : ResizeEdges.None);
    }

    private static InputSystemCursorShape? ResizeCursor(ResizeEdges edges) => edges switch
    {
        ResizeEdges.Left | ResizeEdges.Top or ResizeEdges.Right | ResizeEdges.Bottom => InputSystemCursorShape.SizeNorthwestSoutheast,
        ResizeEdges.Right | ResizeEdges.Top or ResizeEdges.Left | ResizeEdges.Bottom => InputSystemCursorShape.SizeNortheastSouthwest,
        ResizeEdges.Left or ResizeEdges.Right => InputSystemCursorShape.SizeWestEast,
        ResizeEdges.Top or ResizeEdges.Bottom => InputSystemCursorShape.SizeNorthSouth,
        _ => null,
    };

    private void ResizeWindow((ResizeEdges Edges, (int X, int Y) Pointer, RectInt32 Window) start, (int X, int Y) position)
    {
        var scale = NativeWindow.GetScale(WindowNative.GetWindowHandle(this));
        var minimumWidth = (int)Math.Round(MinimumWidthDip * scale);
        var minimumHeight = (int)Math.Round(MinimumHeightDip * scale);
        var dx = position.X - start.Pointer.X;
        var dy = position.Y - start.Pointer.Y;
        var (x, y, width, height) = (start.Window.X, start.Window.Y, start.Window.Width, start.Window.Height);
        if (start.Edges.HasFlag(ResizeEdges.Left))
        {
            width = Math.Max(minimumWidth, start.Window.Width - dx);
            x = start.Window.X + start.Window.Width - width;
        }
        else if (start.Edges.HasFlag(ResizeEdges.Right))
        {
            width = Math.Max(minimumWidth, start.Window.Width + dx);
        }

        if (start.Edges.HasFlag(ResizeEdges.Top))
        {
            height = Math.Max(minimumHeight, start.Window.Height - dy);
            y = start.Window.Y + start.Window.Height - height;
        }
        else if (start.Edges.HasFlag(ResizeEdges.Bottom))
        {
            height = Math.Max(minimumHeight, start.Window.Height + dy);
        }

        AppWindow.MoveAndResize(new RectInt32(x, y, width, height));
    }

    private void OnDragPressed(object sender, PointerRoutedEventArgs args)
    {
        ResetDrag();
        var pointer = args.GetCurrentPoint(Root);
        if (_editing || pointer.PointerDeviceType != PointerDeviceType.Mouse
            || !pointer.Properties.IsLeftButtonPressed || WindowPointer.GetScreenPosition() is not { } position)
        {
            return;
        }

        if (EdgesAt(pointer.Position) is var edges and not ResizeEdges.None)
        {
            var window = new RectInt32(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height);
            _resizeStart = (edges, position, window);
            args.Handled = true;
            Root.CapturePointer(args.Pointer);
            return;
        }

        for (var element = args.OriginalSource as DependencyObject; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            if (element is TextBox or ScrollBar)
            {
                return;
            }

            _pressedButton ??= element as ButtonBase;
        }

        _dragStart = (position, AppWindow.Position);
        if (_pressedButton is null)
        {
            // Clicking the background keeps keyboard navigation and typing into the filter working. Focus after the press
            // is processed: the framework then moves focus to the clicked scroll viewer, which would take it back.
            DispatcherQueue.TryEnqueue(FocusFilterOrGrid);
            Root.CapturePointer(args.Pointer);
        }
    }

    private void OnDragMoved(object sender, PointerRoutedEventArgs args)
    {
        var pointer = args.GetCurrentPoint(Root);
        if (_resizeStart is { } resize)
        {
            if (!pointer.Properties.IsLeftButtonPressed)
            {
                ResetDrag();
            }
            else if (WindowPointer.GetScreenPosition() is { } current)
            {
                args.Handled = true;
                ResizeWindow(resize, current);
            }

            return;
        }

        if (_dragStart is null)
        {
            Root.SetCursor(_editing || pointer.PointerDeviceType != PointerDeviceType.Mouse ? null : ResizeCursor(EdgesAt(pointer.Position)));
        }

        if (_dragStart is not { } start || WindowPointer.GetScreenPosition() is not { } position)
        {
            return;
        }

        if (!pointer.Properties.IsLeftButtonPressed)
        {
            ResetDrag();
            return;
        }

        var dx = position.X - start.Pointer.X;
        var dy = position.Y - start.Pointer.Y;
        if (!_movingWindow)
        {
            const int dragThreshold = 4;
            if (Math.Abs(dx) < dragThreshold && Math.Abs(dy) < dragThreshold)
            {
                return;
            }

            if (_pressedButton is ActionTile tile && CanReorder)
            {
                // Dragging a tile rearranges actions instead of moving the window.
                tile.ReleasePointerCapture(args.Pointer);
                var point = args.GetCurrentPoint(tile);
                ResetDrag();
                args.Handled = true;
                StartTileDrag(tile, point);
                return;
            }

            // Transfer capture after the drag threshold so a normal press can still click the button.
            _movingWindow = true;
            _pressedButton?.ReleasePointerCapture(args.Pointer);
            Root.CapturePointer(args.Pointer);
        }

        args.Handled = true;
        AppWindow.Move(new PointInt32(start.Window.X + dx, start.Window.Y + dy));
    }

    private void OnDragEnded(object sender, PointerRoutedEventArgs args) => ResetDrag();

    private void OnDragCaptureLost(object sender, PointerRoutedEventArgs args)
    {
        if ((!_movingWindow && _resizeStart is null) || ReferenceEquals(args.OriginalSource, Root))
        {
            ResetDrag();
        }
    }

    private void ResetDrag()
    {
        _dragStart = null;
        _resizeStart = null;
        _pressedButton = null;
        _movingWindow = false;
    }

    private const string SettingsMenuText = "Settings";

    // Segoe Fluent Icons glyphs for the gear menu.
    private static readonly Dictionary<string, string> MenuGlyphs = new(StringComparer.Ordinal)
    {
        ["Add action"] = "\uE710",
        [SettingsMenuText] = "\uE713",
        ["About"] = "\uE946",
        ["Exit"] = "\uE7E8",
    };

    private IReadOnlyList<TrayMenuItem?> CreateMenuItems(bool fromTray = false)
    {
        Action Command(Action action) => fromTray ? () =>
        {
            ShowLauncher();
            action();
        } : action;

        return
        [
            new("Add action", Command(AddAction), _configuration is not null && !_editing),
            null,
            new(SettingsMenuText, Command(OpenSettings), !_editing),
            new("About", Command(OpenAbout), !_editing),
            null,
            new("Exit", Exit),
        ];
    }

    private void OnMenuOpening(object sender, object args)
    {
        var menu = (MenuFlyout)sender;
        menu.Items.Clear();
        foreach (var item in CreateMenuItems())
        {
            if (item is null)
            {
                menu.Items.Add(new MenuFlyoutSeparator());
                continue;
            }

            var entry = new MenuFlyoutItem { Text = item.Text, IsEnabled = item.IsEnabled };
            if (MenuGlyphs.TryGetValue(item.Text, out var glyph))
            {
                entry.Icon = new FontIcon { Glyph = glyph };
            }

            if (item.Text == SettingsMenuText)
            {
                // Handled by the launcher's key handling; shown here so the shortcut can be discovered.
                entry.KeyboardAcceleratorTextOverride = SettingsShortcutText;
            }

            entry.Click += (_, _) => item.Invoke();
            menu.Items.Add(entry);
        }
    }

    /// <summary>The grid's right-click menu: add an action and choose the sort order.</summary>
    private void OnGridMenuOpening(object sender, object args)
    {
        var menu = (MenuFlyout)sender;
        menu.Items.Clear();
        var canEdit = _configuration is not null && !_editing;
        var add = new MenuFlyoutItem { Text = "Add action", Icon = new FontIcon { Glyph = "\uE710" }, IsEnabled = canEdit };
        add.Click += (_, _) => AddAction();
        menu.Items.Add(add);
        menu.Items.Add(new MenuFlyoutSeparator());

        var sortBy = new MenuFlyoutSubItem { Text = "Sort by", Icon = new FontIcon { Glyph = "\uE8CB" }, IsEnabled = canEdit };
        var current = _configuration?.Options.Sort.Mode;
        foreach (var (mode, text) in new[] { (SortMode.Manual, "Manual"), (SortMode.Ascending, "Name ascending"), (SortMode.Descending, "Name descending") })
        {
            var choice = new RadioMenuFlyoutItem { Text = text, GroupName = "SortBy", IsChecked = mode == current };
            choice.Click += (_, _) => ChangeSort(mode);
            sortBy.Items.Add(choice);
        }

        menu.Items.Add(sortBy);
    }

    private void EnsureTrayIcon()
    {
        if (_tray is not null || NotificationAreaIcon.TryCreate(Title) is not { } tray)
        {
            return;
        }

        _tray = tray;
        tray.OpenRequested += () => DispatcherQueue.TryEnqueue(OpenFromTray);
        tray.MenuRequested += (x, y) => DispatcherQueue.TryEnqueue(() => ShowTrayMenu(tray, x, y));
        tray.IconUnavailable += () => DispatcherQueue.TryEnqueue(() =>
        {
            if (ReferenceEquals(_tray, tray))
            {
                _tray.Dispose();
                _tray = null;
                if (!AppWindow.IsVisible && _trigger is null)
                {
                    ShowLauncher();
                }
            }
        });
    }

    private void ShowTrayMenu(NotificationAreaIcon tray, int x, int y)
    {
        if (ReferenceEquals(_tray, tray))
        {
            tray.ShowMenu([new("Open Quick Action Menu", OpenFromTray, IsDefault: true), null, .. CreateMenuItems(fromTray: true)], x, y,
                dark: Root.ActualTheme == ElementTheme.Dark);
        }
    }

    private void OpenFromTray()
    {
        RenewHookTrigger();
        ShowLauncher();
    }

    /// <summary>Shows the launcher where the placement settings say, and brings it to the front.</summary>
    internal void ShowLauncher()
    {
        if (_closed)
        {
            return;
        }

        var wasHidden = !AppWindow.IsVisible;
        if (wasHidden)
        {
            // A hidden window does not render, so Windows would first show the frame from before it was hidden (old
            // filter results, selection and scroll position) and then the reset content: a visible flicker. The window is
            // shown cloaked and revealed once the reset content has rendered.
            NativeWindow.SetCloaked(WindowNative.GetWindowHandle(this), true);
        }

        ResetFilter();
        // Each opening starts from the first action, not wherever the selection was left last time.
        var previousSelection = _session?.SelectedIndex;
        UpdateSession(_session?.WithSelectedIndex(_session.Projection.Items.IsEmpty ? -1 : 0));
        if (previousSelection != _session?.SelectedIndex)
        {
            ActionScroll.ChangeView(null, 0, null, disableAnimation: true);
        }

        if (wasHidden)
        {
            PlaceWindow();
            AppWindow.Show();
        }

        BringToFront();
        if (wasHidden)
        {
            // Placed again once shown: the first show can move or rescale the window, for example when it opens on a
            // display with a different scale from the one it was created on.
            PlaceWindow();
        }

        ApplyAlwaysOnTop();
        if (!_editing)
        {
            FocusFilterOrGrid();
            if (wasHidden)
            {
                _ = ReloadIfChangedOnDiskAsync();
            }
        }

        if (wasHidden)
        {
            // The first show can finish updating the native window after Show and Activate return.
            DispatcherQueue.TryEnqueue(ApplyAlwaysOnTop);
            RevealAfterRender();
        }
    }

    private int _revealVersion;

    /// <summary>
    /// Uncloaks the launcher shortly after fresh content has been rendered: the first frame, then a short delay so layout
    /// settles and the frame reaches the screen. XAML renders only on change, so a second frame cannot be relied on. The
    /// timer also reveals it if no frame arrives, so the launcher can never stay invisible.
    /// </summary>
    private void RevealAfterRender()
    {
        var version = ++_revealVersion;
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(150);
        timer.IsRepeating = false;
        timer.Tick += (_, _) => Reveal();
        timer.Start();
        CompositionTarget.Rendered += OnRendered;

        void OnRendered(object? sender, RenderedEventArgs args)
        {
            CompositionTarget.Rendered -= OnRendered;
            timer.Stop();
            timer.Interval = TimeSpan.FromMilliseconds(60);
            timer.Start();
        }

        void Reveal()
        {
            CompositionTarget.Rendered -= OnRendered;
            timer.Stop();
            // A later opening owns the cloak from here on.
            if (version == _revealVersion && !_closed)
            {
                NativeWindow.SetCloaked(WindowNative.GetWindowHandle(this), false);
            }
        }
    }

    private void OnMinimiseClick(object sender, RoutedEventArgs args)
    {
        EnsureTrayIcon();
        if (_tray is not null)
        {
            UpdateStatus();
            RememberPlacement();
            AppWindow.Hide();
        }
        else
        {
            Status.Text = "The notification area is unavailable.";
            Status.Visibility = Visibility.Visible;
        }
    }

    private void OnThemeClick(object sender, RoutedEventArgs args)
    {
        if (_editing)
        {
            return;
        }

        ApplyTheme(_theme switch
        {
            ThemePreference.Auto => ThemePreference.Light,
            ThemePreference.Light => ThemePreference.Dark,
            _ => ThemePreference.Auto,
        });
        if (_configuration is { } configuration)
        {
            _configuration = configuration with { Theme = _theme };
            QueueSettingsSave();
        }
    }

    /// <summary>Applies a theme choice; Auto resolves to the current Windows app colour mode.</summary>
    private void ApplyTheme(ThemePreference theme)
    {
        _theme = theme;
        Root.RequestedTheme = theme switch
        {
            ThemePreference.Light => ElementTheme.Light,
            ThemePreference.Dark => ElementTheme.Dark,
            _ => SystemTheme(),
        };
        ShowTheme();
    }

    /// <summary>The Windows app colour mode, read from the system background colour.</summary>
    private ElementTheme SystemTheme()
    {
        var background = _systemColours.GetColorValue(UIColorType.Background);
        return background.R + background.G + background.B < 384 ? ElementTheme.Dark : ElementTheme.Light;
    }

    /// <summary>Follows Windows switching between light and dark while the theme is Auto. Raised off the UI thread.</summary>
    private void OnSystemColoursChanged(UISettings sender, object args) => DispatcherQueue.TryEnqueue(() =>
    {
        if (!_closed && _theme == ThemePreference.Auto)
        {
            ApplyTheme(ThemePreference.Auto);
        }
    });

    /// <summary>Shows the current theme choice and what clicking switches to.</summary>
    private void ShowTheme()
    {
        var (glyph, label) = _theme switch
        {
            ThemePreference.Light => ("\uE706", "Theme: light. Click for dark."), // Brightness
            ThemePreference.Dark => ("\uE708", "Theme: dark. Click for auto."), // QuietHours (moon)
            _ => ("\uE770", "Theme: auto, follows Windows. Click for light."), // System
        };
        ThemeGlyph.Glyph = glyph;
        ToolTipService.SetToolTip(ThemeButton, label);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(ThemeButton, label);
    }

    private void Dismiss()
    {
        if (KeepsRunningWhenHidden)
        {
            RememberPlacement();
            AppWindow.Hide();
        }
        else
        {
            Close();
        }
    }

    private void Exit()
    {
        if (_closed)
        {
            return;
        }

        _exiting = true;
        if (_modal is { } modal)
        {
            // A dialog that is saving refuses to close until its save finishes; exit once it has closed.
            modal.Closed += (_, _) => DispatcherQueue.TryEnqueue(() =>
            {
                if (!_closed)
                {
                    Close();
                }
            });
            modal.Close();
            return;
        }

        Close();
    }
}
