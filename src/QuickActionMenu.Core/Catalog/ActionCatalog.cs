using System.Collections.Immutable;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Groups;

namespace QuickActionMenu.Core.Catalog;

/// <summary>
/// Immutable snapshot of groups and their actions, persisted together in <c>actions.json</c> (spec §4.3, §6.3).
/// </summary>
/// <remarks>
/// Lookups tolerate invalid input (duplicate IDs keep the first occurrence) so a snapshot can always be
/// projected; use <see cref="CatalogValidator"/> to report problems before accepting a candidate snapshot.
/// </remarks>
public sealed class ActionCatalog
{
    private readonly Dictionary<Guid, ActionGroup> _groupsById = [];
    private readonly Dictionary<Guid, int> _groupIndexById = [];
    private readonly Dictionary<Guid, ImmutableArray<ActionDefinition>> _actionsByGroup;

    public ActionCatalog(IEnumerable<ActionGroup> groups, IEnumerable<ActionDefinition> actions)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(actions);

        Groups = [.. groups.OrderBy(static g => g.Order).ThenBy(static g => g.Id)];
        Actions = [.. actions];

        for (var i = 0; i < Groups.Length; i++)
        {
            var group = Groups[i];
            if (_groupsById.TryAdd(group.Id, group))
            {
                _groupIndexById[group.Id] = i;
            }
        }

        _actionsByGroup = Actions
            .GroupBy(static a => a.GroupId)
            .ToDictionary(static g => g.Key, static g => g.ToImmutableArray());
    }

    /// <summary>An empty catalog with no groups and no actions.</summary>
    public static ActionCatalog Empty { get; } = new([], []);

    /// <summary>Groups in tab order (by <see cref="ActionGroup.Order"/>, then ID for determinism).</summary>
    public ImmutableArray<ActionGroup> Groups { get; }

    /// <summary>All actions, in persisted order.</summary>
    public ImmutableArray<ActionDefinition> Actions { get; }

    public ActionGroup? FindGroup(Guid groupId) => _groupsById.GetValueOrDefault(groupId);

    /// <summary>Zero-based tab position of a group, or -1 when the group does not exist.</summary>
    public int GetGroupIndex(Guid groupId) => _groupIndexById.TryGetValue(groupId, out var index) ? index : -1;

    /// <summary>All actions in a group (enabled and disabled), unordered.</summary>
    public ImmutableArray<ActionDefinition> GetActionsInGroup(Guid groupId) =>
        _actionsByGroup.TryGetValue(groupId, out var actions) ? actions : [];

    /// <summary>
    /// Resolves the group to display: the preferred group if it exists, otherwise the default group,
    /// otherwise the first group in tab order (spec QAM-017). Returns <see langword="null"/> when there are no groups.
    /// </summary>
    public ActionGroup? ResolveGroup(Guid? preferredGroupId, Guid? defaultGroupId)
    {
        if (preferredGroupId is { } preferred && FindGroup(preferred) is { } preferredGroup)
        {
            return preferredGroup;
        }

        if (defaultGroupId is { } fallback && FindGroup(fallback) is { } defaultGroup)
        {
            return defaultGroup;
        }

        return Groups.IsEmpty ? null : Groups[0];
    }

    /// <summary>
    /// Returns this catalog, or a copy containing a single new group when there are no groups.
    /// At least one group must always exist (spec QAM-017).
    /// </summary>
    public ActionCatalog EnsureAtLeastOneGroup(Guid newGroupId, string newGroupName) =>
        Groups.IsEmpty ? new ActionCatalog([new ActionGroup(newGroupId, newGroupName, 0)], Actions) : this;
}
