using System.Collections.Immutable;
using QuickActionMenu.Core.Actions;

namespace QuickActionMenu.Core.Catalog;

/// <summary>
/// Kinds of structural problem in an <see cref="ActionCatalog"/> (spec §6.3).
/// </summary>
public enum CatalogIssueKind
{
    DuplicateActionId,
    NegativeManualOrder,
    NegativeCell,
    DuplicateCell,
    MissingOriginalName,
    MissingTarget,
}

/// <summary>
/// A single validation problem.
/// </summary>
/// <param name="Kind">The problem category.</param>
/// <param name="SubjectId">ID of the offending action, when applicable.</param>
public sealed record CatalogIssue(CatalogIssueKind Kind, Guid? SubjectId = null);

/// <summary>
/// Validates the structural integrity of a catalog before it replaces the current snapshot.
/// </summary>
public static class CatalogValidator
{
    public static ImmutableArray<CatalogIssue> Validate(ActionCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var issues = ImmutableArray.CreateBuilder<CatalogIssue>();
        var actionIds = new HashSet<Guid>();
        var cells = new HashSet<GridCell>();
        foreach (var action in catalog.Actions)
        {
            ValidateAction(action, actionIds, cells, issues);
        }

        return issues.ToImmutable();
    }

    private static void ValidateAction(
        ActionDefinition action,
        HashSet<Guid> actionIds,
        HashSet<GridCell> cells,
        ImmutableArray<CatalogIssue>.Builder issues)
    {
        if (!actionIds.Add(action.Id))
        {
            issues.Add(new CatalogIssue(CatalogIssueKind.DuplicateActionId, action.Id));
        }

        if (action.ManualOrder < 0)
        {
            issues.Add(new CatalogIssue(CatalogIssueKind.NegativeManualOrder, action.Id));
        }

        if (string.IsNullOrWhiteSpace(action.OriginalName))
        {
            issues.Add(new CatalogIssue(CatalogIssueKind.MissingOriginalName, action.Id));
        }

        if (string.IsNullOrWhiteSpace(action.Target))
        {
            issues.Add(new CatalogIssue(CatalogIssueKind.MissingTarget, action.Id));
        }

        if (action.Cell is { } cell)
        {
            if (cell.Row < 0 || cell.Column < 0)
            {
                issues.Add(new CatalogIssue(CatalogIssueKind.NegativeCell, action.Id));
            }
            else if (!cells.Add(cell))
            {
                issues.Add(new CatalogIssue(CatalogIssueKind.DuplicateCell, action.Id));
            }
        }
    }
}
