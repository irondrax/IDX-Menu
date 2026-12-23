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

    [Fact]
    public void ReturnsNullWhenThereIsNoRoom()
    {
        Assert.Null(PreviewPlacement.Beside(100, 1000, 632, 12, 0, 1366, mayMove: true));
        Assert.Null(PreviewPlacement.Beside(456, 1000, 632, 12, 0, 1876, mayMove: false));
    }
}
