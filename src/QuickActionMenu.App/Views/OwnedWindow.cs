using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using QuickActionMenu.Windows;
using Windows.Graphics;
using WinRT.Interop;

namespace QuickActionMenu.App.Views;

/// <summary>
/// The opening size of a dialog in device-independent pixels. A dialog with minimum and maximum sizes is resizable within
/// them; without, it has a fixed size.
/// </summary>
internal sealed record DialogSize(int Width, int Height, int? MinimumWidth = null, int? MinimumHeight = null,
    int? MaximumWidth = null, int? MaximumHeight = null)
{
    public bool IsResizable => MinimumWidth is not null;
}

/// <summary>Turns a window into a floating modal tool window owned by the launcher.</summary>
internal static class OwnedWindow
{
    /// <summary>
    /// Owns <paramref name="window"/> by <paramref name="owner"/>, disables the owner until it closes, gives it the app icon,
    /// matches its theme to the owner's and centres it on the owner's display.
    /// </summary>
    public static void Configure(Window window, Window owner, FrameworkElement root, DialogSize size)
    {
        var handle = WindowNative.GetWindowHandle(window);
        var ownerHandle = WindowNative.GetWindowHandle(owner);
        NativeWindow.SetOwner(handle, ownerHandle);
        var presenter = OverlappedPresenter.CreateForDialog();
        presenter.IsResizable = size.IsResizable;
        presenter.IsMinimizable = false;
        presenter.IsMaximizable = false;
        window.AppWindow.SetPresenter(presenter);
        window.AppWindow.IsShownInSwitchers = false;
        UseApplicationIcon(window);
        if (size.IsResizable)
        {
            // The closure keeps the native subclass procedure alive as long as the window.
            var limits = WindowSizeLimits.Attach(handle, size.MinimumWidth!.Value, size.MinimumHeight ?? size.Height,
                size.MaximumWidth ?? int.MaxValue / 4, size.MaximumHeight ?? int.MaxValue / 4);
            window.Closed += (_, _) => limits.Dispose();
        }

        if (owner.Content is FrameworkElement ownerRoot)
        {
            // Follow the owner's theme, including changes while this window is open (Auto following Windows).
            void FollowOwnerTheme(FrameworkElement sender, object args) => root.RequestedTheme = ownerRoot.ActualTheme;

            root.RequestedTheme = ownerRoot.ActualTheme;
            ownerRoot.ActualThemeChanged += FollowOwnerTheme;
            window.Closed += (_, _) => ownerRoot.ActualThemeChanged -= FollowOwnerTheme;
        }

        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            void UpdateTheme() => window.AppWindow.TitleBar.PreferredTheme =
                root.ActualTheme == ElementTheme.Dark ? TitleBarTheme.Dark : TitleBarTheme.Light;

            window.AppWindow.TitleBar.PreferredTheme = TitleBarTheme.UseDefaultAppMode;
            root.Loaded += (_, _) => UpdateTheme();
            root.ActualThemeChanged += (_, _) => UpdateTheme();
        }

        var scale = NativeWindow.GetScale(ownerHandle);
        window.AppWindow.MoveAndResize(CenterOn(owner.AppWindow, (int)Math.Round(size.Width * scale), (int)Math.Round(size.Height * scale)));

        // Modal: the owner ignores input until this window closes. Re-enable the owner before activating it, otherwise
        // Windows hands activation to whatever window was behind it.
        NativeWindow.SetEnabled(ownerHandle, false);
        window.Closed += (_, _) =>
        {
            NativeWindow.SetEnabled(ownerHandle, true);
            // Not when the owner is hidden in the notification area or already closed, for example on Exit: activating it
            // would show the hidden launcher, or act on a closed window.
            if (NativeWindow.IsShown(ownerHandle))
            {
                owner.Activate();
            }
        };
    }

    /// <summary>Shows the app icon in the window's title bar and taskbar entry.</summary>
    public static void UseApplicationIcon(Window window)
    {
        var icon = NativeWindow.LoadApplicationIcon(small: false);
        if (icon != 0)
        {
            window.Closed += (_, _) => NativeWindow.ReleaseApplicationIcon(icon);
            window.AppWindow.SetIcon(Microsoft.UI.Win32Interop.GetIconIdFromIcon(icon));
        }
    }

    /// <summary>A rectangle of the given pixel size, limited to the work area and centred on the display nearest to the window.</summary>
    public static RectInt32 CenterOn(AppWindow window, int width, int height)
    {
        // The work area is in virtual-screen coordinates, so it already includes the display's offset.
        var workArea = DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Nearest).WorkArea;
        width = Math.Min(width, workArea.Width);
        height = Math.Min(height, workArea.Height);
        return new RectInt32(workArea.X + (workArea.Width - width) / 2, workArea.Y + (workArea.Height - height) / 2, width, height);
    }

    /// <summary>Shows the window and brings it to the front.</summary>
    public static void Show(Window window)
    {
        window.Activate();
        NativeWindow.BringToFront(WindowNative.GetWindowHandle(window));
    }
}
