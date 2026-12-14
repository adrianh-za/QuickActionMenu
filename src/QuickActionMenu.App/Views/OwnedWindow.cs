using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using QuickActionMenu.Windows;
using Windows.Graphics;
using WinRT.Interop;

namespace QuickActionMenu.App.Views;

/// <summary>Turns a window into a floating modal tool window owned by the launcher.</summary>
internal static class OwnedWindow
{
    /// <summary>
    /// Owns <paramref name="window"/> by <paramref name="owner"/>, disables the owner until it closes, matches its theme to the
    /// owner's and centres it on the owner's display.
    /// </summary>
    public static void Configure(Window window, Window owner, FrameworkElement root, int widthDip, int heightDip, bool resizable)
    {
        var ownerHandle = WindowNative.GetWindowHandle(owner);
        NativeWindow.SetOwner(WindowNative.GetWindowHandle(window), ownerHandle);
        var presenter = OverlappedPresenter.CreateForDialog();
        presenter.IsResizable = resizable;
        presenter.IsMinimizable = false;
        presenter.IsMaximizable = false;
        window.AppWindow.SetPresenter(presenter);
        window.AppWindow.IsShownInSwitchers = false;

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

        var scale = owner.Content.XamlRoot?.RasterizationScale ?? 1;
        window.AppWindow.MoveAndResize(CenterOn(owner.AppWindow, (int)Math.Round(widthDip * scale), (int)Math.Round(heightDip * scale)));

        // Modal: the owner ignores input until this window closes. Re-enable the owner before activating it, otherwise
        // Windows hands activation to whatever window was behind it.
        NativeWindow.SetEnabled(ownerHandle, false);
        window.Closed += (_, _) =>
        {
            NativeWindow.SetEnabled(ownerHandle, true);
            owner.Activate();
        };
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
