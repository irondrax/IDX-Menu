using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class NetworkSymbolTests
{
    [Fact]
    public void CableWinsOverWifi()
    {
        Assert.Equal(NetworkLink.Wired, NetworkSymbol.Best([NetworkLink.Wireless, NetworkLink.Wired]));
        Assert.Equal(NetworkLink.Wireless, NetworkSymbol.Best([NetworkLink.Other, NetworkLink.Wireless]));
        Assert.Equal(NetworkLink.None, NetworkSymbol.Best([]));
    }

    [Fact]
    public void EverySituationHasItsOwnSymbol()
    {
        var glyphs = new[] { NetworkLink.Wired, NetworkLink.Wireless }
            .SelectMany(l => new[] { NetworkSymbol.Glyph(l, true), NetworkSymbol.Glyph(l, false) })
            .Append(NetworkSymbol.Glyph(NetworkLink.Other, true))
            .Append(NetworkSymbol.Glyph(NetworkLink.None, false))
            .ToList();
        Assert.Equal(glyphs.Count, glyphs.Distinct().Count());
    }
}
