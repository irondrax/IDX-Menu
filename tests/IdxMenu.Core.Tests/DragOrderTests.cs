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

    /// <summary>In a line the items stand without gaps and in the new order, whatever their lengths.</summary>
    [Fact]
    public void ItemsOfALineMakeWayByTheirLengths()
    {
        double[] lengths = [40, 40, 130, 40, 60];
        for (var from = 0; from < 5; from++)
            for (var held = 0; held < 5; held++)
            {
                var shifts = DragOrder.Shifts(lengths, from, held);
                var at = 0.0;
                for (var place = 0; place < 5; place++)
                {
                    var item = DragOrder.ItemAt(place, from, held);
                    Assert.Equal(at, lengths.Take(item).Sum() + shifts[item]);
                    at += lengths[item];
                }
            }
    }

    [Theory]
    [InlineData(5, 38, true, DropPart.After)]
    [InlineData(38, 20, true, DropPart.Middle)]
    [InlineData(38, 20, false, DropPart.After)]
    public void AColumnOfSymbolsHasItsSidesAboveAndBelow(double x, double y, bool column, DropPart expected) =>
        Assert.Equal(expected, DragOrder.PartAt(x, y, 42, 42, column));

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
    [InlineData(10, 40, 108, 73, DropPart.Before)]
    [InlineData(54, 5, 108, 73, DropPart.Middle)]
    [InlineData(100, 40, 108, 73, DropPart.After)]
    [InlineData(5, 18, 300, 36, DropPart.Middle)]
    [InlineData(150, 4, 300, 36, DropPart.Before)]
    public void RowsHaveTheirSidesAboveAndBelow(double x, double y, double width, double height, DropPart expected) =>
        Assert.Equal(expected, DragOrder.PartAt(x, y, width, height));
}
