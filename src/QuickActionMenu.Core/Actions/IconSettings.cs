namespace QuickActionMenu.Core.Actions;

/// <summary>
/// The two mutually exclusive icon modes in Shortcut properties (spec QAM-007).
/// </summary>
public enum IconMode
{
    /// <summary>Use the icon of the action target.</summary>
    Default,

    /// <summary>Use a user-selected image or embedded icon resource.</summary>
    Custom,
}

/// <summary>
/// A user-selected custom icon source.
/// </summary>
/// <param name="Path">Image, icon, shortcut, EXE or DLL path; may be relative to the configuration root.</param>
/// <param name="ResourceIndex">Embedded icon resource ID/index for EXE/DLL sources; otherwise <see langword="null"/>.</param>
public sealed record IconSource(string Path, int? ResourceIndex = null);

/// <summary>
/// Icon configuration for an action (spec QAM-007, §5.4).
/// </summary>
/// <param name="Mode">Selected icon mode.</param>
/// <param name="RefreshOnStartup">
/// Re-extract the default icon once per QAM startup. Only effective in <see cref="IconMode.Default"/>,
/// but retained when switching modes.
/// </param>
/// <param name="CustomSource">Previously selected custom source; retained while in default mode.</param>
/// <param name="AssetPath">Portable original asset beneath <c>icons/</c>, relative to the configuration root.</param>
/// <param name="CachePath">Optimised PNG beneath <c>icon-cache/</c>, relative to the configuration root.</param>
public sealed record IconSettings(
    IconMode Mode = IconMode.Default,
    bool RefreshOnStartup = true,
    IconSource? CustomSource = null,
    string? AssetPath = null,
    string? CachePath = null)
{
    /// <summary>Default mode with startup refresh enabled and no cache yet.</summary>
    public static IconSettings Default { get; } = new();

    /// <summary>Whether the default icon should be re-extracted on this QAM startup.</summary>
    public bool ShouldRefreshOnStartup => Mode == IconMode.Default && RefreshOnStartup;
}
