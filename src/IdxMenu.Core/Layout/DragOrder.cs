namespace IdxMenu.Core.Layout;

/// <summary>The part of an item the pointer is on while something is dragged over it.</summary>
public enum DropPart { Before, Middle, After }

/// <summary>
/// The order of a list while one of its items is dragged through it. The places stay where they are, the items move:
/// <c>from</c> is the place the dragged item came from, <c>held</c> the one it would get now.
/// </summary>
public static class DragOrder
{
    /// <summary>The middle of an item can take the dragged one in, its sides change the order. A row has them above and below.</summary>
    /// <param name="stacked">The items stand below each other: their sides are above and below, whatever their shape.</param>
    public static DropPart PartAt(double x, double y, double width, double height, bool stacked = false)
    {
        var at = stacked || width > height * 3 ? y / height : x / width;
        return at < 0.25 ? DropPart.Before : at > 0.75 ? DropPart.After : DropPart.Middle;
    }

    /// <summary>The place the dragged item gets when it is dropped beside the item at <paramref name="place"/>.</summary>
    public static int Beside(int place, int held, bool after) =>
        place == held ? held : after ? (place > held ? place : place + 1) : place > held ? place - 1 : place;

    /// <summary>Where item <paramref name="item"/> is shown meanwhile.</summary>
    public static int PlaceOf(int item, int from, int held)
    {
        if (item == from) return held;
        var rest = item < from ? item : item - 1;
        return rest < held ? rest : rest + 1;
    }

    /// <summary>The item that is shown at a place: the opposite of <see cref="PlaceOf"/>.</summary>
    public static int ItemAt(int place, int from, int held)
    {
        if (place == held) return from;
        var rest = place < held ? place : place - 1;
        return rest < from ? rest : rest + 1;
    }
}
