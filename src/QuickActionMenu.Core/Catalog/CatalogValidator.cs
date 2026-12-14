using System.Collections.Immutable;
using QuickActionMenu.Core.Actions;

namespace QuickActionMenu.Core.Catalog;

/// <summary>
/// Kinds of structural problem in an <see cref="ActionCatalog"/> (spec §6.3 group schema rules).
/// </summary>
public enum CatalogIssueKind
{
    NoGroups,
    DuplicateGroupId,
    NegativeGroupOrder,
    DuplicateActionId,
    UnknownGroupReference,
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
/// <param name="SubjectId">ID of the offending group or action, when applicable.</param>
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

        if (catalog.Groups.IsEmpty)
        {
            issues.Add(new CatalogIssue(CatalogIssueKind.NoGroups));
        }

        var groupIds = new HashSet<Guid>();
        foreach (var group in catalog.Groups)
        {
            if (!groupIds.Add(group.Id))
            {
                issues.Add(new CatalogIssue(CatalogIssueKind.DuplicateGroupId, group.Id));
            }

            if (group.Order < 0)
            {
                issues.Add(new CatalogIssue(CatalogIssueKind.NegativeGroupOrder, group.Id));
            }
        }

        var actionIds = new HashSet<Guid>();
        var cells = new HashSet<(Guid GroupId, GridCell Cell)>();
        foreach (var action in catalog.Actions)
        {
            ValidateAction(action, groupIds, actionIds, cells, issues);
        }

        return issues.ToImmutable();
    }

    private static void ValidateAction(
        ActionDefinition action,
        HashSet<Guid> groupIds,
        HashSet<Guid> actionIds,
        HashSet<(Guid GroupId, GridCell Cell)> cells,
        ImmutableArray<CatalogIssue>.Builder issues)
    {
        if (!actionIds.Add(action.Id))
        {
            issues.Add(new CatalogIssue(CatalogIssueKind.DuplicateActionId, action.Id));
        }

        if (!groupIds.Contains(action.GroupId))
        {
            issues.Add(new CatalogIssue(CatalogIssueKind.UnknownGroupReference, action.Id));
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
            else if (!cells.Add((action.GroupId, cell)))
            {
                issues.Add(new CatalogIssue(CatalogIssueKind.DuplicateCell, action.Id));
            }
        }
    }
}
