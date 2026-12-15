using QuickActionMenu.Core.Navigation;

namespace QuickActionMenu.Core.Tests.Navigation;

public sealed class GridNavigatorTests
{
    // 7 items, 3 columns:
    //  0 1 2
    //  3 4 5
    //  6
    private const int Count = 7;
    private const int Columns = 3;

    [Theory]
    [InlineData(4, GridDirection.Left, 3)]
    [InlineData(3, GridDirection.Left, 2)]
    [InlineData(4, GridDirection.Right, 5)]
    [InlineData(5, GridDirection.Right, 6)]
    [InlineData(4, GridDirection.Up, 1)]
    [InlineData(1, GridDirection.Up, 1)]
    [InlineData(1, GridDirection.Down, 4)]
    [InlineData(3, GridDirection.Down, 6)]
    [InlineData(6, GridDirection.Down, 6)]
    [InlineData(4, GridDirection.Home, 0)]
    [InlineData(1, GridDirection.End, 6)]
    public void Move_FromIndex_ExpectedIndex(int current, GridDirection direction, int expected)
    {
        Assert.Equal(expected, GridNavigator.Move(current, direction, Count, Columns));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public void Move_DownIntoIncompleteLastRow_ClampsToLastItem(int current)
    {
        Assert.Equal(6, GridNavigator.Move(current, GridDirection.Down, Count, Columns));
    }

    [Fact]
    public void Move_PageDown_MovesByPageRowsAndClamps()
    {
        Assert.Equal(6, GridNavigator.Move(2, GridDirection.PageDown, Count, Columns, pageRows: 5));
        Assert.Equal(4, GridNavigator.Move(1, GridDirection.PageDown, Count, Columns, pageRows: 1));
    }

    [Fact]
    public void Move_PageUp_MovesByPageRowsAndClampsToFirstRow()
    {
        Assert.Equal(0, GridNavigator.Move(6, GridDirection.PageUp, Count, Columns, pageRows: 5));
        Assert.Equal(2, GridNavigator.Move(5, GridDirection.PageUp, Count, Columns, pageRows: 1));
    }

    [Fact]
    public void Move_LeftFromFirstItem_LoopsToLastItem()
    {
        Assert.Equal(6, GridNavigator.Move(0, GridDirection.Left, Count, Columns));
    }

    [Fact]
    public void Move_RightFromLastItem_LoopsToFirstItem()
    {
        Assert.Equal(0, GridNavigator.Move(6, GridDirection.Right, Count, Columns));
    }

    [Fact]
    public void Move_LeftOrRightWithSingleItem_StaysOnIt()
    {
        Assert.Equal(0, GridNavigator.Move(0, GridDirection.Left, 1, Columns));
        Assert.Equal(0, GridNavigator.Move(0, GridDirection.Right, 1, Columns));
    }

    [Fact]
    public void Move_NoItems_ReturnsMinusOne()
    {
        Assert.Equal(-1, GridNavigator.Move(0, GridDirection.Down, 0, Columns));
    }

    [Theory]
    [InlineData(GridDirection.Down, 0)]
    [InlineData(GridDirection.End, 6)]
    public void Move_NoSelection_SelectsFirstOrLast(GridDirection direction, int expected)
    {
        Assert.Equal(expected, GridNavigator.Move(-1, direction, Count, Columns));
    }

    [Fact]
    public void Move_InvalidColumns_TreatedAsSingleColumn()
    {
        Assert.Equal(3, GridNavigator.Move(2, GridDirection.Down, Count, 0));
    }
}
