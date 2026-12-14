using System.Collections.Immutable;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Catalog;
using QuickActionMenu.Core.Filtering;
using QuickActionMenu.Core.Sorting;

namespace QuickActionMenu.Core.Projection;

/// <summary>
/// The visible popup content for a given group, query and search scope.
/// </summary>
/// <param name="ActiveGroupId">
/// The resolved active group. Unchanged during combined search so clearing the query restores it.
/// <see langword="null"/> only when the catalog has no groups.
/// </param>
/// <param name="IsFiltering">Whether a non-whitespace query is being applied.</param>
/// <param name="IsCombinedSearch">Whether results come from all groups in a single grid with tabs hidden.</param>
/// <param name="ShowTabs">Whether the tab strip is visible.</param>
/// <param name="Items">Visible actions in display order.</param>
public sealed record ActionProjectionResult(
    Guid? ActiveGroupId,
    bool IsFiltering,
    bool IsCombinedSearch,
    bool ShowTabs,
    ImmutableArray<ActionDefinition> Items)
{
    /// <summary>Whether to display the no-results message (execution is disabled).</summary>
    public bool HasNoResults => IsFiltering && Items.IsEmpty;
}

/// <summary>
/// Pure projection from an immutable catalog to visible popup content (spec QAM-010, QAM-017, §4.3).
/// Never alters saved group membership, manual order or cell positions.
/// </summary>
public static class ActionProjection
{
    /// <summary>
    /// Projects the catalog.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Disabled actions and actions referencing a missing group are never shown.</item>
    /// <item>Empty or whitespace query: the active group in its configured arrangement.</item>
    /// <item>Query with current-group scope: matches from the active group; tabs stay visible.</item>
    /// <item>
    /// Query with all-groups scope: matches from every group in one grid with tabs hidden, ranked by match,
    /// then group order, then configured within-group order. Distinct actions are never deduplicated.
    /// </item>
    /// </list>
    /// </remarks>
    public static ActionProjectionResult Project(
        ActionCatalog catalog,
        PopupOptions options,
        Guid? activeGroupId,
        string? query,
        bool searchAllGroups)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(options);

        var activeGroup = catalog.ResolveGroup(activeGroupId, options.DefaultGroupId);
        var isFiltering = options.IsFilterEnabled && !string.IsNullOrWhiteSpace(query);
        var isCombined = isFiltering && searchAllGroups;
        var showTabs = !isCombined && !(options.HideTabsWhenSingleGroup && catalog.Groups.Length <= 1);

        if (activeGroup is null)
        {
            return new ActionProjectionResult(null, isFiltering, isCombined, showTabs, []);
        }

        var comparer = ActionOrdering.CreateComparer(options.Sort);

        if (!isFiltering)
        {
            var arranged = EnabledActions(catalog, activeGroup.Id).Order(comparer).ToImmutableArray();
            return new ActionProjectionResult(activeGroup.Id, false, false, showTabs, arranged);
        }

        var groupIds = isCombined
            ? catalog.Groups.Select(static g => g.Id).Distinct()
            : [activeGroup.Id];

        var matches = new List<RankedAction>();
        var groupIndex = 0;
        foreach (var groupId in groupIds)
        {
            var orderIndex = 0;
            foreach (var action in EnabledActions(catalog, groupId).Order(comparer))
            {
                if (ActionMatcher.Match(action, query!, options.FuzzyEnabled) is { } match)
                {
                    matches.Add(new RankedAction(action, match, groupIndex, orderIndex));
                }

                orderIndex++;
            }

            groupIndex++;
        }

        matches.Sort(RankedAction.Compare);
        var items = matches.Select(static m => m.Action).ToImmutableArray();
        return new ActionProjectionResult(activeGroup.Id, true, isCombined, showTabs, items);
    }

    private static IEnumerable<ActionDefinition> EnabledActions(ActionCatalog catalog, Guid groupId) =>
        catalog.GetActionsInGroup(groupId).Where(static a => a.Enabled);

    private readonly record struct RankedAction(ActionDefinition Action, MatchResult Match, int GroupIndex, int OrderIndex)
    {
        public static int Compare(RankedAction x, RankedAction y)
        {
            var result = x.Match.CompareTo(y.Match);
            if (result != 0)
            {
                return result;
            }

            result = x.GroupIndex.CompareTo(y.GroupIndex);
            if (result != 0)
            {
                return result;
            }

            result = x.OrderIndex.CompareTo(y.OrderIndex);
            return result != 0 ? result : x.Action.Id.CompareTo(y.Action.Id);
        }
    }
}
