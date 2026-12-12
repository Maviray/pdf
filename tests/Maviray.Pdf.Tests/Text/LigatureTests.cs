using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Fonts.Layout;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// Ligatures in a prepared paragraph (P3 kerning, ligatures and benchmarks spec, KL-02; P3.4 plan, rulings 2 to 4), at
// size 10 on the ligature test font: f is 4 pt, i and l 2 pt, ff 7.5 pt, fi and fl 5.5 pt, ffi and ffl 9 pt, a letter
// 5 pt and W 9 pt.
public sealed class LigatureTests
{
    private const ushort F = LigatureTestFont.F;
    private const ushort I = LigatureTestFont.I;
    private const ushort FF = LigatureTestFont.FF;
    private const ushort FI = LigatureTestFont.FI;
    private const ushort FL = LigatureTestFont.FL;
    private const ushort FFI = LigatureTestFont.FFI;
    private const ushort FFL = LigatureTestFont.FFL;
    private const ushort Letter = LayoutTestFont.Letter;
    private const ushort W = LayoutTestFont.WideW;

    [Fact]
    public void EachLigatureForms()
    {
        var layout = Fill("fi fl ff ffi ffl", LigatureTestFont.Font, double.PositiveInfinity);

        var glyphs = Glyphs(layout.Lines[0]).Where(glyph => glyph.GlyphId != LayoutTestFont.Space).ToArray();
        Assert.Equal([FI, FL, FF, FFI, FFL], glyphs.Select(glyph => glyph.GlyphId));
        Assert.Equal(["fi", "fl", "ff", "ffi", "ffl"], glyphs.Select(glyph => layout.Source.LigatureText(glyph.Ligature)));
    }

    [Fact]
    public void LigatureTextRefusesAnIndexItDoesntHave()
    {
        var paragraph = Fill("fi", LigatureTestFont.Font, double.PositiveInfinity).Source;

        Assert.Throws<ArgumentOutOfRangeException>(() => paragraph.LigatureText(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => paragraph.LigatureText(2));
    }

    [Fact]
    public void ALigatureBelongsToItsFirstCluster()
    {
        var layout = Fill("afib", LigatureTestFont.Font, double.PositiveInfinity);

        var line = Assert.Single(layout.Lines);
        var glyphs = Glyphs(line);
        Assert.Equal([Letter, FI, Letter], glyphs.Select(glyph => glyph.GlyphId));
        Assert.Equal(0, glyphs[0].X, 9);
        Assert.Equal(5, glyphs[1].X, 9);
        Assert.Equal(10.5, glyphs[2].X, 9);
        Assert.Equal(15.5, line.Width, 9);
        Assert.Equal([FI], layout.Source.GlyphsAt(1).Select(glyph => glyph.GlyphId));
        Assert.Empty(layout.Source.GlyphsAt(2));
    }

    // OpenType applies lookups in turn: the second joins the first's ff with an i.
    [Fact]
    public void ALaterLookupJoinsALigature()
    {
        var font = LigatureTestFont.Create(LigatureTestFont.Gsub(
            TestLayoutBytes.Ligatures(([F, F], FF)),
            TestLayoutBytes.Ligatures(([FF, I], FFI))));

        var layout = Fill("ffi", font, double.PositiveInfinity);

        var glyph = Assert.Single(Glyphs(layout.Lines[0]));
        Assert.Equal(FFI, glyph.GlyphId);
        Assert.Equal("ffi", layout.Source.LigatureText(glyph.Ligature));
    }

    // Lookups that double a ligature of f's each time: 16 f's become one glyph, 18, but the last lookup's 17-letter
    // ligature isn't formed (Review Focus 2).
    [Fact]
    public void ALigatureTakesAtMostSixteenLetters()
    {
        var font = LigatureTestFont.Create(
            LigatureTestFont.Gsub(
                TestLayoutBytes.Ligatures(([F, F], 15)),
                TestLayoutBytes.Ligatures(([15, 15], 16)),
                TestLayoutBytes.Ligatures(([16, 16], 17)),
                TestLayoutBytes.Ligatures(([17, 17], 18)),
                TestLayoutBytes.Ligatures(([18, F], 19))),
            b =>
            {
                for (var g = 15; g <= 19; g++)
                {
                    b.SimpleGlyph(1000, 0, 0, 1000, 700);
                }
            });

        var sixteen = Fill(new string('f', 16), font, double.PositiveInfinity);
        var seventeen = Fill(new string('f', 17), font, double.PositiveInfinity);

        var glyph = Assert.Single(Glyphs(sixteen.Lines[0]));
        Assert.Equal(18, glyph.GlyphId);
        Assert.Equal(new string('f', 16), sixteen.Source.LigatureText(glyph.Ligature));
        Assert.Equal([18, F], Glyphs(seventeen.Lines[0]).Select(g => g.GlyphId));
    }

    // A soft hyphen and U+200C keep f and i apart, and so does a mark on either, which makes its cluster two glyphs.
    [Theory]
    [InlineData("f\u00ADi", 2)]
    [InlineData("f\u200Ci", 2)]
    [InlineData("f\u0301i", 3)]
    [InlineData("fi\u0301", 3)]
    public void NoLigatureForms(string text, int glyphCount)
    {
        var glyphs = Glyphs(Assert.Single(Fill(text, LigatureTestFont.Font, double.PositiveInfinity).Lines));

        Assert.Equal(glyphCount, glyphs.Length);
        Assert.All(glyphs, glyph => Assert.Equal(0, glyph.Ligature));
    }

    // A line may break after the hyphen-minus, so the font's ligature of it and f doesn't form.
    [Fact]
    public void NoLigatureFormsWhereALineCanBreak()
    {
        var font = LigatureTestFont.Create(LigatureTestFont.Gsub(TestLayoutBytes.Ligatures(([LayoutTestFont.HyphenMinus, F], FI))));

        var glyphs = Glyphs(Fill("a-f", font, double.PositiveInfinity).Lines[0]);

        Assert.Equal(LineBreakKind.Allowed, BreakOpportunities.Find("a-f")[2]);
        Assert.Equal([Letter, LayoutTestFont.HyphenMinus, F], glyphs.Select(glyph => glyph.GlyphId));
    }

    // The test font has no alpha, so it draws as .notdef, with no break opportunity before it. A ligature whose glyph is
    // .notdef doesn't form either.
    [Fact]
    public void NoLigatureFormsWithANotdef()
    {
        var component = LigatureTestFont.Create(LigatureTestFont.Gsub(TestLayoutBytes.Ligatures(([F, 0], FI))));
        var result = LigatureTestFont.Create(LigatureTestFont.Gsub(TestLayoutBytes.Ligatures(([F, I], 0))));

        var glyphs = Glyphs(Fill("f\u03B1", component, double.PositiveInfinity).Lines[0]);

        Assert.Equal(LineBreakKind.None, BreakOpportunities.Find("f\u03B1")[1]);
        Assert.Equal([F, 0], glyphs.Select(glyph => glyph.GlyphId));
        Assert.Equal([F, I], Glyphs(Fill("fi", result, double.PositiveInfinity).Lines[0]).Select(glyph => glyph.GlyphId));
    }

    // A ligature of one glyph would substitute f for ff, which the second lookup could then join with i: neither forms.
    [Fact]
    public void ALigatureOfOneGlyphDoesntForm()
    {
        var font = LigatureTestFont.Create(LigatureTestFont.Gsub(
            TestLayoutBytes.Ligatures(([F], FF)),
            TestLayoutBytes.Ligatures(([FF, I], FFI))));

        Assert.Equal([F, I], Glyphs(Fill("fi", font, double.PositiveInfinity).Lines[0]).Select(glyph => glyph.GlyphId));
    }

    [Fact]
    public void NoLigatureFormsAcrossSpansOrFontsOrWithLetterSpacing()
    {
        var style = LayoutTestFont.Style(font: LigatureTestFont.Font, ligatures: true);
        var spans = PreparedParagraph.Prepare(new Paragraph([new TextSpan("f", style), new TextSpan("i", style)])).Fill(double.PositiveInfinity);
        var spaced = Fill("fi", LigatureTestFont.Font, double.PositiveInfinity, letterSpacing: 0.1);

        // The span's own font draws f as glyph 2 but not i, which falls back to the ligature font as glyph 8. The own
        // font's ligature of glyphs 2 and 8 doesn't form: its glyph 8 isn't that i.
        var own = TrueTypeFont.Load(new TestFontBuilder().Map('f', 2).Table("GSUB", LigatureTestFont.Gsub(TestLayoutBytes.Ligatures(([2, I], 3)))).Build());
        var fallback = new SpanStyle(own, 10, fallbacks: [LigatureTestFont.Font], ligatures: true);
        var fonts = PreparedParagraph.Prepare(new Paragraph([new TextSpan("fi", fallback)])).Fill(double.PositiveInfinity);

        Assert.Equal([F, I], Glyphs(spans.Lines[0]).Select(glyph => glyph.GlyphId));
        Assert.Equal([F, I], Glyphs(spaced.Lines[0]).Select(glyph => glyph.GlyphId));
        Assert.Equal([2, I], Glyphs(fonts.Lines[0]).Select(glyph => glyph.GlyphId));
    }

    // A span without ligatures lays out exactly as a font without a GSUB does.
    [Fact]
    public void ASpanWithoutLigaturesIsUntouched()
    {
        const string Text = "office affluent fifty f\u00ADi";
        var without = LigatureTestFont.Create(gsub: null);
        foreach (var width in new[] { 12.0, 20, 31.5, double.PositiveInfinity })
        {
            var off = Fill(Text, LigatureTestFont.Font, width, ligatures: false);
            var none = Fill(Text, without, width, ligatures: false);

            Assert.Equal(none.Width, off.Width);
            Assert.Equal(none.Lines.Select(l => (l.Start, l.Length, l.Width)), off.Lines.Select(l => (l.Start, l.Length, l.Width)));
            Assert.Equal(none.Lines.SelectMany(Glyphs), off.Lines.SelectMany(Glyphs));
        }
    }

    // Ligatures are formed first, and the result kerned (KL-02): the fi ligature kerns with W as one glyph.
    [Fact]
    public void ALigatureIsKernedAsOneGlyph()
    {
        var font = LigatureTestFont.Create(
            LigatureTestFont.StandardGsub,
            b => b.Table("GPOS", new TestLayoutTable().Lookup(2, 0, TestLayoutBytes.KernPairs((FI, W, -100))).Feature("kern", [0], "latn").Build()));

        var line = Assert.Single(Fill("fiW", font, double.PositiveInfinity, kerning: true).Lines);

        var glyphs = Glyphs(line);
        Assert.Equal([FI, W], glyphs.Select(glyph => glyph.GlyphId));
        Assert.Equal(-1, glyphs[0].ExtraAdvance, 9);
        Assert.Equal(4.5, glyphs[1].X, 9);
        Assert.Equal(13.5, line.Width, 9);
    }

    // Noto Sans Regular's fi, fl, ff, ffi and ffl are glyphs 1654, 1655, 1653, 1656 and 1657, each as wide as its letters
    // (ruling 1).
    [Fact]
    public void NotoSansMakesItsFiveLigatures()
    {
        var font = TestFonts.NotoSans("Regular");

        var ligated = Fill("fit flat off office waffle", font, double.PositiveInfinity);
        var plain = Fill("fit flat off office waffle", font, double.PositiveInfinity, ligatures: false);

        var ligatures = Glyphs(ligated.Lines[0]).Where(glyph => glyph.Ligature != 0).ToArray();
        Assert.Equal([1654, 1655, 1653, 1656, 1657], ligatures.Select(glyph => (int)glyph.GlyphId));
        Assert.Equal(["fi", "fl", "ff", "ffi", "ffl"], ligatures.Select(glyph => ligated.Source.LigatureText(glyph.Ligature)));
        Assert.Equal(plain.Width, ligated.Width, 9);
    }

    // ffib has no break opportunity, so at width 3 it is cut: the first line takes the whole ffi ligature, overflowing,
    // not one f that would leave the next line starting where nothing is drawn (ruling 5; Review Focus 1).
    [Fact]
    public void ACutTakesAWholeLigatureAtLeast()
    {
        var layout = Fill("ffib", LigatureTestFont.Font, 3);

        Assert.Equal([(0, 3), (3, 1)], layout.Lines.Select(line => (line.Start, line.Length)));
        Assert.Equal(9, layout.Lines[0].Width, 9);
    }

    // A fill from the second f of ffi starts at the first, so the ligature is drawn whole (ruling 5).
    [Fact]
    public void AFillFromInsideALigatureStartsAtIt()
    {
        var paragraph = PreparedParagraph.Prepare(new Paragraph([new TextSpan("a ffi", LayoutTestFont.Style(font: LigatureTestFont.Font, ligatures: true))]));

        var line = Assert.Single(paragraph.Fill(100, 3).Lines);

        Assert.Equal((2, 3), (line.Start, line.Length));
        Assert.Equal([FFI], Glyphs(line).Select(glyph => glyph.GlyphId));
    }

    // The controls below pass without ruling 5's code: the clusters that continue a ligature add no width, so an end
    // inside a ligature ties with the end after it, and the fill or cut takes the later one.
    [Fact]
    public void ALineNeverBreaksInsideALigature()
    {
        var layout = Fill("ffiffiffi", LigatureTestFont.Font, 20);

        Assert.Equal([(0, 6), (6, 3)], layout.Lines.Select(line => (line.Start, line.Length)));
        Assert.Equal(18, layout.Lines[0].Width, 9);
        Assert.Equal(9, layout.Lines[1].Width, 9);
    }

    [Fact]
    public void ACutEndsAfterALigatureThatFits()
    {
        var layout = Fill("aaffib", LigatureTestFont.Font, 20);

        Assert.Equal([(0, 5), (5, 1)], layout.Lines.Select(line => (line.Start, line.Length)));
        Assert.Equal(19, layout.Lines[0].Width, 9);
    }

    [Fact]
    public void ACutFallsBeforeALigatureThatDoesntFit()
    {
        var layout = Fill("aaffib", LigatureTestFont.Font, 15);

        Assert.Equal([(0, 2), (2, 4)], layout.Lines.Select(line => (line.Start, line.Length)));
        Assert.Equal(10, layout.Lines[0].Width, 9);
        Assert.Equal(14, layout.Lines[1].Width, 9);
    }

    [Fact]
    public void AnUnderlineRunsUnderALigature()
    {
        var line = Assert.Single(Fill("ffi", LigatureTestFont.Font, double.PositiveInfinity, underline: true).Lines);

        var decoration = Assert.Single(line.Decorations);
        Assert.Equal(0, decoration.X, 9);
        Assert.Equal(9, decoration.Width, 9);
    }

    // ffi then W kerns -1 pt, so each word ffiWa is 22 pt: two words and a space fit in 60, three don't. Each justified
    // line but the last ends at the edge (Review Focus 3).
    [Fact]
    public void AJustifiedLineOfKernedLigaturesEndsAtTheEdge()
    {
        var font = LigatureTestFont.Create(
            LigatureTestFont.StandardGsub,
            b => b.Table("GPOS", new TestLayoutTable().Lookup(2, 0, TestLayoutBytes.KernPairs((FFI, W, -100))).Feature("kern", [0], "latn").Build()));

        var layout = Fill("ffiWa ffiWa ffiWa ffiWa ffiWa", font, 60, kerning: true, alignment: TextAlignment.Justify);

        Assert.Equal(3, layout.Lines.Count);
        Assert.Equal(46.5, layout.Lines[0].Width, 9);
        foreach (var line in layout.Lines.Take(2))
        {
            var glyphs = Glyphs(line);
            Assert.Equal(60, glyphs[^1].X + 5, 9);
        }
    }

    // The P3.4 review's Critical 1: a GSUB whose lookups share one large subtable would make matching try every ligature
    // at every glyph, in every lookup. It is refused, so the font draws without ligatures, and says why (KL-03).
    [Fact]
    public void AGsubThatWouldMatchSlowlyIsIgnored()
    {
        var ligatures = Enumerable.Range(0, 400).Select(k => (new[] { F, (ushort)(1000 + k) }, FF)).ToArray();
        var gsub = new TestLayoutTable()
            .LookupsSharingOneSubtable(400, 4, 0, TestLayoutBytes.Ligatures(ligatures))
            .Feature("liga", [.. Enumerable.Range(0, 400).Select(i => (ushort)i)], "latn")
            .Build();
        var font = LigatureTestFont.Create(gsub);

        var glyphs = Glyphs(Fill("ff ff", font, double.PositiveInfinity).Lines[0]);

        Assert.Equal(["GSUB"], font.Layout.IgnoredTables);
        Assert.All(glyphs, glyph => Assert.Equal(0, glyph.Ligature));
    }

    // The P3.4 review's Important 1: where no ligature forms, ligatures cost a chain's buffers, sized to its longest
    // chain, not to the text. Where one forms, the glyphs are rewritten in place, and only each cluster's flag that it
    // continues a ligature is new (P3.5 plan, Task 6a). CI runs these in Release.
    [Fact]
    public void ParagraphsWithoutLigaturesCostLittleMore()
    {
        SkipUnlessOptimized();
        var text = string.Concat(Enumerable.Repeat("abc ", 2_500));

        var allocated = Allocated(text, ligatures: true) - Allocated(text, ligatures: false);

        Assert.True(allocated < 2_048, $"Ligatures cost {allocated} bytes more over {text.Length} letters, where none forms.");
    }

    [Fact]
    public void ALigatureCostsOnlyTheArraysItChanges()
    {
        SkipUnlessOptimized();
        var text = "fi" + string.Concat(Enumerable.Repeat("abc ", 2_500));
        var count = text.Length;
        var before = GC.GetAllocatedBytesForCurrentThread();
        var continues = new bool[count];
        var expected = GC.GetAllocatedBytesForCurrentThread() - before;
        GC.KeepAlive(continues);

        var allocated = Allocated(text, ligatures: true) - Allocated(text, ligatures: false);

        Assert.True(allocated < expected + 2_048, $"One ligature cost {allocated} bytes, where its arrays take {expected}.");
    }

    // The P3.4 review's probe: 256 code points drawn as f and 256 as i make 65,536 distinct two-letter texts. The first
    // 65,535 ligate, each with a text of its own; the last, whose index wouldn't fit, keeps its two glyphs (P3.5 plan,
    // ruling 9).
    [Fact]
    public void TheTextsStopAt65535()
    {
        var font = LigatureTestFont.Create(LigatureTestFont.StandardGsub, b =>
        {
            for (var k = 0; k < 256; k++)
            {
                b.Map(0xE000 + k, F);
                b.Map(0xE100 + k, I);
            }
        });
        var text = new System.Text.StringBuilder();
        for (var first = 0; first < 256; first++)
        {
            for (var second = 0; second < 256; second++)
            {
                text.Append((char)(0xE000 + first)).Append((char)(0xE100 + second)).Append(' ');
            }
        }

        var layout = Fill(text.ToString(), font, double.PositiveInfinity);

        var glyphs = Glyphs(Assert.Single(layout.Lines)).Where(glyph => glyph.GlyphId != LayoutTestFont.Space).ToArray();
        Assert.Equal(65_535, glyphs.Count(glyph => glyph.Ligature != 0));
        Assert.Equal([F, I], glyphs[^2..].Select(glyph => glyph.GlyphId));
        Assert.Equal(2, layout.Source.LigatureText(65_535).Length);
    }

    // The P3.4 review's minor: a ligature whose text is known takes no string, so each one more costs only the arrays and
    // the list entry it adds, about 116 bytes, where the strings took it to 196 (P3.5 plan, ruling 9). CI runs this in
    // Release.
    [Fact]
    public void AKnownLigatureTextAllocatesNoString()
    {
        SkipUnlessOptimized();

        var perLigature = (Extra(2_000) - Extra(1_000)) / 1_000.0;

        Assert.True(perLigature < 150, $"Each ligature more cost {perLigature} bytes.");

        static long Extra(int words)
        {
            var text = string.Concat(Enumerable.Repeat("fi ", words));
            return Allocated(text, ligatures: true) - Allocated(text, ligatures: false);
        }
    }

    // A superscript at 10 on a font whose script values fall back is set at 6.5 pt, its ligatures too (P3.13 plan,
    // ruling 2).
    [Fact]
    public void ARaisedSpansLigatureIsItsGlyphSize()
    {
        var raised = Positions(new SpanStyle(LigatureTestFont.Font, 10, ligatures: true, script: ScriptPosition.Superscript));
        var plain = Positions(new SpanStyle(LigatureTestFont.Font, 6.5, ligatures: true));

        Assert.Equal([FFI, Letter], raised.Select(glyph => glyph.GlyphId));
        Assert.Equal(plain.Select(glyph => Math.Round(glyph.X, 9)), raised.Select(glyph => Math.Round(glyph.X, 9)));

        static PositionedGlyph[] Positions(SpanStyle style) =>
            Glyphs(Assert.Single(PreparedParagraph.Prepare(new Paragraph([new TextSpan("ffia", style)])).Fill(double.PositiveInfinity).Lines));
    }

    // The ligature's index fits in the glyph records' padding, so they keep their size (ruling 4).
    [Fact]
    public void GlyphRecordsKeepTheirSize()
    {
        Assert.Equal(16, Unsafe.SizeOf<PreparedGlyph>());
        Assert.Equal(24, Unsafe.SizeOf<PositionedGlyph>());
    }

    internal static TextLayout Fill(
        string text,
        TrueTypeFont font,
        double width,
        double letterSpacing = 0,
        bool kerning = false,
        bool ligatures = true,
        TextAlignment alignment = TextAlignment.Left,
        bool underline = false) =>
        PreparedParagraph.Prepare(new Paragraph(
            [new TextSpan(text, LayoutTestFont.Style(font: font, letterSpacing: letterSpacing, underline: underline, kerning: kerning, ligatures: ligatures))],
            alignment)).Fill(width);

    internal static PositionedGlyph[] Glyphs(TextLine line) => [.. line.Runs.SelectMany(run => run.Glyphs)];

    // What preparing the text allocates: the least of three runs, after two that warm up, so a one-time cost elsewhere
    // in the process, such as the JIT's, can't land in it.
    private static long Allocated(string text, bool ligatures)
    {
        var paragraph = new Paragraph([new TextSpan(text, LayoutTestFont.Style(font: LigatureTestFont.Font, ligatures: ligatures))]);
        _ = PreparedParagraph.Prepare(paragraph);
        _ = PreparedParagraph.Prepare(paragraph);
        var least = long.MaxValue;
        for (var run = 0; run < 3; run++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var prepared = PreparedParagraph.Prepare(paragraph);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
            GC.KeepAlive(prepared);
        }

        return least;
    }

    private static void SkipUnlessOptimized() =>
        Assert.SkipWhen(
            typeof(GlyphLigatures).Assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled == true,
            "Maviray.Pdf was built without optimization; run the tests with -c Release to measure allocations.");
}
