using IdxMenu.Core.Settings;

namespace IdxMenu.Core.Tests;

public class PreviewPlacementTests
{
    [Theory]
    [InlineData(50, 1062, 50)]    // room on the right
    [InlineData(860, 216, 860)]   // room on the left
    [InlineData(456, 12, 656)]    // little room on both sides: the settings window moves
    [InlineData(400, 1232, 220)]  // the same, more room on the right
    public void MenuAndSettingsNeverOverlap(int settings, int menu, int movedSettings)
    {
        var result = PreviewPlacement.Beside(settings, 1000, 632, 12, 0, 1876, mayMove: true);

        Assert.Equal((menu, movedSettings), result);
    }

    [Theory]
    [InlineData(1106, false, 0, 1106, 0)]       // bar on the right: enough room already
    [InlineData(1106, false, 400, 1106, 94)]    // the settings window makes room, the menu stays
    [InlineData(6, false, 400, 6, 770)]         // bar on the left
    [InlineData(6, true, 900, 6, 900)]          // bar at the bottom, menu at its beginning
    [InlineData(560, true, 400, 1112, 100)]     // centered menu: too narrow, it slides along the bar
    public void MenuStaysAtTheBar(int menu, bool alongBar, int settings, int menuPlace, int movedSettings)
    {
        var result = PreviewPlacement.AtBar(menu, 752, alongBar, settings, 1000, 12, 0, 1876, mayMove: true);

        Assert.Equal((menuPlace, movedSettings), result);
    }

    [Fact]
    public void MenuNeverLeavesAnUprightBar() =>
        Assert.Null(PreviewPlacement.AtBar(600, 752, false, 100, 1000, 12, 0, 1366, mayMove: true));

    [Fact]
    public void ReturnsNullWhenThereIsNoRoom()
    {
        Assert.Null(PreviewPlacement.Beside(100, 1000, 632, 12, 0, 1366, mayMove: true));
        Assert.Null(PreviewPlacement.Beside(456, 1000, 632, 12, 0, 1876, mayMove: false));
    }
}
