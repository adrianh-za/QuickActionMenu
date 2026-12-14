using QuickActionMenu.Core.Sorting;
using static QuickActionMenu.Core.Tests.TestData;

namespace QuickActionMenu.Core.Tests.Sorting;

public sealed class ActionOrderingTests
{
    [Fact]
    public void Order_Manual_UsesManualOrder()
    {
        var actions = new[] { Action("B", 0), Action("A", 2), Action("C", 1) };

        var ordered = ActionOrdering.Order(actions, new SortOptions(SortMode.Manual));

        Assert.Equal(["B", "C", "A"], Names(ordered));
    }

    [Fact]
    public void Order_ManualWithEqualOrder_BreaksTieById()
    {
        var actions = new[] { Action("X", 0, id: OrderedId(2)), Action("Y", 0, id: OrderedId(1)) };

        var ordered = ActionOrdering.Order(actions, new SortOptions(SortMode.Manual));

        Assert.Equal(["Y", "X"], Names(ordered));
    }

    [Fact]
    public void Order_Ascending_NaturalNumbersFirst()
    {
        var actions = new[] { Action("B"), Action("10"), Action("A"), Action("2") };

        var ordered = ActionOrdering.Order(actions, new SortOptions(SortMode.Ascending));

        Assert.Equal(["2", "10", "A", "B"], Names(ordered));
    }

    [Fact]
    public void Order_Descending_ReversesPrimaryComparison()
    {
        var actions = new[] { Action("B"), Action("10"), Action("A"), Action("2") };

        var ordered = ActionOrdering.Order(actions, new SortOptions(SortMode.Descending));

        Assert.Equal(["B", "A", "10", "2"], Names(ordered));
    }

    [Fact]
    public void Order_ByDisplayName_UsesCustomName()
    {
        var actions = new[] { Action("Alpha", displayName: "Zulu"), Action("Bravo") };

        var ordered = ActionOrdering.Order(actions, new SortOptions(SortMode.Ascending, SortNameSource.Display));

        Assert.Equal(["Bravo", "Zulu"], Names(ordered));
    }

    [Fact]
    public void Order_ByOriginalName_IgnoresCustomName()
    {
        var actions = new[] { Action("Bravo"), Action("Alpha", displayName: "Zulu") };

        var ordered = ActionOrdering.Order(actions, new SortOptions(SortMode.Ascending, SortNameSource.Original));

        Assert.Equal(["Zulu", "Bravo"], Names(ordered));
    }

    [Fact]
    public void Order_EqualPrimaryNames_TieBreaksAscendingEvenWhenDescending()
    {
        // Same original name; effective names decide, then ID, regardless of direction.
        var actions = new[]
        {
            Action("Tool", displayName: "B", id: OrderedId(1)),
            Action("Tool", displayName: "A", id: OrderedId(2)),
            Action("Tool", id: OrderedId(4)),
            Action("Tool", id: OrderedId(3)),
        };

        var ordered = ActionOrdering.Order(actions, new SortOptions(SortMode.Descending, SortNameSource.Original)).ToList();

        Assert.Equal([OrderedId(2), OrderedId(1), OrderedId(3), OrderedId(4)], ordered.Select(static a => a.Id));
    }

    [Fact]
    public void Order_SwitchingAutomaticToManual_RestoresManualOrder()
    {
        var actions = new[] { Action("C", 0), Action("A", 1), Action("B", 2) };

        _ = ActionOrdering.Order(actions, new SortOptions(SortMode.Ascending)).ToList();
        var manual = ActionOrdering.Order(actions, new SortOptions(SortMode.Manual));

        Assert.Equal(["C", "A", "B"], Names(manual));
    }
}
