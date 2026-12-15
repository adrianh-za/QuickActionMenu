namespace QuickActionMenu.Core.Navigation;

/// <summary>
/// Keyboard movement through the visible grid (spec QAM-011).
/// </summary>
public enum GridDirection
{
    Left,
    Right,
    Up,
    Down,
    Home,
    End,
    PageUp,
    PageDown,
}

/// <summary>
/// Row-major grid selection movement. Left and Right step through the items in reading order and loop from the last
/// item to the first and back. Up and Down do not wrap; moving down into an incomplete last row clamps to its last item.
/// </summary>
public static class GridNavigator
{
    /// <summary>
    /// Computes the new selected index.
    /// </summary>
    /// <param name="current">Current index, or a negative value when nothing is selected.</param>
    /// <param name="direction">Requested movement.</param>
    /// <param name="itemCount">Number of visible items.</param>
    /// <param name="columns">Actual column count after layout; values below one are treated as one.</param>
    /// <param name="pageRows">Rows moved by Page Up/Page Down; values below one are treated as one.</param>
    /// <returns>The new index, or -1 when there are no items.</returns>
    public static int Move(int current, GridDirection direction, int itemCount, int columns, int pageRows = 1)
    {
        if (itemCount <= 0)
        {
            return -1;
        }

        if (current < 0 || current >= itemCount)
        {
            return direction == GridDirection.End ? itemCount - 1 : 0;
        }

        columns = Math.Max(columns, 1);
        pageRows = Math.Max(pageRows, 1);

        var row = current / columns;
        var column = current % columns;
        var lastRow = (itemCount - 1) / columns;

        return direction switch
        {
            GridDirection.Left => current > 0 ? current - 1 : itemCount - 1,
            GridDirection.Right => current + 1 < itemCount ? current + 1 : 0,
            GridDirection.Up => row > 0 ? current - columns : current,
            GridDirection.Down => row < lastRow ? ToIndex(row + 1, column, columns, itemCount) : current,
            GridDirection.PageUp => ToIndex(Math.Max(row - pageRows, 0), column, columns, itemCount),
            GridDirection.PageDown => ToIndex(Math.Min(row + pageRows, lastRow), column, columns, itemCount),
            GridDirection.Home => 0,
            GridDirection.End => itemCount - 1,
            _ => current,
        };
    }

    private static int ToIndex(int row, int column, int columns, int itemCount) =>
        Math.Min(row * columns + column, itemCount - 1);
}
