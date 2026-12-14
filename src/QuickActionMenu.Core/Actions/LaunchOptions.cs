namespace QuickActionMenu.Core.Actions;

/// <summary>
/// Preferred window state for a launched target, where the target respects it (spec QAM-005).
/// </summary>
public enum LaunchWindowState
{
    Normal,
    Minimized,
    Maximized,
}

/// <summary>
/// How an action is launched.
/// </summary>
/// <param name="WindowState">Preferred initial window state.</param>
/// <param name="RunAsAdministrator">Request elevation through UAC; never elevates silently.</param>
public sealed record LaunchOptions(LaunchWindowState WindowState = LaunchWindowState.Normal, bool RunAsAdministrator = false)
{
    /// <summary>Normal window, no elevation.</summary>
    public static LaunchOptions Default { get; } = new();
}
