using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fonts.Layout;
using Maviray.Pdf.Tests.Text.Hyphenation;
using Maviray.Pdf.Text;
using Maviray.Pdf.Text.Hyphenation;

namespace Maviray.Pdf.Tests.Text;

// Hyphenated lines in a prepared paragraph (spec HY-01; P3.11 plan, rulings 7 and 8), at size 10 on the layout test
// font: a letter is 5 pt, a space 2.5 pt, and the hyphen, U+2010, 3.2 pt. The test patterns give hy-phen-ation,
// na-tion and of-fice. A point is a break opportunity that draws the span's hyphen, as a soft hyphen does.
public sealed class HyphenationLayoutTests
{
    private const ushort Hyphen = LayoutTestFont.Hyphen;
    private const int SoftHyphen = 0x00AD;

    private static readonly LiangPatterns English = TestHyphenationPatterns.English.Table;

    // The whole text is 72.5 pt. At 60, "the hyphen" and its hyphen, 50.7 pt, fit, and the whole word doesn't.
    [Fact]
    public void AWordSplitsOnlyWhenItDoesNotFit()
    {
        var split = Fill("the hyphenation", 60, English);
        var whole = Fill("the hyphenation", 72.5, English);

        Assert.Equal(["the hyphen", "ation"], Texts(split));
        Assert.Equal(50.7, split.Lines[0].Width, 9);
        Assert.Equal(["the hyphenation"], Texts(whole));
    }

    [Fact]
    public void TheHyphenIsTheSpansAndCopiesOutAsASoftHyphen()
    {
        var last = Glyphs(Fill("the hyphenation", 60, English).Lines[0])[^1];
        var minus = Glyphs(Fill("the hyphenation", 60, English, font: LayoutTestFont.Create(mapHyphen: false)).Lines[0])[^1];

        Assert.Equal((Hyphen, SoftHyphen), (last.GlyphId, last.CodePoint));
        Assert.Equal((LayoutTestFont.HyphenMinus, SoftHyphen), (minus.GlyphId, minus.CodePoint));
    }

    // a1w splits aaWaa after aa. With letter spacing 1, the a before the hyphen keeps its spacing, and gives back its
    // kerning with W, -1 pt, which pairs with the next line: 6 + 6 + 3.2 (Review Focus 4).
    [Fact]
    public void ALineAtAPointIsAsWideAsItIsDrawn()
    {
        var patterns = HyphenationPatterns.FromTex("en", TestHyphenationPatterns.Header(2, 2) + "\\patterns{ a1w }").Table;
        var kerned = KerningTests.WithGpos(TestLayoutBytes.KernPairs((LayoutTestFont.Letter, LayoutTestFont.WideW, -100)));

        var layout = Fill("aaWaa", 16, patterns, letterSpacing: 1, font: kerned, kerning: true);

        var line = layout.Lines[0];
        var glyphs = Glyphs(line);
        Assert.Equal("aa", Texts(layout)[0]);
        Assert.Equal(15.2, line.Width, 9);
        Assert.Equal(line.Width, glyphs[^1].X + 3.2, 9);
        Assert.Equal(1, glyphs[1].ExtraAdvance, 9);
    }

    // At 60 the first line is 50.7 pt, and its one space takes the 9.3 pt left, so the hyphen ends at the edge.
    [Fact]
    public void AJustifiedLineAtAPointIsJustified()
    {
        var line = Fill("the hyphenation", 60, English, TextAlignment.Justify).Lines[0];

        Assert.Equal(9.3, line.Stretch, 9);
        Assert.Equal(60, Glyphs(line)[^1].X + 3.2, 9);
    }

    // office's point, of-fice, falls inside the ffi ligature, so with ligatures the word is cut between clusters, with no
    // hyphen: o, ffi and c are 19 pt. Without them, of and its hyphen fit.
    [Fact]
    public void NoPointInsideALigature()
    {
        var ligated = Fill("office", 20, English, font: LigatureTestFont.Font, ligatures: true);
        var plain = Fill("office", 20, English, font: LigatureTestFont.Font);

        Assert.Equal(["offic", "e"], Texts(ligated));
        Assert.DoesNotContain(ligated.Lines, EndsInHyphen);
        Assert.Equal(["of", "fice"], Texts(plain));
        Assert.True(EndsInHyphen(plain.Lines[0]));
    }

    // The author's soft hyphen decides: the patterns would split phen-ation in the rest of the word too.
    [Fact]
    public void AnAuthorsSoftHyphenDecides()
    {
        var layout = Fill("hy\u00ADphenation", 50, English);

        Assert.Equal(["hy\u00AD", "phenation"], Texts(layout));
        Assert.True(EndsInHyphen(layout.Lines[0]));
    }

    // An author's soft hyphen decides between the break opportunities around it, other than its own. UAX #14 doesn't
    // break around an apostrophe or a digit between letters, so hyphenation takes no points in either text, and at 60,
    // where its soft hyphen's line doesn't fit, the word is cut, with no hyphen. Without the soft hyphen, the patterns
    // split it at hyphen- (P3.11 review).
    [Theory]
    [InlineData("hyphenation'ab\u00ADcd")]
    [InlineData("hyphenation1\u00ADcd")]
    public void ASoftHyphenDecidesUpToTheBreaksAroundIt(string text)
    {
        Assert.DoesNotContain(Fill(text, 60, English).Lines, EndsInHyphen);
        Assert.Contains(Fill(text.Replace("\u00AD", string.Empty, StringComparison.Ordinal), 60, English).Lines, EndsInHyphen);
    }

    // A run of letters ends at punctuation, so (hyphenation), hyphenates as hyphenation. The unmapped brackets draw as
    // .notdef, 5 pt, as a comma does.
    [Fact]
    public void PunctuationEndsTheRun() =>
        Assert.Equal(["(hy", "phen", "ation),"], Texts(Fill("(hyphenation),", 36, English)));

    // hyphen in one span and ation in the next are two runs: hyphen splits only at hy-phen, and nothing splits at the
    // spans' boundary. As one span, hyphen-ation fits at 45 (Review Focus 2).
    [Fact]
    public void AWordInTwoSpansIsHyphenatedPerSpan()
    {
        var style = Style(English);
        var two = PreparedParagraph.Prepare(new Paragraph([new TextSpan("hyphen", style), new TextSpan("ation", style)])).Fill(45);

        Assert.Equal(["hy", "phenation"], Texts(two));
        Assert.Equal(["hyphen", "ation"], Texts(Fill("hyphenation", 45, English)));
    }

    // At 40 the word doesn't fit, and its last point that does, hyphen-, comes before a cut between letters.
    [Fact]
    public void ACutPrefersAPoint()
    {
        var layout = Fill("hyphenation", 40, English);

        Assert.Equal(["hyphen", "ation"], Texts(layout));
        Assert.True(EndsInHyphen(layout.Lines[0]));
    }

    // Where no word splits, the patterns change nothing: the same ligatures, glyphs and lines (RG-01).
    [Fact]
    public void WhereNothingSplitsThePatternsChangeNothing()
    {
        const string Text = "office hyphenation nation";
        var with = Fill(Text, double.PositiveInfinity, English, font: LigatureTestFont.Font, ligatures: true);
        var without = Fill(Text, double.PositiveInfinity, null, font: LigatureTestFont.Font, ligatures: true);

        Assert.Equal(Glyphs(without.Lines[0]).Select(glyph => (glyph.GlyphId, glyph.X)), Glyphs(with.Lines[0]).Select(glyph => (glyph.GlyphId, glyph.X)));
        Assert.Equal(without.Lines[0].Width, with.Lines[0].Width);
    }

    private static SpanStyle Style(LiangPatterns? patterns, TrueTypeFont? font = null, double letterSpacing = 0, bool kerning = false, bool ligatures = false) =>
        new(font ?? LayoutTestFont.Font, 10, letterSpacing: letterSpacing, kerning: kerning, ligatures: ligatures, hyphenation: patterns);

    private static TextLayout Fill(string text, double width, LiangPatterns? patterns, TextAlignment alignment = TextAlignment.Left, double letterSpacing = 0, TrueTypeFont? font = null, bool kerning = false, bool ligatures = false) =>
        PreparedParagraph.Prepare(new Paragraph([new TextSpan(text, Style(patterns, font, letterSpacing, kerning, ligatures))], alignment)).Fill(width);

    // Each line's text, without the spaces it ends with.
    private static string[] Texts(TextLayout layout) =>
        [.. layout.Lines.Select(line => layout.Source.Text.Substring(line.Start, line.Length).TrimEnd(' '))];

    private static PositionedGlyph[] Glyphs(TextLine line) => [.. line.Runs.SelectMany(run => run.Glyphs)];

    private static bool EndsInHyphen(TextLine line) => Glyphs(line) is [.., var last] && last.CodePoint == SoftHyphen;
}
