namespace IdxMenu.Core.Models;

/// <summary>The tiles style is as large as its pinned apps need: about as many columns as rows.</summary>
public static class TileGrid
{
    private const int FewestColumns = 4;

    /// <param name="count">Pinned apps and folders.</param>
    /// <param name="most">Columns set by the user: the upper limit.</param>
    public static int Columns(int count, int most) =>
        Math.Clamp((int)Math.Ceiling(Math.Sqrt(Math.Max(0, count))), Math.Min(FewestColumns, Math.Max(1, most)), Math.Max(1, most));

    public static int Rows(int count, int columns) => Math.Max(1, (count + columns - 1) / Math.Max(1, columns));
}
