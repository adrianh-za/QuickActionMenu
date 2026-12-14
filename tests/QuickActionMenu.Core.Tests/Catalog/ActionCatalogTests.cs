using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Catalog;
using static QuickActionMenu.Core.Tests.TestData;

namespace QuickActionMenu.Core.Tests.Catalog;

public sealed class ActionCatalogTests
{
    [Fact]
    public void Constructor_Actions_KeepsPersistedOrder()
    {
        var second = Action("Second", 0);
        var first = Action("First", 1);

        var catalog = new ActionCatalog([second, first]);

        Assert.Equal([second, first], catalog.Actions);
    }

    [Fact]
    public void Empty_HasNoActions()
    {
        Assert.Empty(ActionCatalog.Empty.Actions);
    }

    [Fact]
    public void EffectiveName_NoDisplayName_FallsBackToOriginal()
    {
        Assert.Equal("Rider", Action("Rider", displayName: "  ").EffectiveName);
        Assert.Equal("IDE", Action("Rider", displayName: "IDE").EffectiveName);
    }

    [Fact]
    public void ShouldRefreshOnStartup_OnlyInDefaultMode()
    {
        Assert.True(IconSettings.Default.ShouldRefreshOnStartup);
        Assert.False((IconSettings.Default with { RefreshOnStartup = false }).ShouldRefreshOnStartup);
        Assert.False((IconSettings.Default with { Mode = IconMode.Custom }).ShouldRefreshOnStartup);
    }

    [Fact]
    public void WithoutDuplicateCells_RepeatedCell_FirstKeepsItAndLaterOnesAreReleased()
    {
        var cell = new GridCell(0, 0);
        var first = Action("First") with { Cell = cell };
        var second = Action("Second", 1) with { Cell = cell };
        var other = Action("Other", 2) with { Cell = new GridCell(0, 1) };

        var catalog = new ActionCatalog([first, second, other]).WithoutDuplicateCells();

        Assert.Equal([first, second with { Cell = null }, other], catalog.Actions);
        Assert.Empty(CatalogValidator.Validate(catalog));
    }

    [Fact]
    public void WithoutDuplicateCells_NoRepeats_ReturnsSameCatalog()
    {
        var catalog = new ActionCatalog([Action("A") with { Cell = new GridCell(0, 0) }, Action("B", 1)]);

        Assert.Same(catalog, catalog.WithoutDuplicateCells());
    }

    [Fact]
    public void WithoutDuplicateCells_NegativeCell_IsLeftForValidation()
    {
        var invalid = Action("A") with { Cell = new GridCell(-1, 0) };
        var catalog = new ActionCatalog([invalid, Action("B", 1) with { Cell = new GridCell(-1, 0) }]).WithoutDuplicateCells();

        Assert.All(catalog.Actions, static action => Assert.Equal(new GridCell(-1, 0), action.Cell));
    }
}
