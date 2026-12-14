using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using QuickActionMenu.Infrastructure;
using QuickActionMenu.Windows;
using Windows.Foundation;
using Windows.Graphics;
using Windows.UI.ViewManagement;
using WinRT.Interop;

namespace QuickActionMenu.App.Views;

public sealed partial class PopupWindow
{
    private const int InitialWidthDip = 720;
    private const int InitialHeightDip = 365;
    private const int MinimumWidthDip = 380;
    private const int MinimumHeightDip = 260;

    // Pointer zones along the window edges that resize the borderless window; corners grab a little further in.
    private const double ResizeBorderDip = 6;
    private const double ResizeCornerDip = 16;

    // Kept as a field: the colour-change event stops firing once the UISettings instance is collected.
    private readonly UISettings _systemColours = new();
    private ThemePreference _theme = ThemePreference.Auto;
    private bool _savingTheme;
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
        var icon = NativeWindow.LoadApplicationIcon(small: false);
        if (icon != 0)
        {
            Closed += (_, _) => NativeWindow.ReleaseApplicationIcon(icon);
            AppWindow.SetIcon(Microsoft.UI.Win32Interop.GetIconIdFromIcon(icon));
        }

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            // A resizable borderless window keeps an unpainted resize strip along its top edge, so the launcher resizes
            // itself from pointer input along its edges instead.
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
        }

        NativeWindow.UseRoundedBorderlessFrame(WindowNative.GetWindowHandle(this));
        ApplyTheme(ThemePreference.Auto);
        _systemColours.ColorValuesChanged += OnSystemColoursChanged;
        Closed += (_, _) => _systemColours.ColorValuesChanged -= OnSystemColoursChanged;

        Root.Loaded += OnWindowLoaded;
        Root.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnDragPressed), handledEventsToo: true);
        Root.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnDragMoved), handledEventsToo: true);
        Root.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OnDragEnded), handledEventsToo: true);
        Root.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler(OnDragEnded), handledEventsToo: true);
        Root.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(OnDragCaptureLost), handledEventsToo: true);
        AppWindow.Closing += (_, args) =>
        {
            if (!_exiting && KeepsRunningWhenHidden)
            {
                args.Cancel = true;
                AppWindow.Hide();
            }
        };
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs args)
    {
        Root.Loaded -= OnWindowLoaded;
        CenterWindow(sizeOnOpen: true);
        EnsureTrayIcon();
        BringToFront();
    }

    /// <summary>Hiding instead of closing keeps the tray icon and global trigger alive.</summary>
    private bool KeepsRunningWhenHidden => _tray is not null || _trigger is not null;

    private void BringToFront()
    {
        Activate();
        NativeWindow.BringToFront(WindowNative.GetWindowHandle(this));
    }

    private void CenterWindow(bool sizeOnOpen)
    {
        var scale = Root.XamlRoot.RasterizationScale;
        var size = AppWindow.Size;
        AppWindow.MoveAndResize(OwnedWindow.CenterOn(AppWindow,
            sizeOnOpen ? (int)Math.Round(InitialWidthDip * scale) : size.Width,
            sizeOnOpen ? (int)Math.Round(InitialHeightDip * scale) : size.Height));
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
        var scale = Root.XamlRoot.RasterizationScale;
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
            // Clicking the background keeps keyboard navigation working.
            FocusFilterOrGrid();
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

            if (_pressedButton is ShortcutTile tile && CanReorder)
            {
                // Dragging a tile rearranges shortcuts instead of moving the window.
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

    private IReadOnlyList<TrayMenuItem?> CreateMenuItems(bool fromTray = false)
    {
        Action Command(Action action) => fromTray ? () =>
        {
            ShowLauncher();
            action();
        } : action;

        return
        [
            new("Add shortcut", Command(AddShortcut), _configuration is not null && !_editing),
            null,
            new(SettingsMenuText, Command(OpenSettings), _configuration is not null && !_editing),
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
            if (item.Text == SettingsMenuText)
            {
                // Handled by the launcher's key handling; shown here so the shortcut can be discovered.
                entry.KeyboardAcceleratorTextOverride = SettingsShortcutText;
            }

            entry.Click += (_, _) => item.Invoke();
            menu.Items.Add(entry);
        }
    }

    private void EnsureTrayIcon()
    {
        if (_tray is not null || NotificationAreaIcon.TryCreate(Title) is not { } tray)
        {
            return;
        }

        _tray = tray;
        tray.OpenRequested += () => DispatcherQueue.TryEnqueue(ShowLauncher);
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
            tray.ShowMenu([new("Open Quick Action Menu", ShowLauncher), null, .. CreateMenuItems(fromTray: true)], x, y);
        }
    }

    private void ShowLauncher()
    {
        if (_closed)
        {
            return;
        }

        var wasHidden = !AppWindow.IsVisible;
        if (wasHidden)
        {
            CenterWindow(sizeOnOpen: false);
            AppWindow.Show();
        }

        BringToFront();
        if (wasHidden && !_editing)
        {
            FocusFilterOrGrid();
        }
    }

    private void OnMinimiseClick(object sender, RoutedEventArgs args)
    {
        EnsureTrayIcon();
        if (_tray is not null)
        {
            UpdateStatus();
            AppWindow.Hide();
        }
        else
        {
            Status.Text = "The notification area is unavailable.";
            Status.Visibility = Visibility.Visible;
        }
    }

    private async void OnThemeClick(object sender, RoutedEventArgs args)
    {
        ApplyTheme(_theme switch
        {
            ThemePreference.Auto => ThemePreference.Light,
            ThemePreference.Light => ThemePreference.Dark,
            _ => ThemePreference.Auto,
        });
        await SaveThemeAsync();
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

    /// <summary>Saves the theme to settings.json; quick repeated clicks save once the running save finishes.</summary>
    private async Task SaveThemeAsync()
    {
        if (_savingTheme)
        {
            return;
        }

        _savingTheme = true;
        try
        {
            while (!_closed && _configuration is { } configuration && configuration.Theme != _theme)
            {
                var theme = _theme;
                var draft = configuration with { Theme = theme };
                string revision;
                try
                {
                    revision = await Task.Run(() => ConfigurationDocuments.SaveSettingsAsync(_configurationDirectory, draft, CancellationToken.None));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException
                    or InvalidDataException)
                {
                    _settingsError = exception is InvalidDataException
                        ? exception.Message
                        : "The theme could not be saved to settings.json.";
                    UpdateStatus();
                    return;
                }

                if (_settingsError is not null)
                {
                    _settingsError = null;
                    UpdateStatus();
                }

                _configuration = _configuration! with { Theme = theme, SettingsRevision = revision };
            }
        }
        finally
        {
            _savingTheme = false;
        }
    }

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
            AppWindow.Hide();
        }
        else
        {
            Close();
        }
    }

    private void Exit()
    {
        _exiting = true;
        _modal?.Close();
        Close();
    }
}
