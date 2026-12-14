using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Catalog;
using QuickActionMenu.Core.Sorting;
using static QuickActionMenu.Core.Tests.TestData;

namespace QuickActionMenu.Core.Tests.Sorting;

public sealed class ManualArrangementTests
{
    private static (ActionCatalog Catalog, Guid[] Ids) Catalog(int count)
    {
        var actions = Enumerable.Range(0, count).Select(i => Action($"A{i}", manualOrder: i * 10)).ToArray();
        return (new ActionCatalog(actions), actions.Select(static a => a.Id).ToArray());
    }

    private static string[] Arranged(ActionCatalog catalog, IEnumerable<ActionDefinition> changed)
    {
        var updated = catalog.Actions.Select(a => changed.FirstOrDefault(c => c.Id == a.Id) ?? a);
        return [.. Names(ActionOrdering.Order(updated, SortOptions.Default))];
    }

    [Fact]
    public void Move_ForwardAfterTarget_ReordersAndRenumbers()
    {
        var (catalog, ids) = Catalog(4);
        var changed = ManualArrangement.Move(catalog, ids[0], ids[2], placeAfter: true);
        Assert.Equal(["A1", "A2", "A0", "A3"], Arranged(catalog, changed));
        Assert.All(changed, a => Assert.InRange(a.ManualOrder, 0, 3));
    }

    [Fact]
    public void Move_BackwardBeforeTarget_Reorders()
    {
        var (catalog, ids) = Catalog(4);
        var changed = ManualArrangement.Move(catalog, ids[3], ids[1], placeAfter: false);
        Assert.Equal(["A0", "A3", "A1", "A2"], Arranged(catalog, changed));
    }

    [Fact]
    public void Move_OntoItself_ChangesNothing()
    {
        var (catalog, ids) = Catalog(3);
        Assert.Empty(ManualArrangement.Move(catalog, ids[1], ids[1], placeAfter: true));
    }

    [Fact]
    public void Move_UnknownAction_ChangesNothing()
    {
        var (catalog, ids) = Catalog(3);
        Assert.Empty(ManualArrangement.Move(catalog, Guid.NewGuid(), ids[1], placeAfter: true));
        Assert.Empty(ManualArrangement.Move(catalog, ids[1], Guid.NewGuid(), placeAfter: true));
    }

    [Fact]
    public void Move_AlreadyNumberedSequentially_ReturnsOnlyChangedActions()
    {
        var actions = Enumerable.Range(0, 4).Select(i => Action($"A{i}", manualOrder: i)).ToArray();
        var catalog = new ActionCatalog(actions);
        var changed = ManualArrangement.Move(catalog, actions[1].Id, actions[2].Id, placeAfter: true);
        Assert.Equal(["A1", "A2"], Names(changed).Order());
    }

    [Fact]
    public void Move_DisabledActionsKeepTheirSlots()
    {
        var a = Action("A", 0);
        var hidden = Action("Hidden", 1, enabled: false);
        var c = Action("C", 2);
        var catalog = new ActionCatalog([a, hidden, c]);
        var changed = ManualArrangement.Move(catalog, c.Id, a.Id, placeAfter: false);
        Assert.Equal(["C", "A", "Hidden"], Arranged(catalog, changed));
    }

    [Fact]
    public void Move_MovedActionWithCell_ClearsCell()
    {
        var a = Action("A", 0);
        var b = Action("B", 1) with { Cell = new GridCell(0, 1) };
        var changed = ManualArrangement.Move(new ActionCatalog([a, b]), b.Id, a.Id, placeAfter: false);
        Assert.Null(Assert.Single(changed, action => action.Id == b.Id).Cell);
    }
}
