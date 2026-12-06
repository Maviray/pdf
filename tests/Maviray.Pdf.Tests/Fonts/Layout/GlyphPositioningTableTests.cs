using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Layout;

namespace Maviray.Pdf.Tests.Fonts.Layout;

// GPOS's `kern` pair adjustments, formats 1 and 2 (P3 kerning, ligatures and benchmarks spec, OT-01, OT-02 and KL-02;
// P3.2 plan, rulings 6 to 8): the first subtable that applies decides, only the advances are taken, and every damaged or
// oversized form is refused or held within the table's bytes.
public sealed class GlyphPositioningTableTests
{
    private const ushort A = 1;
    private const ushort V = 2;
    private const ushort W = 3;
    private const ushort T = 4;
    private const ushort O = 5;
    private const ushort X = 6;

    private static readonly byte[] Classes = TestLayoutBytes.KernClasses(
        [A, T],
        TestLayoutBytes.ClassRanges((A, A, 1), (T, T, 2)),
        TestLayoutBytes.ClassRanges((V, V, 1), (O, O, 2)),
        new short[,] { { 0, 0, 0 }, { 0, -70, 0 }, { 0, -20, -40 } });

    [Fact]
    public void AFormat1SubtableAdjustsItsListedPairs()
    {
        var lookup = OneLookup(TestLayoutBytes.KernPairs((A, V, -80), (A, W, -60)));

        Assert.Equal((true, -80, 0), Adjust(lookup, A, V));
        Assert.Equal((true, -60, 0), Adjust(lookup, A, W));
        Assert.False(Adjust(lookup, A, X).Applies);
        Assert.False(Adjust(lookup, V, A).Applies);
    }

    // Every field is set, the device offsets pointing nowhere: only each record's XAdvance is taken.
    [Fact]
    public void OnlyTheAdvancesAreTaken()
    {
        var subtable = TestLayoutBytes.PairSets(0x00FF, 0x00FF, [A], [(V, new short[] { 1, 2, -30, 4, 0x7FFF, 0x7FFF, 0x7FFF, 0x7FFF }, new short[] { 5, 6, -7, 8, 0x7FFF, 0x7FFF, 0x7FFF, 0x7FFF })]);

        Assert.Equal((true, -30, -7), Adjust(OneLookup(subtable), A, V));
    }

    [Fact]
    public void ReservedValueFormatBitsAreIgnored()
    {
        var subtable = TestLayoutBytes.PairSets(0x0104, 0, [A], [(V, new short[] { -25 }, Array.Empty<short>()), (W, new short[] { -15 }, Array.Empty<short>())]);

        Assert.Equal((true, -15, 0), Adjust(OneLookup(subtable), A, W));
    }

    [Fact]
    public void AFormat2SubtableAdjustsByClass()
    {
        var lookup = OneLookup(Classes);

        Assert.Equal((true, -70, 0), Adjust(lookup, A, V));
        Assert.Equal((true, -20, 0), Adjust(lookup, T, V));
        Assert.Equal((true, -40, 0), Adjust(lookup, T, O));
        Assert.Equal((true, 0, 0), Adjust(lookup, A, O)); // it applies, because its coverage holds A
        Assert.Equal((true, 0, 0), Adjust(lookup, A, X)); // class 0
        Assert.False(Adjust(lookup, V, A).Applies);
    }

    [Fact]
    public void TheFirstSubtableThatAppliesDecides()
    {
        var zeros = TestLayoutBytes.KernClasses([A], TestLayoutBytes.ClassRanges(), TestLayoutBytes.ClassRanges(), new short[1, 1]);
        var pairs = TestLayoutBytes.KernPairs((A, V, -80));

        Assert.Equal((true, 0, 0), Adjust(OneLookup(zeros, pairs), A, V));
        Assert.Equal((true, -80, 0), Adjust(OneLookup(pairs, zeros), A, V));
    }

    [Fact]
    public void ExtensionsReadTheSame()
    {
        var pairs = ReadLookups(new TestLayoutTable().Lookup(9, 0, TestLayoutBytes.Extension(2, TestLayoutBytes.KernPairs((A, V, -80)))));
        var classes = ReadLookups(new TestLayoutTable().Lookup(9, 0, TestLayoutBytes.Extension(2, Classes)));

        Assert.Equal((true, -80, 0), Adjust(Assert.Single(pairs.KerningLookups), A, V));
        Assert.Equal((true, -40, 0), Adjust(Assert.Single(classes.KerningLookups), T, O));
    }

    [Fact]
    public void LookupsOfOtherTypesAreSkipped()
    {
        var both = ReadLookups(new TestLayoutTable().Lookup(8, 0).Lookup(2, 0, TestLayoutBytes.KernPairs((A, V, -80))), 0, 1);
        var chainedOnly = ReadLookups(new TestLayoutTable().Lookup(8, 0), 0);
        var none = GlyphPositioningTable.Read(new TestLayoutTable().Lookup(2, 0).Feature("mark", [0], "latn").Build(), null);

        Assert.True(both.HasKerning);
        Assert.Equal([1], both.KerningLookups.Select(l => l.Index));
        Assert.True(chainedOnly.HasKerning);
        Assert.Empty(chainedOnly.KerningLookups);
        Assert.False(none.HasKerning);
        Assert.Empty(none.KerningLookups);
    }

    [Fact]
    public void ALookupKeepsItsFilter()
    {
        var definitions = GlyphDefinitionTable.Read(new TestGdefBuilder().GlyphClasses((A, 1), (7, 3)).Build());
        var table = new TestLayoutTable().Lookup(2, 0x0008, TestLayoutBytes.KernPairs((A, V, -80))).Feature("kern", [0], "latn").Build();

        var filter = Assert.Single(GlyphPositioningTable.Read(table, definitions).KerningLookups).Filter;

        Assert.Equal(0x0008, filter.Flags);
        Assert.True(filter.Ignores(7));
        Assert.False(filter.Ignores(A));
    }

    public static TheoryData<string, byte[]> Damaged => new()
    {
        { "fewer pair sets than glyphs", TestLayoutBytes.PairSets(4, 0, [A, T], [(V, new short[] { -80 }, Array.Empty<short>())]) },
        { "second glyphs falling", TestLayoutBytes.PairSets(4, 0, [A], [(W, new short[] { -1 }, Array.Empty<short>()), (V, new short[] { -2 }, Array.Empty<short>())]) },
        { "a second glyph twice", TestLayoutBytes.PairSets(4, 0, [A], [(V, new short[] { -1 }, Array.Empty<short>()), (V, new short[] { -2 }, Array.Empty<short>())]) },
        { "format 3", TestLayoutBytes.Words(3, 0, 0, 0, 0, 0, 0, 0) },
        { "a first class past the count", TestLayoutBytes.KernClasses([A], TestLayoutBytes.ClassRanges((A, A, 2)), TestLayoutBytes.ClassRanges(), new short[2, 1]) },
        { "a second class past the count", TestLayoutBytes.KernClasses([A], TestLayoutBytes.ClassRanges(), TestLayoutBytes.ClassRanges((V, V, 1)), new short[1, 1]) },
        { "records past the end", [.. TestLayoutBytes.Words(2, 16, 4, 0, 22, 26, 1000, 1000), .. TestLayoutBytes.Coverage(A), .. TestLayoutBytes.ClassRanges(), .. TestLayoutBytes.ClassRanges()] },
    };

    [Theory]
    [MemberData(nameof(Damaged))]
    public void ADamagedSubtableIsRefused(string damage, byte[] subtable)
    {
        _ = damage;
        var error = Assert.Throws<InvalidDataException>(() => OneLookup(subtable));

        Assert.StartsWith("The 'GPOS' table ", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void EveryTruncationIsRefused(int format)
    {
        var valid = format == 1 ? TestLayoutBytes.KernPairs((A, V, -80), (A, W, -60), (T, O, -30)) : Classes;
        GlyphPositioningTable.ReadPairSubtable(new FontTableReader(valid, "GPOS"), 0);

        for (var length = 0; length < valid.Length; length++)
        {
            var truncated = valid[..length];
            Assert.Throws<InvalidDataException>(() => GlyphPositioningTable.ReadPairSubtable(new FontTableReader(truncated, "GPOS"), 0));
        }
    }

    // 65,535 by 65,535 classes without values hold nothing, so reading them allocates almost nothing (Review Focus 1).
    [Fact]
    public void AHugeClassMatrixWithoutValuesHoldsNothing()
    {
        var subtable = TestLayoutBytes.ClassPairs(0, 0, [A], TestLayoutBytes.ClassRanges((A, A, 65534)), TestLayoutBytes.ClassRanges((V, V, 65534)), 65535, 65535, (_, _) => ([], []));
        var table = new TestLayoutTable().Lookup(2, 0, subtable).Feature("kern", [0], "latn").Build();
        GlyphPositioningTable.Read(table, null);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var gpos = GlyphPositioningTable.Read(table, null);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal((true, 0, 0), Adjust(Assert.Single(gpos.KerningLookups), A, V));
        Assert.True(allocated < 1_000_000, $"Reading it allocated {allocated} bytes.");
    }

    // 2,000 distinct subtables share one coverage of 10,000 glyphs: reading each would take 20 million entries from 56 KB,
    // so the table is refused (OT-02's bounded work).
    [Fact]
    public void PartsThatSubtablesShareSpendTheReadBudget()
    {
        const int Subtables = 2_000;
        var headers = Enumerable.Range(0, Subtables).SelectMany(i =>
            TestLayoutBytes.Words(2, (ushort)((16 * Subtables) + 4 - (16 * i)), 0, 0, (ushort)((16 * Subtables) - (16 * i)), (ushort)((16 * Subtables) - (16 * i)), 1, 1));
        byte[] body = [.. headers, .. TestLayoutBytes.ClassRanges(), .. TestLayoutBytes.Coverage([.. Enumerable.Range(100, 10_000).Select(g => (ushort)g)])];
        var table = new TestLayoutTable().RawLookup(2, 0, body, [.. Enumerable.Range(0, Subtables).Select(i => 16 * i)]).Feature("kern", [0], "latn").Build();

        var error = Assert.Throws<InvalidDataException>(() => GlyphPositioningTable.Read(table, null));

        Assert.EndsWith("so its parts must overlap or repeat.", error.Message, StringComparison.Ordinal);
    }

    // A subtable that one lookup names 30,000 times is read, and tried, once (the review's C1): reading allocates a small
    // multiple of the table, where reading it each time kept 1,000 times as much.
    [Fact]
    public void ASubtableRepeatedInALookupIsReadOnce()
    {
        var table = new TestLayoutTable().LookupRepeating(2, 0, TestLayoutBytes.KernPairs((A, V, -80)), 30_000).Feature("kern", [0], "latn").Build();
        GlyphPositioningTable.Read(table, null);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var gpos = GlyphPositioningTable.Read(table, null);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal((true, -80, 0), Adjust(Assert.Single(gpos.KerningLookups), A, V));
        Assert.True(allocated < 4L * table.Length, $"Reading {table.Length} bytes allocated {allocated}.");
    }

    // 2,000 lookups that share one subtable read it once, and each applies it.
    [Fact]
    public void ASubtableSharedByLookupsIsReadOnce()
    {
        const int Lookups = 2_000;
        var table = new TestLayoutTable()
            .LookupsSharingOneSubtable(Lookups, 2, 0, TestLayoutBytes.KernPairs((A, V, -80)))
            .Feature("kern", [.. Enumerable.Range(0, Lookups).Select(i => (ushort)i)], "latn")
            .Build();
        GlyphPositioningTable.Read(table, null);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var gpos = GlyphPositioningTable.Read(table, null);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(Lookups, gpos.KerningLookups.Count);
        Assert.All(gpos.KerningLookups, lookup => Assert.Equal((true, -80, 0), Adjust(lookup, A, V)));
        Assert.True(allocated < 32L * table.Length, $"Reading {table.Length} bytes allocated {allocated}.");
    }

    // A font compiler shares one pair set among glyphs that kern alike: it is read once, not once for each glyph.
    [Fact]
    public void APairSetSharedByManyGlyphsIsReadOnce()
    {
        var firsts = Enumerable.Range(1, 1000).Select(g => (ushort)g).ToArray();
        var set = Enumerable.Range(2000, 1000).Select(g => ((ushort)g, (short)(1990 - g))).ToArray();

        var lookup = OneLookup(TestLayoutBytes.KernPairsSharingOneSet(firsts, set));

        Assert.Equal((true, -510, 0), Adjust(lookup, 500, 2500));
        Assert.Equal((true, -10, 0), Adjust(lookup, 1, 2000));
    }

    private static PairAdjustmentLookup OneLookup(params byte[][] subtables) =>
        Assert.Single(ReadLookups(new TestLayoutTable().Lookup(2, 0, subtables)).KerningLookups);

    private static GlyphPositioningTable ReadLookups(TestLayoutTable table, params ushort[] kernLookups) =>
        GlyphPositioningTable.Read(table.Feature("kern", kernLookups.Length == 0 ? [0] : kernLookups, "latn").Build(), null);

    private static (bool Applies, int First, int Second) Adjust(PairAdjustmentLookup lookup, ushort first, ushort second)
    {
        var applies = lookup.TryGetAdjustment(first, second, out var firstAdvance, out var secondAdvance);
        return (applies, firstAdvance, secondAdvance);
    }
}
