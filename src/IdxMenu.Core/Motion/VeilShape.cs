namespace IdxMenu.Core.Motion;

/// <summary>
/// The veil around an open window: many areas on top of each other, each a little smaller and each hardly visible by
/// itself, so that together they fade out without an edge.
/// </summary>
public static class VeilShape
{
    /// <summary>How much of what lies below is veiled right at the window.</summary>
    public const double Strength = 0.85;

    /// <returns>From the largest to the smallest: how far the area reaches beyond the window, and its opacity.</returns>
    public static IReadOnlyList<(double Reach, double Opacity)> Layers(double reach, int count)
    {
        var layers = new (double, double)[count];
        var before = 0.0;
        for (var i = 0; i < count; i++)
        {
            var part = (i + 1) / (double)count;
            var covered = Strength * part * part;
            layers[i] = (reach * (1 - i / (double)count), 1 - (1 - covered) / (1 - before));
            before = covered;
        }
        return layers;
    }
}
