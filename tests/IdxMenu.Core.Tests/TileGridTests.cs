using IdxMenu.Core.Models;

namespace IdxMenu.Core.Tests;

public class TileGridTests
{
    [Theory]
    [InlineData(0, 6, 4, 1)]
    [InlineData(3, 6, 4, 1)]
    [InlineData(5, 6, 4, 2)]
    [InlineData(16, 6, 4, 4)]
    [InlineData(17, 6, 5, 4)]
    [InlineData(21, 6, 5, 5)]
    [InlineData(36, 6, 6, 6)]
    [InlineData(50, 6, 6, 9)]  // the set columns are the limit, then it only gets higher
    [InlineData(10, 3, 3, 4)]
    public void GrowsWithThePins(int count, int most, int columns, int rows)
    {
        Assert.Equal(columns, TileGrid.Columns(count, most));
        Assert.Equal(rows, TileGrid.Rows(count, columns));
    }
}
