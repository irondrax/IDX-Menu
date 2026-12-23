namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>Segoe Fluent Icons glyph for the loudness of the speakers.</summary>
public static class VolumeSymbol
{
    public const string Muted = "\uE74F";

    /// <param name="percent">0..100, null without a playback device.</param>
    public static string Glyph(int? percent, bool muted) => percent switch
    {
        null => Muted,
        _ when muted => Muted,
        <= 0 => "\uE992",
        < 34 => "\uE993",
        < 67 => "\uE994",
        _ => "\uE995",
    };

    /// <summary>The glyph shows fewer sound waves than the full one.</summary>
    public static bool IsPartial(string glyph) => glyph is "\uE992" or "\uE993" or "\uE994";
}
