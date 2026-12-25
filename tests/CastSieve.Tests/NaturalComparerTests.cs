namespace CastSieve.Tests;

public class NaturalComparerTests
{
    [Theory]
    [InlineData("img2.png", "img10.png", -1)]
    [InlineData("img10.png", "img2.png", 1)]
    [InlineData("IMG2.png", "img2.PNG", 0)]
    [InlineData("a", "a1", -1)]
    [InlineData("", "a", -1)]
    [InlineData("12345678901234567890123", "12345678901234567890124", -1)]
    [InlineData("img007", "img7", 0)]
    [InlineData("a1b2", "a1b10", -1)]
    public void ComparesDigitsAsNumbers(string x, string y, int expected) =>
        Assert.Equal(expected, Math.Sign(NaturalComparer.Instance.Compare(x, y)));
}
