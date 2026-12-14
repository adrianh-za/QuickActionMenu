using System.Collections.Immutable;

namespace QuickActionMenu.Core.Actions;

/// <summary>
/// A fixed cell position within a group's grid, used by fixed-cell manual layout (spec QAM-003, QAM-008).
/// </summary>
public readonly record struct GridCell(int Row, int Column);

/// <summary>
/// An immutable, user-defined action (spec QAM-006, §6.3).
/// </summary>
public sealed record ActionDefinition
{
    /// <summary>Stable internal identifier; preserved when moving between groups.</summary>
    public required Guid Id { get; init; }

    /// <summary>The group this action belongs to. Each action belongs to exactly one group.</summary>
    public required Guid GroupId { get; init; }

    public required ActionType Type { get; init; }

    /// <summary>The name inferred when the action was created; restorable independently of the display name.</summary>
    public required string OriginalName { get; init; }

    /// <summary>Optional user-edited display name.</summary>
    public string? DisplayName { get; init; }

    /// <summary>Path, URL, URI or AUMID, depending on <see cref="Type"/>.</summary>
    public required string Target { get; init; }

    public ImmutableArray<string> Arguments { get; init; } = [];

    public string? WorkingDirectory { get; init; }

    public bool Enabled { get; init; } = true;

    public LaunchOptions LaunchOptions { get; init; } = LaunchOptions.Default;

    public IconSettings Icon { get; init; } = IconSettings.Default;

    /// <summary>Group-relative manual order. Never changed by automatic sorting or filtering.</summary>
    public int ManualOrder { get; init; }

    /// <summary>Group-relative fixed cell for fixed-cell manual layout; <see langword="null"/> in compact layout.</summary>
    public GridCell? Cell { get; init; }

    /// <summary>The display name, falling back to the original name when no custom name is set.</summary>
    public string EffectiveName => string.IsNullOrWhiteSpace(DisplayName) ? OriginalName : DisplayName;
}
