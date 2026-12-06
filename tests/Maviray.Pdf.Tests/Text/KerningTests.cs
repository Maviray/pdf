using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Fonts.Layout;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// Kerning in a prepared paragraph (P3 kerning, ligatures and benchmarks spec, KL-02; P3.3 plan, rulings 2 to 4), at size
// 10 on the layout test font: a letter is 5 pt and W 9 pt. Its GPOS kerns a letter then W by -100 units (-1 pt), and W
// then a letter by -50 (-0.5 pt).
public sealed class KerningTests
{
    private const ushort Letter = LayoutTestFont.Letter;
    private const ushort W = LayoutTestFont.WideW;
    private const ushort Acute = LayoutTestFont.CombiningAcute;

    private static readonly TrueTypeFont Kerned = WithGpos(TestLayoutBytes.KernPairs((Letter, W, -100), (W, Letter, -50)));

    [Fact]
    public void APairIsKernedAfterItsFirstGlyph()
    {
        var kerned = Line("aW", Kerned, kerning: true);
        var plain = Line("aW", Kerned, kerning: false);

        Assert.Equal(-1, kerned.Glyphs[0].ExtraAdvance, 9);
        Assert.Equal(4, kerned.Glyphs[1].X, 9);
        Assert.Equal(13, kerned.Width, 9);
        Assert.Equal(0, plain.Glyphs[0].ExtraAdvance);
        Assert.Equal(5, plain.Glyphs[1].X);
        Assert.Equal(14, plain.Width);
    }

    [Fact]
    public void EveryLookupAdds()
    {
        var font = LayoutTestFont.Create(b => b.Table("GPOS", new TestLayoutTable()
            .Lookup(2, 0, TestLayoutBytes.KernPairs((Letter, W, -100)))
            .Lookup(2, 0, TestLayoutBytes.KernPairs((Letter, W, -30)))
            .Feature("kern", [0, 1], "latn")
            .Build()));

        Assert.Equal(-1.3, Line("aW", font, kerning: true).Glyphs[0].ExtraAdvance, 9);
    }

    [Fact]
    public void TheLegacyTableKernsWithoutGpos()
    {
        var font = LayoutTestFont.Create(b => b.Table("kern", new TestKernBuilder().Subtable(0x0001, (Letter, W, -100)).Build()));

        var line = Line("aW", font, kerning: true);

        Assert.Equal(-1, line.Glyphs[0].ExtraAdvance, 9);
        Assert.Equal(13, line.Width, 9);
    }

    [Fact]
    public void ASecondAdvanceGoesAfterTheSecondGlyph()
    {
        var font = WithGpos(TestLayoutBytes.PairSets(4, 4, [Letter], [(W, new short[] { -100 }, new short[] { 20 })]));

        var line = Line("aWa", font, kerning: true);

        Assert.Equal(-1, line.Glyphs[0].ExtraAdvance, 9);
        Assert.Equal(0.2, line.Glyphs[1].ExtraAdvance, 9);
    }

    // The lookup ignores marks, so a, U+0301, W kerns as aW; the kerning goes after the mark, which stays over the a
    // (Review Focus 1).
    [Fact]
    public void AMarkTheLookupIgnoresIsSkipped()
    {
        var font = LayoutTestFont.Create(b => b
            .Table("GDEF", new TestGdefBuilder().GlyphClasses((Letter, 1), (Acute, 3), (W, 1)).Build())
            .Table("GPOS", new TestLayoutTable().Lookup(2, 0x0008, TestLayoutBytes.KernPairs((Letter, W, -100))).Feature("kern", [0], "latn").Build()));

        var line = Line("a\u0301W", font, kerning: true);

        Assert.Equal(0, line.Glyphs[0].ExtraAdvance);
        Assert.Equal(-1, line.Glyphs[1].ExtraAdvance, 9);
        Assert.Equal(4, line.Glyphs[2].X, 9);
    }

    [Fact]
    public void NothingIsKernedAcrossSpans()
    {
        var layout = PreparedParagraph.Prepare(new Paragraph([
            new TextSpan("a", LayoutTestFont.Style(font: Kerned, kerning: true)),
            new TextSpan("W", LayoutTestFont.Style(font: Kerned, kerning: true)),
        ])).Fill(double.PositiveInfinity);

        Assert.All(Glyphs(layout.Lines[0]), glyph => Assert.Equal(0, glyph.ExtraAdvance));
        Assert.Equal(14, layout.Lines[0].Width);
    }

    // '!' isn't in the span's font, so it falls back to a font that draws it as a letter: it isn't kerned with the W of
    // the span's own font, though each font kerns a letter then W.
    [Fact]
    public void NothingIsKernedAcrossFonts()
    {
        var fallback = LayoutTestFont.Create(b => b
            .Map('!', Letter)
            .Table("GPOS", new TestLayoutTable().Lookup(2, 0, TestLayoutBytes.KernPairs((Letter, W, -100))).Feature("kern", [0], "latn").Build()));
        var style = new SpanStyle(Kerned, 10, fallbacks: [fallback], kerning: true);

        var line = PreparedParagraph.Prepare(new Paragraph([new TextSpan("!W", style)])).Fill(double.PositiveInfinity).Lines[0];

        Assert.Equal(2, line.Runs.Count);
        Assert.All(Glyphs(line), glyph => Assert.Equal(0, glyph.ExtraAdvance));
    }

    // A span that doesn't kern lays out exactly as a font without layout tables does.
    [Fact]
    public void ASpanWithoutKerningIsUntouched()
    {
        const string Text = "aW Wa a\u0301W aaW\u00ADWa";
        foreach (var width in new[] { 12.0, 20, 31.5, double.PositiveInfinity })
        {
            var withTables = Fill(Text, Kerned, kerning: false, width);
            var without = Fill(Text, LayoutTestFont.Font, kerning: false, width);

            Assert.Equal(without.Width, withTables.Width);
            Assert.Equal(without.Lines.Select(l => (l.Start, l.Length, l.Width)), withTables.Lines.Select(l => (l.Start, l.Length, l.Width)));
            Assert.Equal(without.Lines.SelectMany(Glyphs), withTables.Lines.SelectMany(Glyphs));
        }
    }

    // Noto Sans Regular kerns AVATAR's pairs by -40, -40, -70, -70 and 0 units of 1,000: -2.2 pt at 10 pt (ruling 1).
    [Fact]
    public void NotoSansKernsAvatar()
    {
        var font = TestFonts.NotoSans("Regular");

        var kerned = Fill("AVATAR", font, kerning: true, double.PositiveInfinity).Width;
        var plain = Fill("AVATAR", font, kerning: false, double.PositiveInfinity).Width;

        Assert.Equal(-2.2, kerned - plain, 2);
    }

    internal static TrueTypeFont WithGpos(byte[] subtable) =>
        LayoutTestFont.Create(b => b.Table("GPOS", new TestLayoutTable().Lookup(2, 0, subtable).Feature("kern", [0], "latn").Build()));

    internal static TextLayout Fill(string text, TrueTypeFont font, bool kerning, double width, double letterSpacing = 0, TextAlignment alignment = TextAlignment.Left) =>
        PreparedParagraph.Prepare(new Paragraph([new TextSpan(text, LayoutTestFont.Style(font: font, letterSpacing: letterSpacing, kerning: kerning))], alignment)).Fill(width);

    internal static PositionedGlyph[] Glyphs(TextLine line) => [.. line.Runs.SelectMany(run => run.Glyphs)];

    private static (PositionedGlyph[] Glyphs, double Width) Line(string text, TrueTypeFont font, bool kerning)
    {
        var line = Assert.Single(Fill(text, font, kerning, double.PositiveInfinity).Lines);
        return (Glyphs(line), line.Width);
    }
}
