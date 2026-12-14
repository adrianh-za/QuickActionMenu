using QuickActionMenu.Core.Catalog;
using QuickActionMenu.Core.Groups;
using QuickActionMenu.Core.Projection;
using QuickActionMenu.Core.Sorting;
using static QuickActionMenu.Core.Tests.TestData;

namespace QuickActionMenu.Core.Tests.Projection;

public sealed class ActionProjectionTests
{
    private readonly ActionGroup _dev = Group("Development", 0);
    private readonly ActionGroup _tools = Group("Utilities", 1);
    private readonly ActionCatalog _catalog;

    public ActionProjectionTests()
    {
        _catalog = new ActionCatalog(
            [_dev, _tools],
            [
                Action("Rider", _dev.Id, 1),
                Action("Terminal", _dev.Id, 0),
                Action("Docker", _dev.Id, 2),
                Action("Hidden Term", _dev.Id, 3, enabled: false),
                Action("Windows Terminal", _tools.Id, 0),
                Action("Notepad", _tools.Id, 1),
            ]);
    }

    private ActionProjectionResult Project(
        string? query,
        bool searchAllGroups,
        Guid? activeGroupId = null,
        PopupOptions? options = null) =>
        ActionProjection.Project(_catalog, options ?? PopupOptions.Default, activeGroupId ?? _dev.Id, query, searchAllGroups);

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    public void Project_EmptyOrWhitespaceQuery_ShowsActiveGroupArrangementWithTabs(string? query, bool searchAllGroups)
    {
        var result = Project(query, searchAllGroups);

        Assert.False(result.IsFiltering);
        Assert.False(result.IsCombinedSearch);
        Assert.True(result.ShowTabs);
        Assert.False(result.HasNoResults);
        Assert.Equal(_dev.Id, result.ActiveGroupId);
        Assert.Equal(["Terminal", "Rider", "Docker"], Names(result.Items));
    }

    [Fact]
    public void Project_QueryCurrentGroup_FiltersActiveGroupOnlyAndKeepsTabs()
    {
        var result = Project("term", searchAllGroups: false);

        Assert.True(result.IsFiltering);
        Assert.False(result.IsCombinedSearch);
        Assert.True(result.ShowTabs);
        Assert.Equal(["Terminal"], Names(result.Items));
    }

    [Fact]
    public void Project_QueryAllGroups_HidesTabsAndCombinesGroups()
    {
        var result = Project("term", searchAllGroups: true);

        Assert.True(result.IsCombinedSearch);
        Assert.False(result.ShowTabs);
        Assert.Equal(_dev.Id, result.ActiveGroupId);
        Assert.Equal(["Terminal", "Windows Terminal"], Names(result.Items));
    }

    [Fact]
    public void Project_AllGroupsNoMatches_TabsStayHiddenWithNoResults()
    {
        var result = Project("zzz", searchAllGroups: true);

        Assert.False(result.ShowTabs);
        Assert.True(result.HasNoResults);
        Assert.Empty(result.Items);
    }

    [Fact]
    public void Project_DisabledAction_NeverShown()
    {
        Assert.DoesNotContain("Hidden Term", Names(Project(null, false).Items));
        Assert.DoesNotContain("Hidden Term", Names(Project("hidden", true).Items));
    }

    [Fact]
    public void Project_CombinedEqualScores_OrderedByGroupThenConfiguredOrder()
    {
        var a = Group("A", 0);
        var b = Group("B", 1);
        var catalog = new ActionCatalog(
            [b, a],
            [Action("Tool Two", b.Id, 0), Action("Tool Zed", a.Id, 1), Action("Tool One", a.Id, 0)]);

        var result = ActionProjection.Project(catalog, PopupOptions.Default, a.Id, "tool", searchAllGroups: true);

        Assert.Equal(["Tool One", "Tool Zed", "Tool Two"], Names(result.Items));
    }

    [Fact]
    public void Project_Query_RanksExactPrefixSubstringFuzzy()
    {
        var g = Group("G", 0);
        var catalog = new ActionCatalog(
            [g],
            [
                Action("Code Insiders Editor", g.Id, 0), // prefix
                Action("Visual Studio Code", g.Id, 1),   // substring
                Action("Codex", g.Id, 2),                // prefix
                Action("Code", g.Id, 3),                 // exact
                Action("Cloud Deployer", g.Id, 4),       // fuzzy: C-o-D-e
            ]);

        var result = ActionProjection.Project(catalog, PopupOptions.Default, g.Id, "code", searchAllGroups: false);

        Assert.Equal(["Code", "Code Insiders Editor", "Codex", "Visual Studio Code", "Cloud Deployer"], Names(result.Items));
    }

    [Fact]
    public void Project_AutomaticSort_AppliesWithinGroup()
    {
        var options = PopupOptions.Default with { Sort = new SortOptions(SortMode.Ascending) };

        var result = Project(null, false, options: options);

        Assert.Equal(["Docker", "Rider", "Terminal"], Names(result.Items));
    }

    [Fact]
    public void Project_FilterDisabled_IgnoresQueryAndCombinedScope()
    {
        var options = PopupOptions.Default with { FilterVisibility = FilterVisibility.Disabled };

        var result = Project("term", searchAllGroups: true, options: options);

        Assert.False(result.IsFiltering);
        Assert.False(result.IsCombinedSearch);
        Assert.True(result.ShowTabs);
        Assert.Equal(3, result.Items.Length);
    }

    [Fact]
    public void Project_SingleGroupWithHidePreference_HidesTabs()
    {
        var g = Group("Only", 0);
        var catalog = new ActionCatalog([g], [Action("Rider", g.Id)]);

        Assert.False(ActionProjection.Project(catalog, PopupOptions.Default, null, null, false).ShowTabs);

        var keep = PopupOptions.Default with { HideTabsWhenSingleGroup = false };
        Assert.True(ActionProjection.Project(catalog, keep, null, null, false).ShowTabs);
    }

    [Fact]
    public void Project_MissingActiveGroup_FallsBackToDefaultGroup()
    {
        var options = PopupOptions.Default with { DefaultGroupId = _tools.Id };

        var result = Project(null, false, activeGroupId: Guid.NewGuid(), options: options);

        Assert.Equal(_tools.Id, result.ActiveGroupId);
    }

    [Fact]
    public void Project_NoGroups_EmptyResult()
    {
        var result = ActionProjection.Project(ActionCatalog.Empty, PopupOptions.Default, null, "x", true);

        Assert.Null(result.ActiveGroupId);
        Assert.Empty(result.Items);
    }

    [Fact]
    public void Project_DistinctActionsWithSameName_NotDeduplicated()
    {
        var g = Group("G", 0);
        var catalog = new ActionCatalog([g], [Action("Rider", g.Id, 0), Action("Rider", g.Id, 1)]);

        Assert.Equal(2, ActionProjection.Project(catalog, PopupOptions.Default, g.Id, "rider", false).Items.Length);
    }

    [Fact]
    public void Project_Query_DoesNotMutateManualOrder()
    {
        var before = _catalog.Actions.Select(static a => (a.Id, a.ManualOrder, a.GroupId)).ToList();

        _ = Project("e", searchAllGroups: true);

        Assert.Equal(before, _catalog.Actions.Select(static a => (a.Id, a.ManualOrder, a.GroupId)));
    }
}
