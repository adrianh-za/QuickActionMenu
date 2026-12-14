using System.Collections.Immutable;
using QuickActionMenu.Core.Actions;

namespace QuickActionMenu.Core.Catalog;

/// <summary>
/// Immutable snapshot of the configured actions, persisted in <c>actions.json</c> (spec §6.3).
/// </summary>
/// <remarks>
/// The snapshot tolerates invalid input so it can always be projected; use <see cref="CatalogValidator"/> to report
/// problems before accepting a candidate snapshot.
/// </remarks>
public sealed class ActionCatalog
{
    public ActionCatalog(IEnumerable<ActionDefinition> actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        Actions = [.. actions];
    }

    /// <summary>An empty catalog with no actions.</summary>
    public static ActionCatalog Empty { get; } = new([]);

    /// <summary>All actions, in persisted order.</summary>
    public ImmutableArray<ActionDefinition> Actions { get; }

    /// <summary>
    /// Returns a catalog in which each fixed cell is held by at most one action: the first in persisted order keeps it
    /// and later ones fall back to compact placement (no cell). Catalogs from grouped builds could repeat a cell in
    /// different groups, which was valid then; with one grid those repeats cannot all be honoured, but they must not
    /// stop the catalog loading. Returns this instance when there is nothing to release.
    /// </summary>
    public ActionCatalog WithoutDuplicateCells()
    {
        var taken = new HashSet<GridCell>();
        var builder = ImmutableArray.CreateBuilder<ActionDefinition>(Actions.Length);
        var changed = false;
        foreach (var action in Actions)
        {
            // Negative cells are left for the validator to report.
            if (action.Cell is { Row: >= 0, Column: >= 0 } cell && !taken.Add(cell))
            {
                builder.Add(action with { Cell = null });
                changed = true;
            }
            else
            {
                builder.Add(action);
            }
        }

        return changed ? new ActionCatalog(builder.MoveToImmutable()) : this;
    }
}
