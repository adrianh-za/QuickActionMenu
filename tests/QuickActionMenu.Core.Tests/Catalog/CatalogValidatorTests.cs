using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Catalog;
using QuickActionMenu.Core.Groups;
using static QuickActionMenu.Core.Tests.TestData;

namespace QuickActionMenu.Core.Tests.Catalog;

public sealed class CatalogValidatorTests
{
    private static readonly ActionGroup ValidGroup = Group("Development", 0);

    private static CatalogIssueKind[] Kinds(ActionCatalog catalog) =>
        [.. CatalogValidator.Validate(catalog).Select(static i => i.Kind)];

    [Fact]
    public void Validate_ValidCatalog_NoIssues()
    {
        var catalog = new ActionCatalog([ValidGroup], [Action("Rider", ValidGroup.Id), Action("Docker", ValidGroup.Id, 1)]);

        Assert.Empty(CatalogValidator.Validate(catalog));
    }

    [Fact]
    public void Validate_NoGroups_ReportsNoGroups()
    {
        Assert.Equal([CatalogIssueKind.NoGroups], Kinds(ActionCatalog.Empty));
    }

    [Fact]
    public void Validate_DuplicateGroupId_Reported()
    {
        var duplicate = ValidGroup with { Name = "Copy", Order = 1 };

        Assert.Equal([CatalogIssueKind.DuplicateGroupId], Kinds(new ActionCatalog([ValidGroup, duplicate], [])));
    }

    [Fact]
    public void Validate_NegativeGroupOrder_Reported()
    {
        Assert.Equal([CatalogIssueKind.NegativeGroupOrder], Kinds(new ActionCatalog([Group("G", -1)], [])));
    }

    [Fact]
    public void Validate_DuplicateActionId_Reported()
    {
        var action = Action("Rider", ValidGroup.Id);
        var issues = CatalogValidator.Validate(new ActionCatalog([ValidGroup], [action, action with { ManualOrder = 1 }]));

        var issue = Assert.Single(issues);
        Assert.Equal(new CatalogIssue(CatalogIssueKind.DuplicateActionId, action.Id), issue);
    }

    [Fact]
    public void Validate_UnknownGroupReference_Reported()
    {
        var catalog = new ActionCatalog([ValidGroup], [Action("Rider", Guid.NewGuid())]);

        Assert.Equal([CatalogIssueKind.UnknownGroupReference], Kinds(catalog));
    }

    [Fact]
    public void Validate_NegativeManualOrder_Reported()
    {
        var catalog = new ActionCatalog([ValidGroup], [Action("Rider", ValidGroup.Id, -1)]);

        Assert.Equal([CatalogIssueKind.NegativeManualOrder], Kinds(catalog));
    }

    [Fact]
    public void Validate_MissingNameAndTarget_Reported()
    {
        var action = Action("Rider", ValidGroup.Id) with { OriginalName = " ", Target = "" };

        Assert.Equal(
            [CatalogIssueKind.MissingOriginalName, CatalogIssueKind.MissingTarget],
            Kinds(new ActionCatalog([ValidGroup], [action])));
    }

    [Fact]
    public void Validate_DuplicateCellInSameGroup_Reported()
    {
        var cell = new GridCell(0, 1);
        var catalog = new ActionCatalog(
            [ValidGroup],
            [Action("A", ValidGroup.Id) with { Cell = cell }, Action("B", ValidGroup.Id, 1) with { Cell = cell }]);

        Assert.Equal([CatalogIssueKind.DuplicateCell], Kinds(catalog));
    }

    [Fact]
    public void Validate_SameCellInDifferentGroups_NoIssues()
    {
        var other = Group("Other", 1);
        var cell = new GridCell(0, 1);
        var catalog = new ActionCatalog(
            [ValidGroup, other],
            [Action("A", ValidGroup.Id) with { Cell = cell }, Action("B", other.Id) with { Cell = cell }]);

        Assert.Empty(CatalogValidator.Validate(catalog));
    }

    [Fact]
    public void Validate_NegativeCell_Reported()
    {
        var catalog = new ActionCatalog([ValidGroup], [Action("A", ValidGroup.Id) with { Cell = new GridCell(-1, 0) }]);

        Assert.Equal([CatalogIssueKind.NegativeCell], Kinds(catalog));
    }
}
