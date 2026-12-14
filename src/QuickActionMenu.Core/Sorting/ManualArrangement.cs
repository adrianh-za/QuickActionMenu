using System.Collections.Immutable;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Catalog;

namespace QuickActionMenu.Core.Sorting;

/// <summary>
/// Drag-and-drop reordering in manual mode (spec QAM-008, compact arrangement). Only used while the arrangement is
/// manual; automatic sorting never writes manual order.
/// </summary>
public static class ManualArrangement
{
    /// <summary>
    /// Moves an action next to a target action: after it when moving forward in the visible order, before it when
    /// moving backward. All actions, including disabled ones, are renumbered 0..n-1 in their existing manual order.
    /// </summary>
    /// <param name="catalog">Current catalog.</param>
    /// <param name="movedId">The dragged action.</param>
    /// <param name="targetId">The action it was dropped on.</param>
    /// <param name="placeAfter">Place after the target rather than before it.</param>
    /// <returns>The actions whose manual order changed; empty when nothing moved.</returns>
    public static ImmutableArray<ActionDefinition> Move(ActionCatalog catalog, Guid movedId, Guid targetId, bool placeAfter)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var moved = catalog.Actions.FirstOrDefault(action => action.Id == movedId);
        if (moved is null || movedId == targetId || catalog.Actions.All(action => action.Id != targetId))
        {
            return [];
        }

        var comparer = ActionOrdering.CreateComparer(SortOptions.Default);
        var order = catalog.Actions.Where(action => action.Id != movedId).Order(comparer).ToList();
        var index = order.FindIndex(action => action.Id == targetId) + (placeAfter ? 1 : 0);
        order.Insert(index, moved);

        var changed = ImmutableArray.CreateBuilder<ActionDefinition>();
        for (var position = 0; position < order.Count; position++)
        {
            var action = order[position];
            if (action.ManualOrder != position)
            {
                changed.Add(action with { ManualOrder = position, Cell = action.Id == movedId ? null : action.Cell });
            }
        }

        return changed.ToImmutable();
    }
}
