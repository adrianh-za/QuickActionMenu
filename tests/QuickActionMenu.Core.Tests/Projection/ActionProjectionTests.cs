using QuickActionMenu.Core.Catalog;
using QuickActionMenu.Core.Projection;
using QuickActionMenu.Core.Sorting;
using static QuickActionMenu.Core.Tests.TestData;

namespace QuickActionMenu.Core.Tests.Projection;

public sealed class ActionProjectionTests
{
    private readonly ActionCatalog _catalog = new(
    [
        Action("Rider", 1),
        Action("Terminal", 0),
        Action("Docker", 2),
        Action("Hidden Term", 3, enabled: false),
        Action("Windows Terminal", 4),
        Action("Notepad", 5),
    ]);

    private ActionProjectionResult Project(string? query, PopupOptions? options = null) =>
        ActionProjection.Project(_catalog, options ?? PopupOptions.Default, query);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Project_EmptyOrWhitespaceQuery_ShowsEveryEnabledActionInArrangement(string? query)
    {
        var result = Project(query);

        Assert.False(result.IsFiltering);
        Assert.False(result.HasNoResults);
        Assert.Equal(["Terminal", "Rider", "Docker", "Windows Terminal", "Notepad"], Names(result.Items));
    }

    [Fact]
    public void Project_Query_FiltersEveryAction()
    {
        var result = Project("term");

        Assert.True(result.IsFiltering);
        Assert.Equal(["Terminal", "Windows Terminal"], Names(result.Items));
    }

    [Fact]
    public void Project_NoMatches_HasNoResults()
    {
        var result = Project("zzz");

        Assert.True(result.HasNoResults);
        Assert.Empty(result.Items);
    }

    [Fact]
    public void Project_DisabledAction_NeverShown()
    {
        Assert.DoesNotContain("Hidden Term", Names(Project(null).Items));
        Assert.DoesNotContain("Hidden Term", Names(Project("hidden").Items));
    }

    [Fact]
    public void Project_EqualScores_OrderedByConfiguredOrder()
    {
        var catalog = new ActionCatalog([Action("Tool Two", 2), Action("Tool Zed", 1), Action("Tool One", 0)]);

        var result = ActionProjection.Project(catalog, PopupOptions.Default, "tool");

        Assert.Equal(["Tool One", "Tool Zed", "Tool Two"], Names(result.Items));
    }

    [Fact]
    public void Project_Query_RanksExactPrefixSubstringFuzzy()
    {
        var catalog = new ActionCatalog(
        [
            Action("Code Insiders Editor", 0), // prefix
            Action("Visual Studio Code", 1),   // substring
            Action("Codex", 2),                // prefix
            Action("Code", 3),                 // exact
            Action("Cloud Deployer", 4),       // fuzzy: C-o-D-e
        ]);

        var result = ActionProjection.Project(catalog, PopupOptions.Default, "code");

        Assert.Equal(["Code", "Code Insiders Editor", "Codex", "Visual Studio Code", "Cloud Deployer"], Names(result.Items));
    }

    [Fact]
    public void Project_AutomaticSort_Applies()
    {
        var options = PopupOptions.Default with { Sort = new SortOptions(SortMode.Ascending) };

        var result = Project(null, options);

        Assert.Equal(["Docker", "Notepad", "Rider", "Terminal", "Windows Terminal"], Names(result.Items));
    }

    [Fact]
    public void Project_FilterDisabled_IgnoresQuery()
    {
        var options = PopupOptions.Default with { FilterVisibility = FilterVisibility.Disabled };

        var result = Project("term", options);

        Assert.False(result.IsFiltering);
        Assert.Equal(5, result.Items.Length);
    }

    [Fact]
    public void Project_EmptyCatalog_EmptyResult()
    {
        Assert.Empty(ActionProjection.Project(ActionCatalog.Empty, PopupOptions.Default, "x").Items);
    }

    [Fact]
    public void Project_DistinctActionsWithSameName_NotDeduplicated()
    {
        var catalog = new ActionCatalog([Action("Rider", 0), Action("Rider", 1)]);

        Assert.Equal(2, ActionProjection.Project(catalog, PopupOptions.Default, "rider").Items.Length);
    }

    [Fact]
    public void Project_Query_DoesNotMutateManualOrder()
    {
        var before = _catalog.Actions.Select(static a => (a.Id, a.ManualOrder)).ToList();

        _ = Project("e");

        Assert.Equal(before, _catalog.Actions.Select(static a => (a.Id, a.ManualOrder)));
    }
}
