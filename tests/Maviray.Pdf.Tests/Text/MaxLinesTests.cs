using Maviray.Pdf.Fonts;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// A text's line limit (spec PA-02; P3.14 plan, ruling 5), at size 10 on the layout test font, where a letter and a full
// stop are 5 pt, a space 2.5 pt and W 9 pt, so its ellipsis, three full stops, is 15 pt. The ellipsis font maps U+2026
// to W, so its ellipsis is 9 pt. When text is left after the limit's last line, that line drops whole clusters from its
// end until its text and the ellipsis fit, and ends in the ellipsis.
public sealed class MaxLinesTests
{
    private static readonly TrueTypeFont EllipsisFont = LayoutTestFont.Create(b => b.Map(0x2026, LayoutTestFont.WideW));

    // P3.14's final review: the bare font has neither U+2026 nor a full stop, so its ellipsis draws nothing and the cut
    // line just ends, as a line of what it keeps.
    private static readonly TrueTypeFont BareFont = LayoutTestFont.Create(b => b.Map('.', 0));

    [Fact]
    public void TheFirstLinesAreKept()
    {
        var layout = Fill(100, 2, "ab\ncd\nef");

        Assert.Equal(2, layout.Lines.Count);
        Assert.Equal("cd...", Text(layout.Lines[1]));
        Assert.Equal(25, layout.Lines[1].Width);
    }

    [Fact]
    public void NothingDroppedNothingChanges()
    {
        foreach (var (text, limit) in new[] { ("ab\ncd", 2), ("ab\ncd", 5), ("ab\n", 1) })
        {
            var whole = Prepare(text).Fill(100);
            var limited = Fill(100, limit, text);

            Assert.Equal(whole.Lines.Select(line => (line.Start, line.Length, line.Width)), limited.Lines.Select(line => (line.Start, line.Length, line.Width)));
            Assert.Equal(whole.Lines.SelectMany(Glyphs), limited.Lines.SelectMany(Glyphs));
        }
    }

    // Blank lines, and lines of spaces only, aren't text a reader misses, so dropping them adds no ellipsis (P3.14's
    // final review): the kept line is the whole text's first line.
    [Theory]
    [InlineData("ab\n\n")]
    [InlineData("ab\r\n\r\n")]
    [InlineData("ab\n\n\n")]
    [InlineData("ab\n \n")]
    [InlineData("ab\n\t\n")]
    [InlineData("ab\u2028\n")]
    public void DroppedBlankLinesGetNoEllipsis(string text)
    {
        var whole = Prepare(text).Fill(100).Lines[0];
        var line = Assert.Single(Fill(100, 1, text).Lines);

        Assert.Equal("ab", Text(line));
        Assert.Equal((whole.Start, whole.Length, whole.Width), (line.Start, line.Length, line.Width));
    }

    // Text after the blank lines is still dropped text.
    [Fact]
    public void TextAfterBlankLinesGetsTheEllipsis()
    {
        var line = Assert.Single(Fill(100, 1, "ab\n \ncd").Lines);

        Assert.Equal("ab...", Text(line));
    }

    // The line is "abcd ", and "abcd" and the ellipsis are 35 pt: "abc" and the ellipsis fit 30.
    [Fact]
    public void ClustersAreDroppedUntilTheEllipsisFits()
    {
        var line = Assert.Single(Fill(30, 1, "abcd efgh").Lines);

        Assert.Equal("abc...", Text(line));
        Assert.Equal((30.0, 3), (line.Width, line.Length));
    }

    [Fact]
    public void TrailingSpacesGoBeforeTheEllipsis()
    {
        var line = Assert.Single(Fill(25, 1, "ab cdef").Lines);

        Assert.Equal("ab...", Text(line));
        Assert.Equal(10, Glyphs(line)[2].X);
        Assert.Equal(25, line.Width);
    }

    [Fact]
    public void AFontsEllipsisIsUsed()
    {
        var line = Assert.Single(Fill(30, 1, ("abcd efgh", LayoutTestFont.Style(font: EllipsisFont))).Lines);

        Assert.Equal("abcd\u2026", Text(line));
        Assert.Equal(20, Glyphs(line)[4].X);
        Assert.Equal(29, line.Width);
    }

    [Fact]
    public void AFallbacksEllipsisIsUsed()
    {
        var style = new SpanStyle(LayoutTestFont.Font, 10, fallbacks: [EllipsisFont]);

        var line = Assert.Single(Fill(30, 1, ("abcd efgh", style)).Lines);

        var run = line.Runs[^1];
        Assert.Equal((1, 0x2026), (run.FontIndex, run.Glyphs[^1].CodePoint));
        Assert.Equal(29, line.Width);
    }

    // a and b are 6 pt with their letter spacing, which b keeps before the full stops; the last full stop has none.
    [Fact]
    public void TheFullStopsAreLetterSpaced()
    {
        var line = Fill(100, 1, ("ab\ncd", LayoutTestFont.Style(letterSpacing: 1))).Lines[0];
        var glyphs = Glyphs(line);

        Assert.Equal([0.0, 6, 12, 18, 24], glyphs.Select(glyph => glyph.X));
        Assert.Equal([1.0, 1, 0], glyphs[2..].Select(glyph => glyph.ExtraAdvance));
        Assert.Equal(29, line.Width);
    }

    // "ab " is 12.5 pt at size 10, and at size 20 a letter and a full stop are 10 pt: "ab cd" and the ellipsis fit 70.
    [Fact]
    public void TheEllipsisTakesTheLastSpansStyle()
    {
        var line = Assert.Single(Fill(70, 1, ("ab ", LayoutTestFont.Style()), ("cdef gh", LayoutTestFont.Style(size: 20))).Lines);

        Assert.Equal("ab cd...", Text(line));
        var run = line.Runs[^1];
        Assert.Equal(1, run.SpanIndex);
        Assert.Equal([32.5, 42.5, 52.5], run.Glyphs.Skip(2).Select(glyph => glyph.X));
        Assert.Equal(62.5, line.Width);
    }

    // Review Focus 3: the superscript's glyph size is 5 pt, so its letters and full stops are 2.5 pt.
    [Fact]
    public void ARaisedSpansEllipsisIsItsGlyphSize()
    {
        var font = LayoutTestFont.Create(b => b.Scripts(500, 200, 500, 500));
        var raised = new SpanStyle(font, 10, script: ScriptPosition.Superscript);

        var line = Fill(100, 1, ("x", new SpanStyle(font, 10)), ("ab\ncd", raised)).Lines[0];

        var run = line.Runs[^1];
        Assert.Equal(1, run.SpanIndex);
        Assert.Equal([10.0, 12.5, 15], run.Glyphs.Skip(2).Select(glyph => glyph.X));
        Assert.Equal(17.5, line.Width);
    }

    // The line ends at the soft hyphen, where "abc" and its hyphen fit 20 pt; with the ellipsis, "ab" is what fits.
    [Fact]
    public void ASoftHyphensLineEndsInTheEllipsisInstead()
    {
        var line = Fill(20, 1, ("abc\u00ADdef gh", LayoutTestFont.Style(font: EllipsisFont))).Lines[0];

        Assert.Equal("ab\u2026", Text(line));
        Assert.Equal(19, line.Width);
    }

    // The ffi ligature is 9 pt, so with the ellipsis it overflows 10 pt, but it stays whole.
    [Fact]
    public void TheLeastKeptIsAWholeLigature()
    {
        var line = Fill(10, 1, ("ffi bb", Ligated())).Lines[0];

        Assert.Equal(LigatureTestFont.FFI, Glyphs(line)[0].GlyphId);
        Assert.Equal((3, 24.0), (line.Length, line.Width));
    }

    // "affi" and the ellipsis are 29 pt, and an end inside the ligature moves before it, to "a".
    [Fact]
    public void ALigatureIsDroppedWhole()
    {
        var line = Fill(25, 1, ("affib cd", Ligated())).Lines[0];

        Assert.Equal("a...", Text(line));
        Assert.Equal(1, line.Length);
    }

    [Fact]
    public void AtLeastOneClusterStays()
    {
        var line = Fill(10, 1, "Wa Wb").Lines[0];

        Assert.Equal("W...", Text(line));
        Assert.Equal(24, line.Width);
    }

    [Fact]
    public void AnEmptyLastLineIsTheEllipsisAlone()
    {
        var layout = Fill(100, 2, "ab\n\ncd");

        Assert.Equal("...", Text(layout.Lines[1]));
        Assert.Equal(15, layout.Lines[1].Width);
    }

    // "aa bb" and the ellipsis are 37.5 pt, and the line isn't spread to 40.
    [Fact]
    public void TheEllipsisLineIsntJustified()
    {
        var line = Assert.Single(Fill(40, 1, TextAlignment.Justify, ("aa bb cc dd ee ff", LayoutTestFont.Style())).Lines);

        Assert.Equal("aa bb...", Text(line));
        Assert.Equal(0, line.Stretch);
    }

    // Review Focus 1: "cdef" and the ellipsis are 35 pt, and a fill at 35 pt gives the same lines.
    [Fact]
    public void TheNaturalWidthHoldsTheEllipsis()
    {
        var paragraph = Prepare("ab\ncdef\ngh");
        var natural = paragraph.Fill(double.PositiveInfinity, 0, 2);
        var again = paragraph.Fill(natural.Width, 0, 2);

        Assert.Equal(35, natural.Width);
        Assert.Equal(natural.Lines.Select(line => (line.Start, line.Length)), again.Lines.Select(line => (line.Start, line.Length)));
        Assert.Equal(natural.Lines.SelectMany(Glyphs), again.Lines.SelectMany(Glyphs));
    }

    // "aa bb cc" is 35 pt, kept whole, and isn't spread to 40.
    [Fact]
    public void WithoutAnEllipsisTheCutLineIsntJustified()
    {
        var line = Assert.Single(Fill(40, 1, TextAlignment.Justify, ("aa bb cc dd ee ff", LayoutTestFont.Style(font: BareFont))).Lines);

        Assert.Equal("aa bb cc", Text(line));
        Assert.Equal((35.0, 0.0), (line.Width, line.Stretch));
    }

    // "abc" and its hyphen fit 20 pt, but the cut line draws no hyphen.
    [Fact]
    public void WithoutAnEllipsisTheCutLineDrawsNoHyphen()
    {
        var line = Assert.Single(Fill(20, 1, ("abc\u00ADdef gh", LayoutTestFont.Style(font: BareFont))).Lines);

        Assert.Equal("abc", Text(line));
        Assert.Equal(15, line.Width);
    }

    // With nothing after it, b drops its letter spacing, as a line's last cluster does.
    [Fact]
    public void WithoutAnEllipsisTheLastClusterDropsItsLetterSpacing()
    {
        var line = Fill(100, 1, ("ab\ncd", LayoutTestFont.Style(letterSpacing: 1, font: BareFont))).Lines[0];

        Assert.Equal("ab", Text(line));
        Assert.Equal(0, Glyphs(line)[1].ExtraAdvance);
        Assert.Equal(11, line.Width);
    }

    [Fact]
    public void ALimitOfZeroKeepsNothing()
    {
        var layout = Prepare("ab").Fill(100, 0, 0);

        Assert.Empty(layout.Lines);
        Assert.Equal(0, layout.Height);
        Assert.Throws<ArgumentOutOfRangeException>(() => Prepare("ab").Fill(100, 0, -1));
    }

    private static SpanStyle Ligated() => LayoutTestFont.Style(font: LigatureTestFont.Font, ligatures: true);

    private static string Text(TextLine line) => string.Concat(Glyphs(line).Select(glyph => char.ConvertFromUtf32(glyph.CodePoint)));

    private static PositionedGlyph[] Glyphs(TextLine line) => [.. line.Runs.SelectMany(run => run.Glyphs)];

    private static PreparedParagraph Prepare(string text) => PreparedParagraph.Prepare(new Paragraph([new TextSpan(text, LayoutTestFont.Style())]));

    private static TextLayout Fill(double width, int limit, string text) => Prepare(text).Fill(width, 0, limit);

    private static TextLayout Fill(double width, int limit, params (string Text, SpanStyle Style)[] spans) => Fill(width, limit, TextAlignment.Left, spans);

    private static TextLayout Fill(double width, int limit, TextAlignment alignment, params (string Text, SpanStyle Style)[] spans) =>
        PreparedParagraph.Prepare(new Paragraph(spans.Select(span => new TextSpan(span.Text, span.Style)), alignment)).Fill(width, 0, limit);
}
