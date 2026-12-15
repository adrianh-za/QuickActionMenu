using System.Runtime.InteropServices;

namespace QuickActionMenu.Windows;

/// <summary>
/// Makes the process's Win32 popup menus, such as the notification-area menu, follow the app's light or dark theme.
/// </summary>
/// <remarks>
/// Windows has no public API for dark Win32 menus. This uses the <c>uxtheme.dll</c> exports that Explorer, Notepad and
/// other inbox apps use: ordinal 135 (<c>SetPreferredAppMode</c>, stable since Windows 10 1903) and 136
/// (<c>FlushMenuThemes</c>). The app requires Windows 11, where both exist. If they are ever missing, menus stay in the
/// system default light theme. See ADR 0004.
/// </remarks>
public static class MenuTheme
{
    private const int ForceDark = 2;
    private const int ForceLight = 3;
    private static bool s_unavailable;

    /// <summary>Draws menus shown after this call in the dark or light theme.</summary>
    public static void Apply(bool dark)
    {
        if (s_unavailable)
        {
            return;
        }

        try
        {
            _ = SetPreferredAppMode(dark ? ForceDark : ForceLight);
            FlushMenuThemes();
        }
        catch (Exception exception) when (exception is EntryPointNotFoundException or DllNotFoundException)
        {
            s_unavailable = true;
        }
    }

    [DllImport("uxtheme.dll", EntryPoint = "#135")]
    private static extern int SetPreferredAppMode(int mode);

    [DllImport("uxtheme.dll", EntryPoint = "#136")]
    private static extern void FlushMenuThemes();
}
