using System.Diagnostics;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Layout;

namespace Maviray.Pdf.Tests.Fonts.Layout;

// The script, feature and lookup lists that GSUB and GPOS share (P3 kerning, ligatures and benchmarks spec, OT-01 and
// OT-02; P3.2 plan, rulings 3 and 6): which lookups a feature selects, and each lookup's type, flags and subtables.
public sealed class LayoutCommonTests
{
    private static readonly byte[] SubtableA = [0, 1, 0, 2, 0, 3];
    private static readonly byte[] SubtableB = [0, 4, 0, 5];

    [Fact]
    public void TheDefaultSystemsOfTheFourScriptsAreRead()
    {
        var table = Lookups(8)
            .Feature("kern", [0], "DFLT")
            .Feature("kern", [3, 2], "latn")
            .Feature("kern", [5], "cyrl")
            .Feature("kern", [2], "grek")
            .Feature("kern", [7], "arab")
            .LanguageFeature("latn", "TRK", "kern", [6])
            .Build();

        AssertSelects([0, 2, 3, 5], true, table, "kern");
    }

    [Fact]
    public void ARequiredFeatureCounts()
    {
        var table = Lookups(8)
            .RequiredFeature("latn", "kern", [4])
            .Feature("kern", [1], "latn")
            .RequiredFeature("DFLT", "aalt", [6])
            .Build();

        AssertSelects([1, 4], true, table, "kern");
    }

    [Fact]
    public void AnotherTagOrScriptSelectsNothing()
    {
        AssertSelects([], false, Lookups(1).Feature("mark", [0], "latn").Build(), "kern");
        AssertSelects([], false, Lookups(1).Feature("kern", [0], "arab").Build(), "kern");
    }

    [Fact]
    public void AFeatureWithNoLookupsIsStillAFeature() =>
        AssertSelects([], true, Lookups(1).Feature("kern", [], "latn").Build(), "kern");

    // Version 1.1's feature variations offset points nowhere, and isn't followed.
    [Fact]
    public void Version11IsRead() =>
        AssertSelects([0], true, Lookups(1).Feature("kern", [0], "latn").Version(1, 1).Build(), "kern");

    [Fact]
    public void Version2IsRefused()
    {
        var table = Lookups(1).Feature("kern", [0], "latn").Version(2, 0).Build();

        var error = Assert.Throws<InvalidDataException>(() => Select(table, "kern"));

        Assert.Equal("The 'GPOS' table has version 2.0, which isn't 1.x.", error.Message);
    }

    [Fact]
    public void AFeatureIndexPastTheFeaturesIsRefused()
    {
        var table = Lookups(1).Feature("kern", [0], "latn").FeatureIndex("latn", 5).Build();

        var error = Assert.Throws<InvalidDataException>(() => Select(table, "kern"));

        Assert.StartsWith("The 'GPOS' table ", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALookupIndexPastTheLookupsIsRefused()
    {
        var table = Lookups(4).Feature("kern", [9], "latn").Build();

        var error = Assert.Throws<InvalidDataException>(() => Select(table, "kern"));

        Assert.Equal("The 'GPOS' table names lookup 9 in its 'kern' feature, past its 4 lookups.", error.Message);
    }

    // A feature named over and over, each time naming one lookup over and over, is read once: the work stays bounded
    // by the table's size (OT-02), where reading it each time would take a billion steps.
    [Fact]
    public void AFeatureNamedOverAndOverIsReadOnce()
    {
        var builder = Lookups(1).Feature("kern", [.. Enumerable.Repeat((ushort)0, 32_000)], "DFLT");
        for (var i = 1; i < 32_000; i++)
        {
            builder.FeatureIndex("DFLT", 0);
        }

        var table = builder.Build();
        var clock = Stopwatch.StartNew();

        AssertSelects([0], true, table, "kern");
        Assert.True(clock.ElapsedMilliseconds < 1000, $"The selection took {clock.ElapsedMilliseconds} ms.");
    }

    // A script record repeated 10,000 times, its system naming one feature 30,000 times, is read once (the review's I1).
    [Fact]
    public void RepeatedScriptRecordsAreReadOnce()
    {
        var builder = Lookups(1).Feature("kern", [0], "latn");
        for (var i = 1; i < 30_000; i++)
        {
            builder.FeatureIndex("latn", 0);
        }

        var table = builder.RepeatScript("latn", 10_000).Build();
        var clock = Stopwatch.StartNew();

        AssertSelects([0], true, table, "kern");
        Assert.True(clock.ElapsedMilliseconds < 500, $"The selection took {clock.ElapsedMilliseconds} ms.");
    }

    [Fact]
    public void ALookupGivesItsTypeFlagsAndSubtables()
    {
        var table = new TestLayoutTable().Lookup(2, 0x0008, SubtableA, SubtableB).Build();

        var lookup = Read(table, 0, 9);

        Assert.Equal((0, (ushort)2, (ushort)0x0008, (ushort)0), (lookup.Index, lookup.Type, lookup.Flags, lookup.MarkFilteringSet));
        Assert.Equal(2, lookup.SubtableOffsets.Length);
        Assert.Equal(SubtableA, table.AsSpan(lookup.SubtableOffsets[0], SubtableA.Length).ToArray());
        Assert.Equal(SubtableB, table.AsSpan(lookup.SubtableOffsets[1], SubtableB.Length).ToArray());
    }

    [Fact]
    public void ALookupGivesItsMarkFilteringSet()
    {
        var table = new TestLayoutTable().Lookup(2, 0).Lookup(2, 0x0018, 3, SubtableA).Build();

        var lookup = Read(table, 1, 9);

        Assert.Equal((1, (ushort)0x0018, (ushort)3), (lookup.Index, lookup.Flags, lookup.MarkFilteringSet));
        Assert.Equal(SubtableA, table.AsSpan(lookup.SubtableOffsets[0], SubtableA.Length).ToArray());
    }

    [Fact]
    public void AnExtensionGivesTheTypeAndSubtableBehindIt()
    {
        var table = new TestLayoutTable().Lookup(9, 0, TestLayoutBytes.Extension(2, SubtableA), TestLayoutBytes.Extension(2, SubtableB)).Build();

        var lookup = Read(table, 0, 9);

        Assert.Equal(2, lookup.Type);
        Assert.Equal(SubtableA, table.AsSpan(lookup.SubtableOffsets[0], SubtableA.Length).ToArray());
        Assert.Equal(SubtableB, table.AsSpan(lookup.SubtableOffsets[1], SubtableB.Length).ToArray());
    }

    public static TheoryData<string, byte[]> DamagedExtensions => new()
    {
        { "an extension of an extension", new TestLayoutTable().Lookup(9, 0, TestLayoutBytes.Extension(9, TestLayoutBytes.Extension(2, SubtableA))).Build() },
        { "two extension types", new TestLayoutTable().Lookup(9, 0, TestLayoutBytes.Extension(2, SubtableA), TestLayoutBytes.Extension(4, SubtableB)).Build() },
        { "an extension outside the table", new TestLayoutTable().Lookup(9, 0, TestLayoutBytes.Words(1, 2, 0x7FFF, 0xFFF0)).Build() },
        { "extension format 2", new TestLayoutTable().Lookup(9, 0, TestLayoutBytes.Words(2, 2, 0, 8)).Build() },
    };

    [Theory]
    [MemberData(nameof(DamagedExtensions))]
    public void ADamagedExtensionIsRefused(string damage, byte[] table)
    {
        _ = damage;
        var error = Assert.Throws<InvalidDataException>(() => Read(table, 0, 9));

        Assert.StartsWith("The 'GPOS' table ", error.Message, StringComparison.Ordinal);
    }

    private static void AssertSelects(int[] lookups, bool hasFeature, byte[] table, string tag)
    {
        var selection = Select(table, tag);
        Assert.Equal(lookups, selection.Lookups);
        Assert.Equal(hasFeature, selection.HasFeature);
    }

    private static TestLayoutTable Lookups(int count)
    {
        var table = new TestLayoutTable();
        for (var i = 0; i < count; i++)
        {
            table.Lookup(2, 0);
        }

        return table;
    }

    private static (int[] Lookups, bool HasFeature) Select(byte[] table, string tag)
    {
        var lookups = LayoutCommon.SelectLookups(new FontTableReader(table, "GPOS"), tag, out var hasFeature);
        return (lookups, hasFeature);
    }

    private static LayoutLookup Read(byte[] table, int index, ushort extensionType) =>
        LayoutCommon.ReadLookup(new FontTableReader(table, "GPOS"), index, extensionType);
}
