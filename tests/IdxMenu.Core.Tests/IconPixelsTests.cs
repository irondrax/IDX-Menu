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
}
