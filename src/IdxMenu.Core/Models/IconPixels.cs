namespace IdxMenu.Core.Models;

/// <summary>Helpers for icon bitmaps that come from the Windows shell.</summary>
public static class IconPixels
{
    private static readonly int[] NativeSizes = [32, 48, 64, 96, 128, 256];

    /// <summary>
    /// The size to load for an icon shown at <paramref name="shown"/> pixels: a size icons are drawn in, clearly larger
    /// than needed. Scaling that down is smooth; asking the shell for odd sizes like 26 gives jagged edges.
    /// </summary>
    public static int LoadSize(int shown) => NativeSizes.FirstOrDefault(s => s * 2 >= shown * 3, 256);

    /// <summary>
    /// Makes BGRA pixels premultiplied. The shell returns classic icons with straight alpha and store app icons
    /// premultiplied, without saying which. A color above its alpha is impossible in premultiplied pixels; shown as
    /// such, the soft edges light up as a hard colored outline.
    /// </summary>
    public static void EnsurePremultiplied(byte[] bgra)
    {
        var straight = false;
        for (var i = 0; i + 3 < bgra.Length && !straight; i += 4)
            straight = bgra[i] > bgra[i + 3] || bgra[i + 1] > bgra[i + 3] || bgra[i + 2] > bgra[i + 3];
        if (!straight) return;
        for (var i = 0; i + 3 < bgra.Length; i += 4)
        {
            var a = bgra[i + 3];
            for (var c = i; c < i + 3; c++) bgra[c] = (byte)((bgra[c] * a + 127) / 255);
        }
    }
}
