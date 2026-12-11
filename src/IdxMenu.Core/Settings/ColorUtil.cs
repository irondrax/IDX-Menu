using System.Globalization;

namespace IdxMenu.Core.Settings;

/// <summary>Parses #RGB, #RRGGBB and #AARRGGBB color strings without depending on WPF.</summary>
public static class ColorUtil
{
    public readonly record struct Argb(byte A, byte R, byte G, byte B)
    {
        public override string ToString() => A == 255 ? $"#{R:X2}{G:X2}{B:X2}" : $"#{A:X2}{R:X2}{G:X2}{B:X2}";

        /// <summary>Relative luminance (0..1) according to WCAG.</summary>
        public double Luminance
        {
            get
            {
                static double Lin(byte c)
                {
                    var v = c / 255.0;
                    return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
                }
                return 0.2126 * Lin(R) + 0.7152 * Lin(G) + 0.0722 * Lin(B);
            }
        }
    }

    public static bool TryParse(string? text, out Argb color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim().TrimStart('#');
        if (s.Length == 3) s = string.Concat(s.Select(c => new string(c, 2)));
        if (s.Length == 6) s = "FF" + s;
        if (s.Length != 8 || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
            return false;
        color = new Argb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }
}
