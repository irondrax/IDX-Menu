using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class DatePatternsTests
{
    [Theory]
    [InlineData("dd.MM.yyyy", "dd.MM.")]
    [InlineData("M/d/yyyy", "M/d")]
    [InlineData("yyyy-MM-dd", "MM-dd")]
    [InlineData("dd/MM/yyyy", "dd/MM")]
    [InlineData("d. M. yyyy", "d. M.")]
    [InlineData("yyyy/M/d", "M/d")]
    public void RemovesTheYear(string pattern, string expected) =>
        Assert.Equal(expected, DatePatterns.WithoutYear(pattern));
}
