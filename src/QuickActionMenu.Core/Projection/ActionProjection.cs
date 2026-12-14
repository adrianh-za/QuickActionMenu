using System.Collections.Immutable;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Catalog;
using QuickActionMenu.Core.Filtering;
using QuickActionMenu.Core.Sorting;

namespace QuickActionMenu.Core.Projection;

/// <summary>
/// The visible popup content for a given query.
/// </summary>
/// <param name="IsFiltering">Whether a non-whitespace query is being applied.</param>
/// <param name="Items">Visible actions in display order.</param>
public sealed record ActionProjectionResult(bool IsFiltering, ImmutableArray<ActionDefinition> Items)
{
    /// <summary>Whether to display the no-results message (execution is disabled).</summary>
    public bool HasNoResults => IsFiltering && Items.IsEmpty;
}

/// <summary>
/// Pure projection from an immutable catalog to visible popup content (spec QAM-010).
/// Never alters saved manual order or cell positions.
/// </summary>
public static class ActionProjection
{
    /// <summary>
    /// Projects the catalog.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Disabled actions are never shown.</item>
    /// <item>Empty or whitespace query: every enabled action in its configured arrangement.</item>
    /// <item>
    /// Otherwise: matching actions ranked by match, then configured order. Distinct actions are never deduplicated.
    /// </item>
    /// </list>
    /// </remarks>
    public static ActionProjectionResult Project(ActionCatalog catalog, PopupOptions options, string? query)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(options);

        var isFiltering = options.IsFilterEnabled && !string.IsNullOrWhiteSpace(query);
        var arranged = catalog.Actions.Where(static a => a.Enabled).Order(ActionOrdering.CreateComparer(options.Sort));
        if (!isFiltering)
        {
            return new ActionProjectionResult(false, [.. arranged]);
        }

        var matches = new List<RankedAction>();
        var orderIndex = 0;
        foreach (var action in arranged)
        {
            if (ActionMatcher.Match(action, query!, options.FuzzyEnabled) is { } match)
            {
                matches.Add(new RankedAction(action, match, orderIndex));
            }

            orderIndex++;
        }

        matches.Sort(RankedAction.Compare);
        return new ActionProjectionResult(true, [.. matches.Select(static m => m.Action)]);
    }

    private readonly record struct RankedAction(ActionDefinition Action, MatchResult Match, int OrderIndex)
    {
        public static int Compare(RankedAction x, RankedAction y)
        {
            var result = x.Match.CompareTo(y.Match);
            return result != 0 ? result : x.OrderIndex.CompareTo(y.OrderIndex);
        }
    }
}
