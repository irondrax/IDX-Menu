using IdxMenu.Core.Models;

namespace IdxMenu.Core.Tests;

public class IconPixelsTests
{
    [Fact]
    public void StraightAlphaIsPremultiplied()
    {
        byte[] pixels = [255, 255, 255, 51, 200, 100, 0, 255, 90, 10, 20, 0];
        IconPixels.EnsurePremultiplied(pixels);
        Assert.Equal(new byte[] { 51, 51, 51, 51, 200, 100, 0, 255, 0, 0, 0, 0 }, pixels);
    }

    [Fact]
    public void PremultipliedPixelsStayAsTheyAre()
    {
        byte[] pixels = [51, 51, 51, 51, 20, 30, 128, 128];
        IconPixels.EnsurePremultiplied(pixels);
        Assert.Equal(new byte[] { 51, 51, 51, 51, 20, 30, 128, 128 }, pixels);
    }

    [Theory]
    [InlineData(16, 32)]
    [InlineData(26, 48)]
    [InlineData(32, 48)]
    [InlineData(39, 64)]
    [InlineData(300, 256)]
    public void LoadsALargerNativeSize(int shown, int expected) => Assert.Equal(expected, IconPixels.LoadSize(shown));

    [Fact]
    public void RecognizesTheWhiteSheetOfWindows()
    {
        byte[] white = [250, 250, 250, 255], line = [120, 120, 120, 255], blue = [200, 90, 20, 255], nothing = [0, 0, 0, 0];
        Assert.True(IconPixels.IsBlankSheet([.. white, .. white, .. white, .. white, .. line, .. nothing]));
        Assert.False(IconPixels.IsBlankSheet([.. white, .. white, .. white, .. white, .. blue, .. nothing]));
        Assert.False(IconPixels.IsBlankSheet([.. line, .. line, .. white]));
        Assert.False(IconPixels.IsBlankSheet([.. nothing]));
    }

    [Fact]
    public void FindsTheSquareAroundThePicture()
    {
        var pixels = new byte[10 * 10 * 4];
        for (var y = 2; y < 8; y++)
            for (var x = 4; x < 6; x++) pixels[(y * 10 + x) * 4 + 3] = 255;
        Assert.Equal((2, 2, 6), IconPixels.ContentSquare(pixels, 10, 10));
        Assert.Equal((0, 0, 10), IconPixels.ContentSquare(new byte[400], 10, 10));
    }
}
