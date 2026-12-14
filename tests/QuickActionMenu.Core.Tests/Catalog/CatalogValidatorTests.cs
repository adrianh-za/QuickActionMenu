using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Catalog;
using static QuickActionMenu.Core.Tests.TestData;

namespace QuickActionMenu.Core.Tests.Catalog;

public sealed class CatalogValidatorTests
{
    private static CatalogIssueKind[] Kinds(ActionCatalog catalog) =>
        [.. CatalogValidator.Validate(catalog).Select(static i => i.Kind)];

    [Fact]
    public void Validate_ValidCatalog_NoIssues()
    {
        var catalog = new ActionCatalog([Action("Rider"), Action("Docker", 1)]);

        Assert.Empty(CatalogValidator.Validate(catalog));
    }

    [Fact]
    public void Validate_EmptyCatalog_NoIssues()
    {
        Assert.Empty(CatalogValidator.Validate(ActionCatalog.Empty));
    }

    [Fact]
    public void Validate_DuplicateActionId_Reported()
    {
        var action = Action("Rider");
        var issues = CatalogValidator.Validate(new ActionCatalog([action, action with { ManualOrder = 1 }]));

        var issue = Assert.Single(issues);
        Assert.Equal(new CatalogIssue(CatalogIssueKind.DuplicateActionId, action.Id), issue);
    }

    [Fact]
    public void Validate_NegativeManualOrder_Reported()
    {
        var catalog = new ActionCatalog([Action("Rider", -1)]);

        Assert.Equal([CatalogIssueKind.NegativeManualOrder], Kinds(catalog));
    }

    [Fact]
    public void Validate_MissingNameAndTarget_Reported()
    {
        var action = Action("Rider") with { OriginalName = " ", Target = "" };

        Assert.Equal(
            [CatalogIssueKind.MissingOriginalName, CatalogIssueKind.MissingTarget],
            Kinds(new ActionCatalog([action])));
    }

    [Fact]
    public void Validate_DuplicateCell_Reported()
    {
        var cell = new GridCell(0, 1);
        var catalog = new ActionCatalog([Action("A") with { Cell = cell }, Action("B", 1) with { Cell = cell }]);

        Assert.Equal([CatalogIssueKind.DuplicateCell], Kinds(catalog));
    }

    [Fact]
    public void Validate_NegativeCell_Reported()
    {
        var catalog = new ActionCatalog([Action("A") with { Cell = new GridCell(-1, 0) }]);

        Assert.Equal([CatalogIssueKind.NegativeCell], Kinds(catalog));
    }
}
