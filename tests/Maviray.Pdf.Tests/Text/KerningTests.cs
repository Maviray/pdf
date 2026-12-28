using System.Diagnostics;
using System.Reflection;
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

    // A superscript at 10 on a font whose script values fall back is set at 6.5 pt, and kerned at that size (P3.13 plan,
    // ruling 2).
    [Fact]
    public void ARaisedSpanIsKernedAtItsGlyphSize()
    {
        var raised = Positions(new SpanStyle(Kerned, 10, kerning: true, script: ScriptPosition.Superscript));
        var plain = Positions(new SpanStyle(Kerned, 6.5, kerning: true));

        Assert.Equal(plain, raised);

        static double[] Positions(SpanStyle style) =>
            [.. Glyphs(Assert.Single(PreparedParagraph.Prepare(new Paragraph([new TextSpan("aWaW", style)])).Fill(double.PositiveInfinity).Lines))
                .Select(glyph => Math.Round(glyph.X, 9))];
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

    // P3.3's deferred minor (P3.4 plan, Task 7): a soft hyphen has no glyph, so it resolves to the span's own font, which
    // maps only the space, A and B. It doesn't end the run of the kerned fallback that draws a and W, so they kern.
    [Fact]
    public void AFallbackRunKernsAcrossASoftHyphen()
    {
        var style = new SpanStyle(TrueTypeFont.Load(new TestFontBuilder().Build()), 10, fallbacks: [Kerned], kerning: true);

        var line = Assert.Single(PreparedParagraph.Prepare(new Paragraph([new TextSpan("a\u00ADW", style)])).Fill(double.PositiveInfinity).Lines);

        var glyphs = Glyphs(line);
        Assert.Equal([Letter, W], glyphs.Select(glyph => glyph.GlyphId));
        Assert.Equal(-1, glyphs[0].ExtraAdvance, 9);
    }

    // P3.3's deferred minor (P3.4 plan, Task 7): kerning a font with no kerning data allocates nothing, and kerning one
    // with it allocates only its result, where it sums the font units too (P3.5 plan, Task 6a). CI runs these in Release,
    // which the package ships.
    [Fact]
    public void MeasuringAFontWithoutKerningAllocatesNothing()
    {
        SkipUnlessOptimized();
        var (spans, codePointSpans, codePointFonts, glyphStarts, glyphs) = TwoLetters(LayoutTestFont.Font);
        _ = GlyphKerning.Measure(spans, codePointSpans, codePointFonts, glyphStarts, glyphs);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var kerning = GlyphKerning.Measure(spans, codePointSpans, codePointFonts, glyphStarts, glyphs);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Empty(kerning);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void MeasuringAllocatesOnlyItsArrays()
    {
        SkipUnlessOptimized();
        var (spans, codePointSpans, codePointFonts, glyphStarts, glyphs) = TwoLetters(Kerned);
        _ = GlyphKerning.Measure(spans, codePointSpans, codePointFonts, glyphStarts, glyphs);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var kerning = GlyphKerning.Measure(spans, codePointSpans, codePointFonts, glyphStarts, glyphs);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        before = GC.GetAllocatedBytesForCurrentThread();
        var points = new double[2];
        var expected = GC.GetAllocatedBytesForCurrentThread() - before;
        GC.KeepAlive(points);

        Assert.Equal(-1, kerning[0], 9);
        Assert.Equal(expected, allocated);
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

    // The line ends at the zero-width space after W: W's kerning with the a that starts the next line is given back.
    [Fact]
    public void ALineGivesBackItsLastKerning()
    {
        var layout = Fill("aW\u200Ba", Kerned, kerning: true, 13);

        Assert.Equal(2, layout.Lines.Count);
        Assert.Equal(13, layout.Lines[0].Width, 9);
        Assert.Equal(0, Glyphs(layout.Lines[0])[1].ExtraAdvance);
    }

    // a, a soft hyphen and W, with letter spacing 1: broken at the soft hyphen, the hyphen follows a with its spacing but
    // without the pair's -1 pt, which belongs to the W on the next line (Review Focus 2). Unbroken, they cancel out.
    [Fact]
    public void ASoftHyphenBetweenAPairDropsItsKerning()
    {
        var broken = Fill("a\u00ADW", Kerned, kerning: true, 10, letterSpacing: 1);
        var whole = Fill("a\u00ADW", Kerned, kerning: true, double.PositiveInfinity, letterSpacing: 1);

        var first = Glyphs(broken.Lines[0]);
        Assert.Equal(1, first[0].ExtraAdvance, 9);
        Assert.Equal(6, first[1].X, 9);
        Assert.Equal(9.2, broken.Lines[0].Width, 9);
        Assert.Equal(0, Glyphs(whole.Lines[0])[0].ExtraAdvance, 9);
        Assert.Equal(14, whole.Lines[0].Width, 9);
    }

    // A space then a letter kerns -30 units: a stretched space keeps its -0.3 pt and takes its share on top, and the
    // justified line ends at the edge, with letter spacing or without (Review Focus 4).
    [Theory]
    [InlineData(0)]
    [InlineData(0.5)]
    public void JustificationSharesTheWidthOnTopOfKerning(double letterSpacing)
    {
        var font = WithGpos(TestLayoutBytes.KernPairs((LayoutTestFont.Space, Letter, -30), (Letter, W, -100)));

        var layout = Fill("aW aW aW", font, kerning: true, 40, letterSpacing, TextAlignment.Justify);

        var line = layout.Lines[0];
        var glyphs = Glyphs(line);
        var natural = 5 + letterSpacing - 1 + 9 + letterSpacing + 2.5 + letterSpacing - 0.3 + 5 + letterSpacing - 1 + 9;
        Assert.Equal(natural, line.Width, 9);
        Assert.Equal(letterSpacing - 1, glyphs[0].ExtraAdvance, 9);
        Assert.Equal(letterSpacing - 0.3 + (40 - natural), glyphs[2].ExtraAdvance, 9);
        Assert.Equal(40, glyphs[^1].X + 9, 9);
    }

    // a then a space kerns -2 pt, given back where a line ends, and a then W -4 pt: a word aWa is 15 pt, and k words take
    // 15k + 0.5(k - 1). Every line holds the most words that fit, at each width (Review Focus 3).
    [Fact]
    public void EachLineHoldsTheMostKernedWordsThatFit()
    {
        var font = WithGpos(TestLayoutBytes.KernPairs((Letter, LayoutTestFont.Space, -200), (Letter, W, -400)));
        var text = string.Join(' ', Enumerable.Repeat("aWa", 6));
        var problems = new List<string>();
        for (var width = 15.0; width <= 80; width += 0.5)
        {
            var most = 1;
            while (most < 6 && (15 * (most + 1)) + (0.5 * most) <= width)
            {
                most++;
            }

            var first = Fill(text, font, kerning: true, width).Lines[0];
            var expected = (15 * most) + (0.5 * (most - 1));
            if (first.Length != (4 * most) || Math.Abs(first.Width - expected) > 1e-9)
            {
                problems.Add($"at {width}: {first.Length} UTF-16 units, {first.Width} wide, where {most} words are {expected}");
            }
        }

        Assert.Empty(problems);
    }

    // W then a kerns -8 pt, so W alone is 9 pt and W, a zero-width space and a only 6: at width 8 the line takes both,
    // which the fill finds only if its early stop counts negative kerning.
    [Fact]
    public void ALineThatNarrowsAsItGrowsIsFound()
    {
        var font = WithGpos(TestLayoutBytes.KernPairs((W, Letter, -800)));

        var line = Assert.Single(Fill("W\u200Ba", font, kerning: true, 8).Lines);

        Assert.Equal(6, line.Width, 9);
    }

    // aWaWaW has no break opportunity, so at width 10 it is cut after its first a, whose -1 pt with W is given back.
    [Fact]
    public void ACutLineGivesBackItsKerning()
    {
        var layout = Fill("aWaWaW", Kerned, kerning: true, 10);

        Assert.Equal(5, layout.Lines[0].Width, 9);
        Assert.Equal(0, Glyphs(layout.Lines[0])[0].ExtraAdvance);
    }

    // T-09, #258: a cut takes the most clusters that fit, in text that doesn't kern too. Under letter spacing more negative
    // than a narrow glyph, a longer prefix can be narrower: aW is 10 pt here, and with a dotless i, the 3 pt hyphen-minus
    // glyph, it is 9.
    [Fact]
    public void ACutTakesTheMostClustersThatFit()
    {
        var layout = Fill("aW\u0131aaaaaaaa", WithNarrowGlyph(), kerning: false, 9.5, letterSpacing: -4);

        Assert.Equal(["aW\u0131", "aaaaa", "aaa"], Lines(layout));
    }

    // T-09, #258: the cut lines are 9, 8 and 9 pt wide, and at 9 pt aW alone doesn't fit.
    [Fact]
    public void ACutWordKeepsItsLinesAtItsMeasuredWidth()
    {
        const string Text = "aW\u0131W\u0131W";
        var layout = Fill(Text, WithNarrowGlyph(), kerning: false, 10, letterSpacing: -4);

        var again = Fill(Text, WithNarrowGlyph(), kerning: false, layout.Width, letterSpacing: -4);

        Assert.Equal(["aW\u0131", "W\u0131", "W"], Lines(layout));
        Assert.Equal(9, layout.Width, 9);
        Assert.Equal(Lines(layout), Lines(again));
    }

    // PA-02, Review Focus 5: a kerns with W by -1 pt, and before the ellipsis it gives that back. In "aWa bb" at 20 pt
    // only the first a is kept, the least a line keeps, so the full stops start at 5 pt; in "aaWa bb" at 25 pt the search
    // keeps "aa", which with the ellipsis is 25 pt, so they start at 10 pt (P3.14's final review).
    [Theory]
    [InlineData("aWa bb", 20, 1, 5)]
    [InlineData("aaWa bb", 25, 2, 10)]
    public void TheLastClusterBeforeAnEllipsisGivesBackItsKerning(string text, double width, int kept, double stops)
    {
        var paragraph = PreparedParagraph.Prepare(new Paragraph([new TextSpan(text, LayoutTestFont.Style(font: Kerned, kerning: true))]));

        var line = Assert.Single(paragraph.Fill(width, 0, 1).Lines);

        var glyphs = Glyphs(line);
        int[] expected = [.. Enumerable.Repeat((int)'a', kept), '.', '.', '.'];
        Assert.Equal(expected, glyphs.Select(glyph => glyph.CodePoint));
        Assert.Equal(stops, glyphs[kept].X, 9);
        Assert.Equal(width, line.Width, 9);
    }

    // a then W, prepared by hand as preparation would, in a span that kerns in font.
    private static (TextSpan[] Spans, int[] CodePointSpans, int[] CodePointFonts, int[] GlyphStarts, PreparedGlyph[] Glyphs) TwoLetters(TrueTypeFont font) =>
        ([new TextSpan("aW", LayoutTestFont.Style(font: font, kerning: true))], [0, 0, 0], [0, 0, 0], [0, 1, 2], [new(Letter, 'a', 5), new(W, 'W', 9)]);

    private static TrueTypeFont WithNarrowGlyph() => LayoutTestFont.Create(b => b.Map(0x0131, LayoutTestFont.HyphenMinus));

    private static IEnumerable<string> Lines(TextLayout layout) =>
        layout.Lines.Select(line => layout.Source.Text.Substring(line.Start, line.Length));

    private static void SkipUnlessOptimized() =>
        Assert.SkipWhen(
            typeof(GlyphKerning).Assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled == true,
            "Maviray.Pdf was built without optimization; run the tests with -c Release to measure allocations.");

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
