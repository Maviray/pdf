using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// Font fallback per grapheme cluster (spec TX-04; P2.20 plan, rulings 1 to 6), at size 10. The primary is the layout
// test font: a letter is 5 pt, a space 2.5 pt and a line 10 pt (8 above the baseline). The fallback is the symbol test
// font: the check mark is 7 pt, its a 6 pt, and its lines would be 20 pt.
public sealed class FallbackTests
{
    private const string Check = "\u2713";

    [Fact]
    public void AClusterTheFirstFontCoversStaysInIt()
    {
        var runs = Runs(Fill("a" + Check + "a"));

        Assert.Equal([0, 1, 0], runs.Select(run => run.FontIndex));
        Assert.Equal(LayoutTestFont.Letter, runs[0].Glyphs[0].GlyphId);
        Assert.Equal(SymbolTestFont.Check, runs[1].Glyphs[0].GlyphId);
        Assert.Equal(5, runs[1].X, 9);
        Assert.Equal(12, runs[2].X, 9);
    }

    [Fact]
    public void TheFirstFontThatCoversAClusterDrawsIt()
    {
        var runs = Runs(Fill(Check + "a", style: Style(SymbolTestFont.Font, SymbolTestFont.Create(800))));

        Assert.Equal(1, runs[0].FontIndex);
        Assert.Equal(7, runs[1].X, 9);
    }

    [Fact]
    public void AClusterIsNeverSplitAcrossFonts()
    {
        var run = Assert.Single(Runs(Fill(Check + "\u0301")));

        Assert.Equal(1, run.FontIndex);
        Assert.Equal([SymbolTestFont.Check, SymbolTestFont.CombiningAcute], run.Glyphs.Select(glyph => glyph.GlyphId));
    }

    [Fact]
    public void AClusterNoFontCoversDrawsNotdefFromTheFirstFont()
    {
        var layout = Fill("a\u2605");

        var run = Assert.Single(Runs(layout));
        Assert.Equal(0, run.FontIndex);
        Assert.Equal(0, run.Glyphs[1].GlyphId);
        Assert.Equal([new MissingGlyph(0x2605, 0)], layout.Source.Missing);
    }

    [Fact]
    public void TabsAndIgnorablesStayWithTheFirstFont()
    {
        var runs = Runs(Fill("\t" + Check));

        Assert.Equal(0, runs[0].FontIndex);
        Assert.Equal(new PositionedGlyph(LayoutTestFont.Space, 0x09, 0, 0), runs[0].Glyphs[0]);
        Assert.Equal(1, runs[1].FontIndex);
    }

    [Fact]
    public void LineMetricsComeFromTheFirstFont()
    {
        var plain = Fill("aa").Lines[0];
        var mixed = Fill("a" + Check).Lines[0];

        Assert.Equal((10.0, 8.0), (plain.Height, plain.Baseline));
        Assert.Equal((plain.Height, plain.Baseline), (mixed.Height, mixed.Baseline));
    }

    [Fact]
    public void ASoftHyphenTakesItsHyphenFromTheFirstFontThatHasOne()
    {
        var style = new SpanStyle(NoHyphenFont(), 10, fallbacks: [LayoutTestFont.Font]);

        var layout = Fill("aaa\u00ADbbb", 18.5, style);

        var last = Runs(layout)[^1];
        Assert.Equal(1, last.FontIndex);
        Assert.Equal(LayoutTestFont.Hyphen, last.Glyphs[^1].GlyphId);
    }

    // TX-04 takes the hyphen from the first font that has U+2010 or U+002D, and inside that font T-07 prefers U+2010:
    // a primary with U+002D alone keeps its own hyphen-minus rather than the fallback's U+2010 (P2.20 review).
    [Fact]
    public void TheFirstFontWithEitherHyphenDrawsTheSoftHyphen()
    {
        var style = new SpanStyle(LayoutTestFont.Create(mapHyphen: false), 10, fallbacks: [LayoutTestFont.Font]);

        var layout = Fill("aaa\u00ADbbb", 18.5, style);

        var last = Runs(layout)[^1];
        Assert.Equal(0, last.FontIndex);
        Assert.Equal(LayoutTestFont.HyphenMinus, last.Glyphs[^1].GlyphId);
    }

    [Fact]
    public void UsesFontTellsWhichFontsDraw()
    {
        Assert.True(Fill("a" + Check).Source.UsesFont(0, 1));
        Assert.False(Fill("aa").Source.UsesFont(0, 1));
        Assert.True(Fill("aa").Source.UsesFont(0, 0));
    }

    [Fact]
    public void AJustifiedLineWithFallbackGlyphsEndsAtTheEdge()
    {
        var paragraph = new Paragraph([new TextSpan("aa " + Check + Check + " bb cc dd", Style())], TextAlignment.Justify);
        var layout = PreparedParagraph.Prepare(paragraph).Fill(40);

        var last = Runs(layout)[^1];
        Assert.Equal(40, last.Glyphs[^1].X + 5, 9);
    }

    [Fact]
    public void ASpanStyleRefusesANullFallback() =>
        Assert.Throws<ArgumentException>(() => new SpanStyle(LayoutTestFont.Font, 10, fallbacks: [null!]));

    [Fact]
    public void AClusterAcrossSpansTakesEachSpansFonts()
    {
        var paragraph = new Paragraph([new TextSpan("a", LayoutTestFont.Style()), new TextSpan("\u0301" + Check, Style())]);

        var runs = Runs(PreparedParagraph.Prepare(paragraph).Fill(100));

        Assert.Equal((1, 1), (runs[^1].SpanIndex, runs[^1].FontIndex));
        Assert.Equal(SymbolTestFont.Check, runs[^1].Glyphs[^1].GlyphId);
    }

    private static SpanStyle Style(params TrueTypeFont[] fallbacks) =>
        new(LayoutTestFont.Font, 10, fallbacks: fallbacks.Length == 0 ? [SymbolTestFont.Font] : fallbacks);

    private static TextLayout Fill(string text, double width = 100, SpanStyle? style = null) =>
        PreparedParagraph.Prepare(new Paragraph([new TextSpan(text, style ?? Style())])).Fill(width);

    private static List<GlyphRun> Runs(TextLayout layout) => [.. layout.Lines[0].Runs];

    /// <summary>A primary with letters and a space, 5 and 2.5 pt at size 10, and neither U+2010 nor U+002D.</summary>
    private static TrueTypeFont NoHyphenFont()
    {
        var builder = new TestFontBuilder()
            .ClearGlyphs()
            .SimpleGlyph(500, 50, 0, 450, 700) // 0 .notdef
            .EmptyGlyph(250) // 1 space
            .SimpleGlyph(500, 0, 0, 500, 700) // 2 letter
            .Map(0x0020, 1);
        foreach (var c in "abcdefghijklmnopqrstuvwxyz")
        {
            builder.Map(c, 2);
        }

        return TrueTypeFont.Load(builder.Build());
    }
}
