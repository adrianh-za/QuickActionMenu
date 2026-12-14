using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Catalog;
using QuickActionMenu.Core.Groups;
using static QuickActionMenu.Core.Tests.TestData;

namespace QuickActionMenu.Core.Tests.Catalog;

public sealed class ActionCatalogTests
{
    [Fact]
    public void Constructor_GroupsOutOfOrder_SortedByOrder()
    {
        var second = Group("Second", 1);
        var first = Group("First", 0);

        var catalog = new ActionCatalog([second, first], []);

        Assert.Equal([first, second], catalog.Groups);
        Assert.Equal(0, catalog.GetGroupIndex(first.Id));
        Assert.Equal(-1, catalog.GetGroupIndex(Guid.NewGuid()));
    }

    [Fact]
    public void ResolveGroup_PreferredExists_ReturnsPreferred()
    {
        var a = Group("A", 0);
        var b = Group("B", 1);
        var catalog = new ActionCatalog([a, b], []);

        Assert.Equal(b, catalog.ResolveGroup(b.Id, a.Id));
    }

    [Fact]
    public void ResolveGroup_PreferredMissing_FallsBackToDefault()
    {
        var a = Group("A", 0);
        var b = Group("B", 1);
        var catalog = new ActionCatalog([a, b], []);

        Assert.Equal(b, catalog.ResolveGroup(Guid.NewGuid(), b.Id));
    }

    [Fact]
    public void ResolveGroup_PreferredAndDefaultMissing_FallsBackToFirst()
    {
        var a = Group("A", 0);
        var b = Group("B", 1);
        var catalog = new ActionCatalog([b, a], []);

        Assert.Equal(a, catalog.ResolveGroup(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void ResolveGroup_NoGroups_ReturnsNull()
    {
        Assert.Null(ActionCatalog.Empty.ResolveGroup(null, null));
    }

    [Fact]
    public void EnsureAtLeastOneGroup_NoGroups_CreatesGroup()
    {
        var id = Guid.NewGuid();

        var catalog = ActionCatalog.Empty.EnsureAtLeastOneGroup(id, "General");

        var group = Assert.Single(catalog.Groups);
        Assert.Equal(new ActionGroup(id, "General", 0), group);
    }

    [Fact]
    public void EnsureAtLeastOneGroup_HasGroups_ReturnsSameInstance()
    {
        var catalog = new ActionCatalog([Group("A", 0)], []);

        Assert.Same(catalog, catalog.EnsureAtLeastOneGroup(Guid.NewGuid(), "General"));
    }

    [Fact]
    public void EffectiveName_NoDisplayName_FallsBackToOriginal()
    {
        Assert.Equal("Rider", Action("Rider", Guid.NewGuid(), displayName: "  ").EffectiveName);
        Assert.Equal("IDE", Action("Rider", Guid.NewGuid(), displayName: "IDE").EffectiveName);
    }

    [Fact]
    public void ShouldRefreshOnStartup_OnlyInDefaultMode()
    {
        Assert.True(IconSettings.Default.ShouldRefreshOnStartup);
        Assert.False((IconSettings.Default with { RefreshOnStartup = false }).ShouldRefreshOnStartup);
        Assert.False((IconSettings.Default with { Mode = IconMode.Custom }).ShouldRefreshOnStartup);
    }
}
