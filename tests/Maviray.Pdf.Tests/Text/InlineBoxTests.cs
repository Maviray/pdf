using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// An element's box in a text's line (spec IE-01; P3.15 plan, ruling 1), at size 10 on the layout test font, where a
// letter is 5 pt, a space 2.5 pt and a line 10 pt, 8 above its baseline. A box stands on the baseline and is 5 high, so
// it leaves the line's height alone. Its span is one U+FFFC, which UAX #14 breaks around as an object; its cluster draws
// nothing, is as wide as the box, and on a line is a run with no glyphs at the box's left edge.
public sealed class InlineBoxTests
{
    [Fact]
    public void ABoxTakesItsWidthInTheLine()
    {
        var line = Assert.Single(Fill(100, Text("ab"), Box(20), Text("cd")).Lines);

        Assert.Equal(40, line.Width);
        Assert.Equal(new[] { (0, 0.0, 2), (1, 10.0, 0), (2, 30.0, 2) }, Runs(line));
    }

    [Fact]
    public void ALineBreaksBeforeAndAfterABox()
    {
        var lines = Fill(25, Text("ab"), Box(20), Text("cd")).Lines;

        Assert.Equal(new[] { (0, 2), (2, 1), (3, 2) }, lines.Select(line => (line.Start, line.Length)).ToArray());
        Assert.Equal(new[] { (1, 0.0, 0) }, Runs(lines[1]));
    }

    // UAX #14 keeps an opening bracket with what follows it (LB14) and a closing one with what precedes it (LB13).
    [Fact]
    public void UaxKeepsBracketsWithABox()
    {
        var lines = Fill(30, Text("ab ("), Box(10), Text(") cd")).Lines;

        Assert.Equal(new[] { (0, 3, 10.0), (3, 4, 20.0), (7, 2, 10.0) }, lines.Select(line => (line.Start, line.Length, line.Width)).ToArray());
    }

    // The line is "aa ", the box and " bb ", 35 wide: its two spaces share the 10 pt left, and the box is a word.
    [Fact]
    public void JustificationStretchesTheSpacesAroundABox()
    {
        var line = Fill(45, TextAlignment.Justify, Text("aa "), Box(10), Text(" bb cc dd")).Lines[0];

        Assert.Equal(10, line.Stretch);
        Assert.Equal(17.5, line.Runs.Single(run => run.SpanIndex == 1).X);
        Assert.Equal(45, line.Runs[^1].Glyphs[^1].X + 5);
    }

    // The line is the box and " bb cc ", 35 wide: the box is its first word, so the space after it shares the 5 pt left.
    [Fact]
    public void ASpaceAfterABoxAtALinesStartStretches()
    {
        var line = Fill(40, TextAlignment.Justify, Box(10), Text(" bb cc dd ee")).Lines[0];

        Assert.Equal(5, line.Stretch);
        Assert.Equal(15, line.Runs.Single(run => run.SpanIndex == 1).Glyphs[1].X);
    }

    // b keeps its letter spacing before the box, which takes none, though its style has some.
    [Fact]
    public void ABoxIsntLetterSpaced()
    {
        var spaced = LayoutTestFont.Style(letterSpacing: 1);
        var line = Assert.Single(Fill(100, Text("ab", spaced), Box(10, style: spaced), Text("cd", spaced)).Lines);

        Assert.Equal(new[] { 0.0, 6, 22, 28 }, line.Runs.SelectMany(run => run.Glyphs).Select(glyph => glyph.X).ToArray());
        Assert.Equal(12, line.Runs.Single(run => run.SpanIndex == 1).X);
        Assert.Equal(33, line.Width);
    }

    // The layout test font doesn't map U+FFFC.
    [Fact]
    public void NothingOfTheTextIsDrawnForABox()
    {
        var prepared = Prepare(Text("ab"), Box(20), Text("cd"));
        var line = Assert.Single(prepared.Fill(100).Lines);

        Assert.Empty(prepared.Missing);
        Assert.Empty(prepared.GlyphsAt(2));
        Assert.DoesNotContain(line.Runs.SelectMany(run => run.Glyphs), glyph => glyph.CodePoint == ObjectReplacement);
    }

    // A mark after U+FFFC would join its cluster (GB9); after a box it starts a cluster of its own, with no break before it.
    [Fact]
    public void AMarkAfterABoxIsAClusterOfItsOwn()
    {
        var prepared = Prepare(Box(10), Text((char)0x0301 + "b"));
        var line = Assert.Single(prepared.Fill(100).Lines);

        Assert.True(prepared.IsClusterStart(1));
        Assert.Equal((0, 3), (line.Start, line.Length));
    }

    [Fact]
    public void TheNaturalWidthCountsABox()
    {
        var layout = Fill(double.PositiveInfinity, Text("ab"), Box(20), Text("cd"));

        Assert.Equal(40, layout.Width);
    }

    // The line is "ab", the box and "cd ": "ab", the box and the ellipsis are 45 pt, so the box is dropped with "cd".
    [Fact]
    public void ALimitDropsABoxWhole()
    {
        var line = Assert.Single(Prepare(Text("ab"), Box(20), Text("cd ef\ngh")).Fill(40, 0, 1).Lines);

        Assert.Equal("ab...", Glyphs(line));
        Assert.Equal(25, line.Width);
        Assert.DoesNotContain(line.Runs, run => run.Glyphs.Count == 0);
    }

    // As above, with the box 50 high: in each alignment the line is as high as what it keeps, "ab" and the ellipsis, not
    // as the box it drops (P3.15's final review, minor 1).
    [Theory]
    [InlineData(InlineAlignment.Baseline)]
    [InlineData(InlineAlignment.Middle)]
    [InlineData(InlineAlignment.Top)]
    public void ABoxALimitDropsLeavesItsLinesHeight(InlineAlignment alignment)
    {
        var line = Assert.Single(Prepare(Text("ab"), Box(20, 50, alignment: alignment), Text("cd ef\ngh")).Fill(40, 0, 1).Lines);

        Assert.Equal("ab...", Glyphs(line));
        Assert.Equal((10.0, 8.0), (line.Height, line.Baseline));
    }

    // The line keeps "a", a Top box 6 high and "b", and drops a Top box 50 high: only the box it keeps hangs from its top.
    [Fact]
    public void OnlyTheTopBoxesALineKeepsHang()
    {
        var top = InlineAlignment.Top;
        var line = Assert.Single(Prepare(Text("a"), Box(5, 6, alignment: top), Text("b"), Box(20, 50, alignment: top), Text("cd ef\ngh")).Fill(40, 0, 1).Lines);

        Assert.Equal("ab...", Glyphs(line));
        Assert.Equal((10.0, 8.0), (line.Height, line.Baseline));
    }

    // The line is "ab" and the box, its last drawn cluster, so the ellipsis is the box's span's.
    [Fact]
    public void AnEllipsisAfterABoxIsInItsSpan()
    {
        var line = Assert.Single(Prepare(Text("ab"), Box(5), Text("cdefgh ij")).Fill(35, 0, 1).Lines);

        Assert.Equal(new[] { (0, 0.0, 2), (1, 10.0, 0), (1, 15.0, 3) }, Runs(line));
        Assert.Equal("ab...", Glyphs(line));
        Assert.Equal(30, line.Width);
    }

    private const int ObjectReplacement = 0xFFFC;

    private static TextSpan Text(string text, SpanStyle? style = null) => new(text, style ?? LayoutTestFont.Style());

    private static InlineSpan Box(double width, double height = 5, SpanStyle? style = null, InlineAlignment alignment = InlineAlignment.Baseline) =>
        new(style ?? LayoutTestFont.Style(), 0, alignment, width, height);

    private static PreparedParagraph Prepare(params TextSpan[] spans) => PreparedParagraph.Prepare(new Paragraph(spans));

    private static TextLayout Fill(double width, params TextSpan[] spans) => Prepare(spans).Fill(width);

    private static TextLayout Fill(double width, TextAlignment alignment, params TextSpan[] spans) =>
        PreparedParagraph.Prepare(new Paragraph(spans, alignment)).Fill(width);

    private static (int Span, double X, int Glyphs)[] Runs(TextLine line) => [.. line.Runs.Select(run => (run.SpanIndex, run.X, run.Glyphs.Count))];

    private static string Glyphs(TextLine line) => string.Concat(line.Runs.SelectMany(run => run.Glyphs).Select(glyph => char.ConvertFromUtf32(glyph.CodePoint)));
}
