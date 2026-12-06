using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Layout;

namespace Maviray.Pdf.Tests.Fonts.Layout;

// GSUB's `liga` ligature substitutions (P3 kerning, ligatures and benchmarks spec, OT-01, OT-02 and KL-02; P3.2 plan,
// rulings 5, 6 and 9): the first subtable with a match decides, the first ligature in the font's order wins, nothing is
// skipped, and every damaged form is refused. The font has 20 glyphs.
public sealed class GlyphSubstitutionTableTests
{
    private const ushort F = 1;
    private const ushort I = 2;
    private const ushort L = 3;
    private const ushort Mark = 4;
    private const ushort Fi = 10;
    private const ushort Fl = 11;
    private const ushort Ff = 12;
    private const ushort Ffi = 13;
    private const ushort Ffl = 14;
    private const ushort FMark = 15;
    private const int GlyphCount = 20;

    private static readonly GlyphDefinitionTable Definitions =
        GlyphDefinitionTable.Read(new TestGdefBuilder().GlyphClasses((F, 1), (I, 1), (L, 1), (Mark, 3)).Build());

    [Fact]
    public void ALigatureFormsOverItsComponents()
    {
        var lookup = OneLookup(TestLayoutBytes.Ligatures(([F, I], Fi)));

        Assert.Equal((true, Fi, 2), Match(lookup, F, I));
        Assert.Equal((true, Fi, 2), Match(lookup, F, I, L));
        Assert.False(Match(lookup, F).Matches);
        Assert.False(Match(lookup, I, F).Matches);
        Assert.False(Match(lookup).Matches);
    }

    [Fact]
    public void TheFirstLigatureInTheFontsOrderWins()
    {
        var longestFirst = OneLookup(TestLayoutBytes.Ligatures(([F, F, L], Ffl), ([F, F, I], Ffi), ([F, I], Fi), ([F, L], Fl), ([F, F], Ff)));
        var shortestFirst = OneLookup(TestLayoutBytes.Ligatures(([F, F], Ff), ([F, F, I], Ffi)));

        Assert.Equal((true, Ffi, 3), Match(longestFirst, F, F, I));
        Assert.Equal((true, Ff, 2), Match(longestFirst, F, F));
        Assert.Equal((true, Ffl, 3), Match(longestFirst, F, F, L));
        Assert.Equal((true, Ff, 2), Match(shortestFirst, F, F, I));
    }

    // The first subtable covers f, but holds only fl: for fi the second decides.
    [Fact]
    public void TheFirstSubtableWithAMatchDecides()
    {
        var lookup = OneLookup(TestLayoutBytes.Ligatures(([F, L], Fl)), TestLayoutBytes.Ligatures(([F, I], Fi)));

        Assert.Equal((true, Fi, 2), Match(lookup, F, I));
        Assert.Equal((true, Fl, 2), Match(lookup, F, L));
    }

    // Ligatures skip nothing: a mark the flags ignore ends the glyphs a ligature may take, and is never one of them.
    [Fact]
    public void ALigatureTakesNoGlyphItsFlagsIgnore()
    {
        var subtable = TestLayoutBytes.Ligatures(([F, I], Fi), ([F, Mark], FMark));
        var ignoringMarks = Assert.Single(Read(new TestLayoutTable().Lookup(4, 0x0008, subtable), Definitions).LigatureLookups);
        var ignoringNothing = Assert.Single(Read(new TestLayoutTable().Lookup(4, 0, subtable), Definitions).LigatureLookups);

        Assert.False(Match(ignoringMarks, F, Mark, I).Matches);
        Assert.False(Match(ignoringMarks, F, Mark).Matches);
        Assert.Equal((true, FMark, 2), Match(ignoringNothing, F, Mark));
    }

    [Fact]
    public void ALigatureOfMoreThan16ComponentsNeverForms()
    {
        ushort[] seventeen = [.. Enumerable.Repeat(F, 17)];
        var lookup = OneLookup(TestLayoutBytes.Ligatures((seventeen, 16), (seventeen[..16], 17), ([F, I], Fi)));
        var onlyTheLongOne = OneLookup(TestLayoutBytes.Ligatures((seventeen, 16)));

        Assert.Equal((true, 17, 16), Match(lookup, seventeen));
        Assert.Equal((true, Fi, 2), Match(lookup, F, I));
        Assert.False(Match(onlyTheLongOne, seventeen).Matches);
    }

    // A component past the font's glyphs can't match a text's glyph, so it is read without harm (Review Focus 5).
    [Fact]
    public void AComponentPastTheGlyphCountReads() =>
        Assert.Equal((true, Fi, 2), Match(OneLookup(TestLayoutBytes.Ligatures(([F, 500], Fi))), F, 500));

    // A subtable that one lookup names 30,000 times is read, and tried, once (the review's C1).
    [Fact]
    public void ASubtableRepeatedInALookupIsReadOnce()
    {
        var table = new TestLayoutTable().LookupRepeating(4, 0, TestLayoutBytes.Ligatures(([F, I], Fi)), 30_000).Feature("liga", [0], "latn").Build();
        GlyphSubstitutionTable.Read(table, null, GlyphCount);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var gsub = GlyphSubstitutionTable.Read(table, null, GlyphCount);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal((true, Fi, 2), Match(Assert.Single(gsub.LigatureLookups), F, I));
        Assert.True(allocated < 4L * table.Length, $"Reading {table.Length} bytes allocated {allocated}.");
    }

    // 200 lookups that share one subtable of 200 ligatures would try all 200 at each glyph, in each lookup: each lookup
    // pays for the ligatures it would try, so the table is refused, though one such lookup reads (the P3.4 review's
    // Critical 1). Matching then stays linear in the table's size, as OT-02 bounds it.
    [Fact]
    public void LookupsSharingASubtablePayForItsLigaturesEachTime()
    {
        var ligatures = Enumerable.Range(0, 200).Select(k => (new[] { F, (ushort)(100 + k) }, Fi)).ToArray();
        var lookups = Enumerable.Range(0, 200).Select(i => (ushort)i).ToArray();

        var one = Read(new TestLayoutTable().LookupsSharingOneSubtable(1, 4, 0, TestLayoutBytes.Ligatures(ligatures)));
        var error = Assert.Throws<InvalidDataException>(() => Read(new TestLayoutTable().LookupsSharingOneSubtable(200, 4, 0, TestLayoutBytes.Ligatures(ligatures)), null, lookups));

        Assert.Equal((true, Fi, 2), Match(Assert.Single(one.LigatureLookups), F, 299));
        Assert.Contains("overlap or repeat", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnExtensionReadsTheSame()
    {
        var gsub = Read(new TestLayoutTable().Lookup(7, 0, TestLayoutBytes.Extension(4, TestLayoutBytes.Ligatures(([F, I], Fi)))));

        Assert.Equal((true, Fi, 2), Match(Assert.Single(gsub.LigatureLookups), F, I));
    }

    [Fact]
    public void LookupsOfOtherTypesAreSkipped()
    {
        var gsub = Read(new TestLayoutTable().Lookup(1, 0).Lookup(4, 0, TestLayoutBytes.Ligatures(([F, I], Fi))), null, 0, 1);

        Assert.Equal([1], gsub.LigatureLookups.Select(l => l.Index));
    }

    [Fact]
    public void ALigatureGlyphPastTheCountIsRefused()
    {
        var error = Assert.Throws<InvalidDataException>(() => OneLookup(TestLayoutBytes.Ligatures(([F, I], 20))));

        Assert.Equal("The 'GSUB' table makes ligature glyph 20, past the font's 20 glyphs.", error.Message);
    }

    public static TheoryData<string, byte[]> Damaged => new()
    {
        { "a ligature of 0 components", TestLayoutBytes.LigatureSets([F], [([], Fi)]) },
        { "fewer ligature sets than glyphs", TestLayoutBytes.LigatureSets([F, I], [([F, I], Fi)]) },
        { "format 2", TestLayoutBytes.Words(2, 6, 0, 1, 1, F) },
    };

    [Theory]
    [MemberData(nameof(Damaged))]
    public void ADamagedSubtableIsRefused(string damage, byte[] subtable)
    {
        _ = damage;
        var error = Assert.Throws<InvalidDataException>(() => OneLookup(subtable));

        Assert.StartsWith("The 'GSUB' table ", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryTruncationIsRefused()
    {
        var valid = TestLayoutBytes.Ligatures(([F, F, I], Ffi), ([F, I], Fi), ([I, L], Fl));
        GlyphSubstitutionTable.ReadLigatureSubtable(new FontTableReader(valid, "GSUB"), 0, GlyphCount);

        for (var length = 0; length < valid.Length; length++)
        {
            var truncated = valid[..length];
            Assert.Throws<InvalidDataException>(() => GlyphSubstitutionTable.ReadLigatureSubtable(new FontTableReader(truncated, "GSUB"), 0, GlyphCount));
        }
    }

    private static LigatureLookup OneLookup(params byte[][] subtables) =>
        Assert.Single(Read(new TestLayoutTable().Lookup(4, 0, subtables)).LigatureLookups);

    private static GlyphSubstitutionTable Read(TestLayoutTable table, GlyphDefinitionTable? definitions = null, params ushort[] ligaLookups) =>
        GlyphSubstitutionTable.Read(table.Feature("liga", ligaLookups.Length == 0 ? [0] : ligaLookups, "latn").Build(), definitions, GlyphCount);

    private static (bool Matches, int Ligature, int Length) Match(LigatureLookup lookup, params ushort[] glyphs)
    {
        var matches = lookup.TryMatch(glyphs, out var ligature, out var length);
        return (matches, ligature, length);
    }
}
