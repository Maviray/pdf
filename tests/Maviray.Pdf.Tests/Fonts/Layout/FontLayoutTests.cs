using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Layout;

namespace Maviray.Pdf.Tests.Fonts.Layout;

// A font's layout tables, read on first use and kept with it (P3 kerning, ligatures and benchmarks spec, OT-01 and the
// reading half of KL-03; P3.2 plan, rulings 2, 3 and 13): a damaged table is ignored whole and named, and the legacy
// table is used only when GPOS has no kern feature. The built fonts' glyphs: 2 is A, 3 is B, and GDEF makes 3 a mark.
public sealed class FontLayoutTests
{
    private const ushort A = 2;
    private const ushort B = 3;

    private static readonly byte[] Gdef = new TestGdefBuilder().GlyphClasses((A, 1), (B, 3)).Build();
    private static readonly byte[] Gsub = new TestLayoutTable().Lookup(4, 0x0008, TestLayoutBytes.Ligatures(([A, A], 1))).Feature("liga", [0], "latn").Build();
    private static readonly byte[] Gpos = new TestLayoutTable().Lookup(2, 0x0008, TestLayoutBytes.KernPairs((A, A, -80))).Feature("kern", [0], "latn").Build();
    private static readonly byte[] Kern = new TestKernBuilder().Subtable(0x0001, (A, B, -60)).Build();
    private static readonly byte[] Damaged = TestLayoutBytes.Words(2, 0, 0, 0, 0, 0, 0);

    [Theory]
    [InlineData("Regular", new[] { 2, 3 }, new[] { 41 })]
    [InlineData("Bold", new[] { 2, 3 }, new[] { 41 })]
    [InlineData("Italic", new[] { 2, 3 }, new[] { 39 })]
    [InlineData("BoldItalic", new[] { 2, 3 }, new[] { 39 })]
    public void NotoSansReadsAsMeasured(string style, int[] kerning, int[] ligatures)
    {
        var layout = TestFonts.NotoSans(style).Layout;

        Assert.Equal(kerning, layout.KerningLookups.Select(l => l.Index));
        Assert.Equal(ligatures, layout.LigatureLookups.Select(l => l.Index));
        Assert.NotNull(layout.GlyphDefinitions);
        Assert.Null(layout.LegacyKerning);
        Assert.Empty(layout.IgnoredTables);
    }

    [Theory]
    [InlineData("Regular", new[] { 14, 15 }, new[] { 18 })]
    [InlineData("Bold", new[] { 13, 14 }, new[] { 17 })]
    public void DejaVuSansReadsAsMeasured(string style, int[] kerning, int[] ligatures)
    {
        var layout = TestFonts.DejaVuSans(style).Layout;

        Assert.Equal(kerning, layout.KerningLookups.Select(l => l.Index));
        Assert.Equal(ligatures, layout.LigatureLookups.Select(l => l.Index));
        Assert.NotNull(layout.GlyphDefinitions);
        Assert.Null(layout.LegacyKerning); // its GPOS kerns, so its legacy table isn't used
        Assert.Empty(layout.IgnoredTables);
    }

    [Fact]
    public void AFontWithoutLayoutTablesHasNone()
    {
        var layout = Load(new TestFontBuilder()).Layout;

        Assert.Null(layout.GlyphDefinitions);
        Assert.Empty(layout.KerningLookups);
        Assert.Empty(layout.LigatureLookups);
        Assert.Null(layout.LegacyKerning);
        Assert.Empty(layout.IgnoredTables);
    }

    [Fact]
    public void TheLegacyTableIsUsedWithoutGpos() =>
        Assert.Equal((short?)-60, Load(new TestFontBuilder().Table("kern", Kern)).Layout.LegacyKerning?.Adjustment(A, B));

    [Fact]
    public void TheLegacyTableIsUsedWhenGposHasNoKernFeature()
    {
        var gpos = new TestLayoutTable().Lookup(2, 0).Feature("mark", [0], "latn").Build();

        Assert.NotNull(Load(new TestFontBuilder().Table("GPOS", gpos).Table("kern", Kern)).Layout.LegacyKerning);
    }

    // A kern feature of lookups the library doesn't read is still a kern feature: the font's designer kerns in GPOS.
    [Fact]
    public void TheLegacyTableIsntUsedWhenGposHasAKernFeature()
    {
        var gpos = new TestLayoutTable().Lookup(8, 0).Feature("kern", [0], "latn").Build();
        var layout = Load(new TestFontBuilder().Table("GPOS", gpos).Table("kern", Kern)).Layout;

        Assert.Null(layout.LegacyKerning);
        Assert.Empty(layout.KerningLookups);
    }

    [Fact]
    public void ADamagedGposFallsBackToTheLegacyTable()
    {
        var layout = Load(new TestFontBuilder().Table("GPOS", Damaged).Table("kern", Kern)).Layout;

        Assert.Equal(["GPOS"], layout.IgnoredTables);
        Assert.Empty(layout.KerningLookups);
        Assert.Equal((short?)-60, layout.LegacyKerning?.Adjustment(A, B));
    }

    [Fact]
    public void WithADamagedGdefTheFlagsIgnoreNothing()
    {
        var layout = Load(new TestFontBuilder().Table("GDEF", Damaged).Table("GSUB", Gsub).Table("GPOS", Gpos)).Layout;

        Assert.Equal(["GDEF"], layout.IgnoredTables);
        Assert.Null(layout.GlyphDefinitions);
        Assert.False(Assert.Single(layout.LigatureLookups).Filter.Ignores(B));
        Assert.False(Assert.Single(layout.KerningLookups).Filter.Ignores(B));
    }

    [Fact]
    public void WithGdefTheFlagsIgnoreItsMarks()
    {
        var layout = Load(new TestFontBuilder().Table("GDEF", Gdef).Table("GSUB", Gsub).Table("GPOS", Gpos)).Layout;

        Assert.Empty(layout.IgnoredTables);
        Assert.True(Assert.Single(layout.LigatureLookups).Filter.Ignores(B));
        Assert.True(Assert.Single(layout.KerningLookups).Filter.Ignores(B));
    }

    [Fact]
    public void ADamagedGsubMakesNoLigatures()
    {
        var layout = Load(new TestFontBuilder().Table("GSUB", Damaged).Table("GPOS", Gpos)).Layout;

        Assert.Equal(["GSUB"], layout.IgnoredTables);
        Assert.Empty(layout.LigatureLookups);
        Assert.Single(layout.KerningLookups);
    }

    [Fact]
    public void EachDamagedTableIsNamedInOrder()
    {
        var layout = Load(new TestFontBuilder().Table("kern", Damaged).Table("GPOS", Damaged).Table("GSUB", Damaged).Table("GDEF", Damaged)).Layout;

        Assert.Equal(["GDEF", "GSUB", "GPOS", "kern"], layout.IgnoredTables);
    }

    // The legacy table is read only when it is used, so a damaged one beside a GPOS that kerns raises nothing.
    [Fact]
    public void AnUnusedDamagedLegacyTableIsntRead()
    {
        var layout = Load(new TestFontBuilder().Table("GPOS", Gpos).Table("kern", Damaged)).Layout;

        Assert.Empty(layout.IgnoredTables);
        Assert.Null(layout.LegacyKerning);
    }

    // Loading reads no layout table, so a font whose GPOS is garbage loads as in 0.6.0.
    [Fact]
    public void AFontWithAGarbageGposLoads()
    {
        var font = Load(new TestFontBuilder().Table("GPOS", [0xDE, 0xAD, 0xBE, 0xEF, 0x01]));

        Assert.Equal(["GPOS"], font.Layout.IgnoredTables);
    }

    // A font's layout is shared, so its lists can't be changed through a cast (P3.3 plan, ruling 9). The font is loaded
    // afresh, so a list that could be changed changes no other test's font.
    [Fact]
    public void TheLayoutsListsCantBeChanged()
    {
        var layout = TrueTypeFont.Load(File.ReadAllBytes(TestFonts.NotoSansPath("Regular"))).Layout;

        Assert.Throws<NotSupportedException>(() => ((IList<PairAdjustmentLookup>)layout.KerningLookups)[0] = layout.KerningLookups[1]);
        Assert.Throws<NotSupportedException>(() => ((IList<LigatureLookup>)layout.LigatureLookups).Add(layout.LigatureLookups[0]));
        Assert.Throws<NotSupportedException>(() => ((IList<string>)layout.IgnoredTables).Add("GPOS"));
    }

    [Fact]
    public void TheLayoutIsReadOnce()
    {
        var font = Load(new TestFontBuilder().Table("GPOS", Gpos));

        Assert.Same(font.Layout, font.Layout);
    }

    // Sixteen threads that first read a newly loaded font's layout together share one (Review Focus 2).
    [Fact]
    public void ThreadsReadingTheLayoutTogetherShareIt()
    {
        var font = Load(new TestFontBuilder().Table("GDEF", Gdef).Table("GSUB", Gsub).Table("GPOS", Gpos));
        var layouts = new FontLayout[16];
        using var start = new Barrier(layouts.Length);
        var threads = Enumerable.Range(0, layouts.Length).Select(i => new Thread(() =>
        {
            start.SignalAndWait();
            layouts[i] = font.Layout;
        })).ToList();

        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());

        Assert.All(layouts, layout => Assert.Same(layouts[0], layout));
    }

    // P3.5 plan, Task 6a: a pair's kerning over every kern lookup, as the walk adds it where no glyph between is skipped,
    // the same from the cache.
    [Fact]
    public void PairKerningAddsEveryLookup()
    {
        var gpos = new TestLayoutTable()
            .Lookup(2, 0, TestLayoutBytes.KernPairs((A, B, -100)))
            .Lookup(2, 0, TestLayoutBytes.PairSets(4, 4, [A], [(B, new short[] { -30 }, new short[] { 20 })]))
            .Feature("kern", [0, 1], "latn")
            .Build();
        var layout = Load(new TestFontBuilder().Table("GPOS", gpos)).Layout;

        Assert.Equal((-130, 20), layout.PairKerning(A, B));
        Assert.Equal((-130, 20), layout.PairKerning(A, B));
        Assert.Equal((0, 0), layout.PairKerning(B, A));
    }

    // The cache is shared by every document that uses the font, so it stops growing at 65,536 pairs; later pairs are
    // worked out each time.
    [Fact]
    public void ThePairCacheStopsAt65536Pairs()
    {
        var layout = Load(new TestFontBuilder().Table("GPOS", Gpos)).Layout;

        for (var first = 0; first < 300; first++)
        {
            for (var second = 0; second < 300; second++)
            {
                _ = layout.PairKerning((ushort)first, (ushort)second);
            }
        }

        Assert.Equal(65_536, layout.CachedPairs);
        Assert.Equal((-80, 0), layout.PairKerning(A, A));
    }

    // The P3.5 review's Critical 1: a GDEF whose glyph classes are format 1 with no glyph, from glyph 5, is valid, and
    // reads; its array of classes once threw ArgumentException, which no reader of the font may.
    [Fact]
    public void AnEmptyGlyphClassDefinitionReads()
    {
        var gdef = TestLayoutBytes.Words(1, 0, 12, 0, 0, 0, 1, 5, 0);

        var layout = Load(new TestFontBuilder().Table("GDEF", gdef).Table("GPOS", Gpos)).Layout;

        Assert.Empty(layout.IgnoredTables);
        Assert.Equal(0, layout.GlyphDefinitions!.GlyphClass(A));
    }

    private static TrueTypeFont Load(TestFontBuilder builder) => TrueTypeFont.Load(builder.Build());
}
