using QuickActionMenu.Core.Catalog;
using QuickActionMenu.Core.Groups;
using QuickActionMenu.Core.Navigation;
using QuickActionMenu.Core.Projection;
using static QuickActionMenu.Core.Tests.TestData;

namespace QuickActionMenu.Core.Tests.Projection;

public sealed class PopupSessionTests
{
    private readonly ActionGroup[] _groups = [.. Enumerable.Range(0, 11).Select(static i => Group($"G{i + 1}", i))];
    private readonly ActionCatalog _catalog;

    public PopupSessionTests()
    {
        _catalog = new ActionCatalog(
            _groups,
            [
                Action("Rider", _groups[0].Id, 0),
                Action("Terminal", _groups[0].Id, 1),
                Action("Docker", _groups[0].Id, 2),
                Action("Windows Terminal", _groups[1].Id, 0),
                Action("Notepad", _groups[1].Id, 1),
            ]);
    }

    private PopupSession Open(bool searchAllGroups = false, Guid? preferredGroupId = null) =>
        PopupSession.Open(_catalog, PopupOptions.Default, preferredGroupId, searchAllGroups);

    [Fact]
    public void Open_Default_EmptyQueryFirstItemSelected()
    {
        var session = Open(searchAllGroups: true);

        Assert.Equal(string.Empty, session.Query);
        Assert.True(session.SearchAllGroups);
        Assert.Equal(_groups[0].Id, session.ActiveGroupId);
        Assert.Equal("Rider", session.SelectedAction?.EffectiveName);
    }

    [Fact]
    public void Open_PreferredGroup_UsedWhenPresent()
    {
        Assert.Equal(_groups[1].Id, Open(preferredGroupId: _groups[1].Id).ActiveGroupId);
    }

    [Fact]
    public void WithQuery_SelectsFirstMatch()
    {
        var session = Open().Navigate(GridDirection.Right, columns: 3).WithQuery("dock");

        Assert.Equal(0, session.SelectedIndex);
        Assert.Equal("Docker", session.SelectedAction?.EffectiveName);
    }

    [Fact]
    public void WithQuery_NoMatches_NothingSelected()
    {
        var session = Open().WithQuery("zzz");

        Assert.True(session.Projection.HasNoResults);
        Assert.Null(session.SelectedAction);
        Assert.Equal(-1, session.SelectedIndex);
    }

    [Fact]
    public void ClearingCombinedQuery_RestoresPreviousGroupAndTabs()
    {
        var session = Open(searchAllGroups: true, preferredGroupId: _groups[1].Id).WithQuery("term");
        Assert.True(session.IsCombinedSearch);
        Assert.False(session.ShowTabs);

        session = session.WithQuery(string.Empty);

        Assert.False(session.IsCombinedSearch);
        Assert.True(session.ShowTabs);
        Assert.Equal(_groups[1].Id, session.ActiveGroupId);
        Assert.Equal(["Windows Terminal", "Notepad"], Names(session.Projection.Items));
    }

    [Fact]
    public void UncheckingAllGroupsWhileFiltering_RetainsQueryAndRestoresTabs()
    {
        var session = Open(searchAllGroups: true).WithQuery("term").WithSearchAllGroups(false);

        Assert.Equal("term", session.Query);
        Assert.True(session.ShowTabs);
        Assert.Equal(["Terminal"], Names(session.Projection.Items));
        Assert.Equal(0, session.SelectedIndex);
    }

    [Fact]
    public void CheckingAllGroupsWhileFiltering_SwitchesToCombinedImmediately()
    {
        var session = Open().WithQuery("term").WithSearchAllGroups(true);

        Assert.True(session.IsCombinedSearch);
        Assert.Equal(["Terminal", "Windows Terminal"], Names(session.Projection.Items));
    }

    [Fact]
    public void SelectGroupByNumber_SelectsTabAtPosition()
    {
        var session = Open().SelectGroupByNumber(2);

        Assert.Equal(_groups[1].Id, session.ActiveGroupId);
        Assert.Equal("Windows Terminal", session.SelectedAction?.EffectiveName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void SelectGroupByNumber_OutOfRange_Ignored(int number)
    {
        var session = Open();

        Assert.Same(session, session.SelectGroupByNumber(number));
    }

    [Fact]
    public void SelectGroupByNumber_DuringCombinedSearch_Ignored()
    {
        var session = Open(searchAllGroups: true).WithQuery("term");

        Assert.False(session.CanSwitchGroups);
        Assert.Same(session, session.SelectGroupByNumber(2));
        Assert.Same(session, session.CycleGroup(1));
        Assert.Same(session, session.SelectGroup(_groups[1].Id));
    }

    [Fact]
    public void SelectGroup_WithCurrentGroupQuery_AppliesQueryToNewGroup()
    {
        var session = Open().WithQuery("term").SelectGroup(_groups[1].Id);

        Assert.Equal("term", session.Query);
        Assert.Equal(["Windows Terminal"], Names(session.Projection.Items));
    }

    [Fact]
    public void CycleGroup_ReachesGroupsBeyondNine()
    {
        var session = Open(preferredGroupId: _groups[9].Id).CycleGroup(1);

        Assert.Equal(_groups[10].Id, session.ActiveGroupId);
    }

    [Fact]
    public void CycleGroup_Wraps()
    {
        Assert.Equal(_groups[10].Id, Open().CycleGroup(-1).ActiveGroupId);
        Assert.Equal(_groups[0].Id, Open(preferredGroupId: _groups[10].Id).CycleGroup(1).ActiveGroupId);
    }

    [Fact]
    public void Navigate_MovesSelection()
    {
        var session = Open().Navigate(GridDirection.Right, columns: 2).Navigate(GridDirection.Down, columns: 2);

        Assert.Equal("Docker", session.SelectedAction?.EffectiveName);
    }

    [Fact]
    public void WithSelectedIndex_OutOfRange_Ignored()
    {
        var session = Open();

        Assert.Same(session, session.WithSelectedIndex(99));
        Assert.Equal(2, session.WithSelectedIndex(2).SelectedIndex);
    }

    [Fact]
    public void WithQuery_FilterDisabled_Ignored()
    {
        var options = PopupOptions.Default with { FilterVisibility = FilterVisibility.Disabled };
        var session = PopupSession.Open(_catalog, options, null, searchAllGroups: true);

        Assert.Same(session, session.WithQuery("term"));
        Assert.True(session.SearchAllGroups);
        Assert.False(session.IsCombinedSearch);
    }

    [Fact]
    public void WithCatalog_PreservesActiveGroupAndSelectedAction()
    {
        var session = Open(preferredGroupId: _groups[1].Id).WithSelectedIndex(1);
        var selectedId = session.SelectedAction!.Id;
        var reloaded = new ActionCatalog(_catalog.Groups, [.. _catalog.Actions, Action("Calculator", _groups[1].Id, -1)]);

        var updated = session.WithCatalog(reloaded, PopupOptions.Default);

        Assert.Equal(_groups[1].Id, updated.ActiveGroupId);
        Assert.Equal(selectedId, updated.SelectedAction?.Id);
    }

    [Fact]
    public void WithCatalog_ActiveGroupRemoved_FallsBackToFirstGroupAndFirstItem()
    {
        var session = Open(preferredGroupId: _groups[1].Id);
        var reloaded = new ActionCatalog(_catalog.Groups.Where(g => g.Id != _groups[1].Id), _catalog.Actions);

        var updated = session.WithCatalog(reloaded, PopupOptions.Default);

        Assert.Equal(_groups[0].Id, updated.ActiveGroupId);
        Assert.Equal(0, updated.SelectedIndex);
    }
}
