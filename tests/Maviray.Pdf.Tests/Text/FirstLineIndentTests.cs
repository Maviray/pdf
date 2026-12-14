using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// A paragraph's first-line indent (spec PA-01; P3.14 plan, rulings 2 and 4), at size 10 on the layout test font, where a
// letter is 5 pt and a space 2.5 pt, with an indent of 10 unless a test says otherwise. A paragraph's first line starts
// that far to the right and is that much shorter, in left-aligned and justified text.
public sealed class FirstLineIndentTests
{
    // "ab cd " is 22.5 pt and fits the 30 pt left; "ab cd ef" is 35 pt and doesn't. Without the indent, it fits 40 pt.
    [Fact]
    public void TheFirstLineIsMovedAndShortened()
    {
        var layout = Fill(40, "ab cd ef gh", Indent(10));

        Assert.Equal(["ab cd ", "ef gh"], Texts(layout));
        Assert.Equal((10.0, 10.0), (layout.Lines[0].Offset, layout.Lines[0].Runs[0].Glyphs[0].X));
        Assert.Equal(0, layout.Lines[1].Offset);
        Assert.Equal("ab cd ef ", Texts(Fill(40, "ab cd ef gh", null))[0]);
    }

    [Fact]
    public void EachParagraphsFirstLineIsIndented()
    {
        var layout = Fill(100, "ab\ncd\u2028ef", Indent(10));

        Assert.Equal([10.0, 10, 0], layout.Lines.Select(line => line.Offset));
    }

    // "aa bb " is 22.5 pt in the 30 pt left, so its one space between words takes the 7.5 pt the line lacks.
    [Fact]
    public void AJustifiedFirstLineIsJustifiedInWhatIsLeft()
    {
        var line = Fill(40, "aa bb cc dd ee", Indent(10), TextAlignment.Justify).Lines[0];

        Assert.Equal((0, 6), (line.Start, line.Length));
        Assert.Equal((10.0, 7.5), (line.Offset, line.Stretch));
        var last = line.Runs[^1].Glyphs[^1];
        Assert.Equal(40, last.X + 5, 9);
    }

    [Theory]
    [InlineData("Center")]
    [InlineData("Right")]
    public void CentredAndRightAlignedTextIgnoreIt(string alignment)
    {
        var aligned = Enum.Parse<TextAlignment>(alignment);
        var indented = Fill(40, "ab cd ef gh", Indent(10), aligned);
        var plain = Fill(40, "ab cd ef gh", null, aligned);

        Assert.Equal(Texts(plain), Texts(indented));
        Assert.Equal(plain.Lines.Select(line => line.Offset), indented.Lines.Select(line => line.Offset));
    }

    [Fact]
    public void AFillFromInsideAParagraphIsntIndented()
    {
        var wrapped = Prepare("ab cd ef gh", Indent(10));
        var second = wrapped.Fill(40).Lines[1].Start;

        Assert.Equal(0, wrapped.Fill(40, second).Lines[0].Offset);
        Assert.Equal(10, Prepare("ab\ncd", Indent(10)).Fill(40, 3).Lines[0].Offset);
    }

    // "abcd ef" is 32.5 pt after the 10 pt indent, and "gh" goes on in its paragraph after U+2028.
    [Fact]
    public void TheNaturalWidthCountsTheIndent()
    {
        var paragraph = Prepare("abcd ef\u2028gh", Indent(10));
        var natural = paragraph.Fill(double.PositiveInfinity);

        Assert.Equal(42.5, natural.Width);
        Assert.Equal(Texts(natural), Texts(paragraph.Fill(natural.Width)));
    }

    // T-08: nothing fits the 40 pt less the indent, so the first line is cut to one cluster, which overflows.
    [Fact]
    public void AnIndentPastTheWidthLeavesTheFirstLineOneCluster()
    {
        var layout = Fill(40, "ab cd", Indent(50));

        Assert.Equal(["a", "b cd"], Texts(layout));
        Assert.Equal([50.0, 0], layout.Lines.Select(line => line.Offset));
    }

    private static ParagraphFormat Indent(double indent) => new(Indent: indent);

    private static List<string> Texts(TextLayout layout) =>
        [.. layout.Lines.Select(line => layout.Source.Text.Substring(line.Start, line.Length))];

    private static PreparedParagraph Prepare(string text, ParagraphFormat? format, TextAlignment alignment = TextAlignment.Left) =>
        PreparedParagraph.Prepare(new Paragraph([new TextSpan(text, LayoutTestFont.Style())], alignment, format));

    private static TextLayout Fill(double width, string text, ParagraphFormat? format, TextAlignment alignment = TextAlignment.Left) =>
        Prepare(text, format, alignment).Fill(width);
}
