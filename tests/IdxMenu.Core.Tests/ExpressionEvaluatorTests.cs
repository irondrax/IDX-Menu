using System.Globalization;
using IdxMenu.Core.Search;

namespace IdxMenu.Core.Tests;

public class ExpressionEvaluatorTests
{
    [Theory]
    [InlineData("1+2", 3)]
    [InlineData("2*21", 42)]
    [InlineData("2 + 3 * 4", 14)]
    [InlineData("(2 + 3) * 4", 20)]
    [InlineData("2^3^2", 512)]
    [InlineData("-3 + 5", 2)]
    [InlineData("10 / 4", 2.5)]
    [InlineData("10 % 4", 2)]
    [InlineData("1,5 * 2", 3)]
    [InlineData("1.5 × 2", 3)]
    [InlineData("9 ÷ 3", 3)]
    [InlineData("sqrt(16)", 4)]
    [InlineData("abs(-2)", 2)]
    [InlineData("2 * pi", 2 * Math.PI)]
    [InlineData("log(1000)", 3)]
    public void Evaluates(string expression, double expected)
    {
        Assert.True(ExpressionEvaluator.TryEvaluate(expression, out var value));
        Assert.Equal(expected, value, 9);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1+")]
    [InlineData("(1+2")]
    [InlineData("foo(2)")]
    [InlineData("1/0")]
    [InlineData("hello")]
    [InlineData("1.2.3")]
    public void RejectsInvalid(string expression)
    {
        Assert.False(ExpressionEvaluator.TryEvaluate(expression, out _));
    }

    [Theory]
    [InlineData("12*7", true)]
    [InlineData("3 + 4", true)]
    [InlineData("2024", false)]
    [InlineData("-5", false)]
    [InlineData("notepad", false)]
    [InlineData("windows 11", false)]
    public void DetectsMath(string text, bool expected)
    {
        Assert.Equal(expected, ExpressionEvaluator.LooksLikeMath(text));
    }

    [Fact]
    public void FormatsWithCulture()
    {
        Assert.Equal("2,5", ExpressionEvaluator.Format(2.5, CultureInfo.GetCultureInfo("de")));
        Assert.Equal("2.5", ExpressionEvaluator.Format(2.5, CultureInfo.GetCultureInfo("en")));
        Assert.Equal("0.3", ExpressionEvaluator.Format(0.1 + 0.2, CultureInfo.GetCultureInfo("en")));
    }
}
