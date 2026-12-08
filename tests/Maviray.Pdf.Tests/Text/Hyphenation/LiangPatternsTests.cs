namespace Maviray.Pdf.Tests.Text.Hyphenation;

// Liang's algorithm over a lowercased word (spec HY-01; P3.11 plan, rulings 4 and 5): the points are the indices between
// the word's letters where the patterns' highest value is odd, kept only past each end's minimum.
public sealed class LiangPatternsTests
{
    [Theory]
    [InlineData("hyphenation", new[] { 2, 6 })]
    [InlineData("nation", new[] { 2 })]
    [InlineData("office", new[] { 2 })]
    [InlineData("table", new[] { 2 })]
    [InlineData("hyph", new int[0])]
    public void ThePatternsGiveLiangsPoints(string word, int[] points) =>
        Assert.Equal(points, TestHyphenationPatterns.English.Table.Points(word));

    // a1b and b1c give the points 1 and 2 of abc. With the default minimums, 2 and 3, neither has enough letters on
    // both sides; with 1 and 1, both do.
    [Fact]
    public void TheMinimumsDropPointsNearTheEnds()
    {
        var defaults = HyphenationPatterns.FromTex("en", "\\patterns{ a1b b1c }").Table;
        var loose = HyphenationPatterns.FromTex("en", TestHyphenationPatterns.Header(1, 1) + "\\patterns{ a1b b1c }").Table;

        Assert.Equal((2, 3), (defaults.LeftMin, defaults.RightMin));
        Assert.Empty(defaults.Points("abc"));
        Assert.Equal([1, 2], loose.Points("abc"));
    }

    // An exception gives its own points, in place of the patterns', and the minimums apply to it too.
    [Fact]
    public void AnExceptionReplacesThePatterns()
    {
        var table = HyphenationPatterns.FromTex("en", "\\patterns{ a1b }\n\\hyphenation{ ab-cd-efg a-bcdef }").Table;

        Assert.Equal([2, 4], table.Points("abcdefg"));
        Assert.Empty(table.Points("abcdef"));
    }

    // A pattern at a word's edge, marked by a dot, matches only there.
    [Fact]
    public void ADotMatchesOnlyAtTheEdge()
    {
        var table = HyphenationPatterns.FromTex("en", TestHyphenationPatterns.Header(1, 1) + "\\patterns{ .a1b }").Table;

        Assert.Equal([1], table.Points("abab"));
        Assert.Empty(table.Points("cabab"));
    }
}
