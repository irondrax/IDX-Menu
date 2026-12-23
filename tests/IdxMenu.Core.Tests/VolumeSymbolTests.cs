using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class VolumeSymbolTests
{
    [Fact]
    public void EveryLevelHasItsOwnSymbol()
    {
        var glyphs = new[] { 0, 20, 50, 100 }.Select(p => VolumeSymbol.Glyph(p, false)).Append(VolumeSymbol.Glyph(50, true)).ToList();
        Assert.Equal(glyphs.Count, glyphs.Distinct().Count());
    }

    [Fact]
    public void MutedWinsOverTheLevel()
    {
        Assert.Equal(VolumeSymbol.Muted, VolumeSymbol.Glyph(100, true));
        Assert.Equal(VolumeSymbol.Muted, VolumeSymbol.Glyph(null, false));
        Assert.False(VolumeSymbol.IsPartial(VolumeSymbol.Muted));
    }
}
