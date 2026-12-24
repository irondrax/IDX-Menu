using IdxMenu.Core.Layout;

namespace IdxMenu.Core.Tests;

public class DragOrderTests
{
    [Fact]
    public void EveryItemHasOnePlace()
    {
        for (var from = 0; from < 5; from++)
            for (var held = 0; held < 5; held++)
            {
                var list = Enumerable.Range(0, 5).ToList();
                list.RemoveAt(from);
                list.Insert(held, from);
                for (var item = 0; item < 5; item++)
                {
                    Assert.Equal(list.IndexOf(item), DragOrder.PlaceOf(item, from, held));
                    Assert.Equal(list[item], DragOrder.ItemAt(item, from, held));
                }
            }
    }

    [Theory]
    [InlineData(3, 1, false, 2)] // up to the near side of a later item
    [InlineData(3, 1, true, 3)]  // past it
    [InlineData(1, 3, true, 2)]
    [InlineData(1, 3, false, 1)]
    [InlineData(2, 1, false, 1)] // still beside it: nothing moves
    [InlineData(1, 1, true, 1)]
    public void TheSideDecides(int place, int held, bool after, int expected) =>
        Assert.Equal(expected, DragOrder.Beside(place, held, after));

    [Theory]
    [InlineData(5, 24, DropPart.Middle)]
    [InlineData(45, 5, DropPart.Before)]
    [InlineData(5, 45, DropPart.After)]
    public void SymbolsBelowEachOtherHaveTheirSidesAboveAndBelow(double x, double y, DropPart expected) =>
        Assert.Equal(expected, DragOrder.PartAt(x, y, 50, 48, stacked: true));

    [Theory]
    [InlineData(10, 40, 108, 73, DropPart.Before)]
    [InlineData(54, 5, 108, 73, DropPart.Middle)]
    [InlineData(100, 40, 108, 73, DropPart.After)]
    [InlineData(5, 18, 300, 36, DropPart.Middle)]
    [InlineData(150, 4, 300, 36, DropPart.Before)]
    public void RowsHaveTheirSidesAboveAndBelow(double x, double y, double width, double height, DropPart expected) =>
        Assert.Equal(expected, DragOrder.PartAt(x, y, width, height));
}
