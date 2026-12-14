using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// The space between a text's paragraphs (spec PA-01; P3.14 plan, rulings 2 and 3), at size 10 on the layout test font,
// where a letter is 5 pt, a space 2.5 pt and a line 10 pt. A paragraph ends at every forced break but U+2028, and the
// spacing goes before a line that starts one, other than a fill's first line.
public sealed class ParagraphSpacingTests
{
    [Fact]
    public void SpacingFollowsEachParagraphButTheLast()
    {
        var layout = Fill(100, "ab\ncd\nef", new ParagraphFormat(Spacing: 6));

        Assert.Equal([0.0, 16, 32], layout.Lines.Select(line => line.Top));
        Assert.Equal(42, layout.Height);
    }

    [Theory]
    [InlineData("\n", 16)]
    [InlineData("\r", 16)]
    [InlineData("\r\n", 16)]
    [InlineData("\u000B", 16)]
    [InlineData("\u000C", 16)]
    [InlineData("\u0085", 16)]
    [InlineData("\u2029", 16)]
    [InlineData("\u2028", 10)]
    public void EveryForcedBreakButTheLineSeparatorEndsOne(string separator, double top)
    {
        var layout = Fill(100, "ab" + separator + "cd", new ParagraphFormat(Spacing: 6));

        Assert.Equal(2, layout.Lines.Count);
        Assert.Equal(top, layout.Lines[1].Top);
    }

    // "ab cd " fits 30 pt and "ab cd ef" doesn't, so the first paragraph wraps to two lines.
    [Fact]
    public void AWrappedLineIsntSpaced()
    {
        var layout = Fill(30, "ab cd ef\ngh", new ParagraphFormat(Spacing: 6));

        Assert.Equal([0.0, 10, 26], layout.Lines.Select(line => line.Top));
    }

    [Fact]
    public void AnEmptyParagraphIsSpacedToo()
    {
        var layout = Fill(100, "ab\n\ncd", new ParagraphFormat(Spacing: 6));

        Assert.Equal([0.0, 16, 32], layout.Lines.Select(line => line.Top));
    }

    [Fact]
    public void TheTextsLastLineHasNone()
    {
        var layout = Fill(100, "ab\n", new ParagraphFormat(Spacing: 6));

        Assert.Single(layout.Lines);
        Assert.Equal(10, layout.Height);
    }

    [Fact]
    public void AFillFromAParagraphStartsAtTheTop()
    {
        var layout = Prepare("ab\ncd", new ParagraphFormat(Spacing: 6)).Fill(100, 3);

        var line = Assert.Single(layout.Lines);
        Assert.Equal((0.0, 10.0), (line.Top, layout.Height));
    }

    // RG-01: at a line height of 1.17 each line is 11.7 pt, and a top is the heights before it, summed in order.
    [Fact]
    public void WithoutAFormatTheTopsAreTheHeightsSummed()
    {
        foreach (var format in new[] { null, new ParagraphFormat() })
        {
            var layout = Fill(100, "ab\ncd\nef", format, lineHeight: 1.17);

            var sum = 0.0;
            foreach (var line in layout.Lines)
            {
                Assert.Equal(sum, line.Top);
                sum += line.Height;
            }

            Assert.Equal(sum, layout.Height);
        }
    }

    private static PreparedParagraph Prepare(string text, ParagraphFormat? format, double? lineHeight = null) =>
        PreparedParagraph.Prepare(new Paragraph([new TextSpan(text, LayoutTestFont.Style(lineHeight: lineHeight))], TextAlignment.Left, format));

    private static TextLayout Fill(double width, string text, ParagraphFormat? format, double? lineHeight = null) =>
        Prepare(text, format, lineHeight).Fill(width);
}
