using QuickActionMenu.Core.Catalog;
using QuickActionMenu.Core.Navigation;
using QuickActionMenu.Core.Projection;
using static QuickActionMenu.Core.Tests.TestData;

namespace QuickActionMenu.Core.Tests.Projection;

public sealed class PopupSessionTests
{
    private readonly ActionCatalog _catalog = new(
    [
        Action("Rider", 0),
        Action("Terminal", 1),
        Action("Docker", 2),
        Action("Windows Terminal", 3),
        Action("Notepad", 4),
    ]);

    private PopupSession Open() => PopupSession.Open(_catalog, PopupOptions.Default);

    [Fact]
    public void Open_Default_EmptyQueryFirstItemSelected()
    {
        var session = Open();

        Assert.Equal(string.Empty, session.Query);
        Assert.Equal("Rider", session.SelectedAction?.EffectiveName);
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
    public void ClearingQuery_RestoresEveryAction()
    {
        var session = Open().WithQuery("term").WithQuery(string.Empty);

        Assert.Equal(["Rider", "Terminal", "Docker", "Windows Terminal", "Notepad"], Names(session.Projection.Items));
    }

    [Fact]
    public void Navigate_MovesSelection()
    {
        var session = Open().Navigate(GridDirection.Right, columns: 2).Navigate(GridDirection.Down, columns: 2);

        Assert.Equal("Windows Terminal", session.SelectedAction?.EffectiveName);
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
        var session = PopupSession.Open(_catalog, options);

        Assert.Same(session, session.WithQuery("term"));
    }

    [Fact]
    public void WithCatalog_PreservesSelectedAction()
    {
        var session = Open().WithSelectedIndex(3);
        var selectedId = session.SelectedAction!.Id;
        var reloaded = new ActionCatalog([Action("Calculator", 0), .. _catalog.Actions]);

        var updated = session.WithCatalog(reloaded, PopupOptions.Default);

        Assert.Equal(selectedId, updated.SelectedAction?.Id);
    }

    [Fact]
    public void WithCatalog_SelectedActionRemoved_SelectsFirstItem()
    {
        var session = Open().WithSelectedIndex(3);
        var reloaded = new ActionCatalog(_catalog.Actions.Where(a => a.Id != session.SelectedAction!.Id));

        var updated = session.WithCatalog(reloaded, PopupOptions.Default);

        Assert.Equal(0, updated.SelectedIndex);
    }

    [Fact]
    public void WithCatalog_FilterDisabled_ClearsQuery()
    {
        var session = Open().WithQuery("term");

        var updated = session.WithCatalog(_catalog, PopupOptions.Default with { FilterVisibility = FilterVisibility.Disabled });

        Assert.Equal(string.Empty, updated.Query);
        Assert.Equal(5, updated.Projection.Items.Length);
    }
}
