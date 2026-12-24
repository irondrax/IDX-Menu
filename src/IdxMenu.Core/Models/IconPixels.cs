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

    /// <summary>
    /// The white sheet Windows shows when it has no icon: hardly any color and mostly white.
    /// </summary>
    /// <param name="pixels">Premultiplied BGRA.</param>
    public static bool IsBlankSheet(byte[] pixels)
    {
        int opaque = 0, white = 0;
        for (var i = 0; i + 3 < pixels.Length; i += 4)
        {
            if (pixels[i + 3] < 200) continue;
            opaque++;
            var (b, g, r) = (pixels[i], pixels[i + 1], pixels[i + 2]);
            var (low, high) = (Math.Min(b, Math.Min(g, r)), Math.Max(b, Math.Max(g, r)));
            if (high - low > 24) return false;
            if (low > 235) white++;
        }
        return opaque > 0 && white > opaque * 0.7;
    }

    /// <summary>The smallest square around everything visible, inside the picture.</summary>
    public static (int X, int Y, int Size) ContentSquare(byte[] pixels, int width, int height)
    {
        int left = width, top = height, right = -1, bottom = -1;
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                if (pixels[(y * width + x) * 4 + 3] < 16) continue;
                (left, right) = (Math.Min(left, x), Math.Max(right, x));
                (top, bottom) = (Math.Min(top, y), Math.Max(bottom, y));
            }
        var all = Math.Min(width, height);
        if (right < 0) return (0, 0, all);
        var size = Math.Min(all, Math.Max(right - left, bottom - top) + 1);
        return (Math.Clamp((left + right + 1 - size) / 2, 0, width - size), Math.Clamp((top + bottom + 1 - size) / 2, 0, height - size), size);
    }
}
