using Maviray.Pdf.Fonts.Layout;

namespace Maviray.Pdf.Tests.Fonts.Layout;

// The legacy `kern` table, Microsoft's version 0 (P3 kerning, ligatures and benchmarks spec, OT-01 and OT-02; P3.2
// plan, ruling 12): horizontal format-0 subtables that are neither minimums nor cross-stream, their values added in
// order, an override replacing them.
public sealed class LegacyKerningTableTests
{
    private const ushort A = 1;
    private const ushort V = 2;
    private const ushort W = 3;
    private const ushort Horizontal = 0x0001;

    [Fact]
    public void AHorizontalSubtableGivesItsPairs()
    {
        var kern = Read(new TestKernBuilder().Subtable(Horizontal, (A, V, -80), (A, W, -60)));

        Assert.Equal(-80, kern.Adjustment(A, V));
        Assert.Equal(-60, kern.Adjustment(A, W));
        Assert.Equal(0, kern.Adjustment(V, A));
        Assert.Equal(0, kern.Adjustment(W, W));
    }

    [Fact]
    public void OtherSubtablesAreSkipped()
    {
        var kern = Read(new TestKernBuilder()
            .Subtable(0x0000, (A, V, -100))
            .Subtable(0x0003, (A, V, -200))
            .Subtable(0x0005, (A, V, -300))
            .RawSubtable(0x0201, TestLayoutBytes.Words(9, 8, 7, 6, 5, 4))
            .Subtable(Horizontal, (A, W, -40)));

        Assert.Equal(0, kern.Adjustment(A, V));
        Assert.Equal(-40, kern.Adjustment(A, W));
    }

    [Fact]
    public void ValuesAddUpUntilAnOverride()
    {
        var builder = new TestKernBuilder().Subtable(Horizontal, (A, V, -50)).Subtable(Horizontal, (A, V, -30), (A, W, -5));

        Assert.Equal(-80, Read(builder).Adjustment(A, V));
        var overridden = Read(builder.Subtable(0x0009, (A, V, -10)));
        Assert.Equal(-10, overridden.Adjustment(A, V));
        Assert.Equal(-5, overridden.Adjustment(A, W));
    }

    // 11,000 pairs need 66,014 bytes, so the length field reads 478. The pairs' count gives the extent (Review Focus 4).
    [Fact]
    public void AnOverflowedLengthIsntTrusted()
    {
        var pairs = Enumerable.Range(0, 11_000).Select(k => ((ushort)(100 + (k / 100)), (ushort)(200 + (k % 100)), (short)(-(k % 50) - 1))).ToArray();

        var kern = Read(new TestKernBuilder().Subtable(Horizontal, pairs).Subtable(Horizontal, (A, V, -7)));

        Assert.All(pairs, pair => Assert.Equal(pair.Item3, kern.Adjustment(pair.Item1, pair.Item2)));
        Assert.Equal(-7, kern.Adjustment(A, V));
    }

    // A format-0 subtable whose length is 4 more than its pairs need is stepped over by its length, as fontTools reads
    // it, so the subtable after it is read too (P3.3 plan, ruling 9).
    [Fact]
    public void APaddedSubtableIsSteppedOverByItsLength()
    {
        var padded = TestLayoutBytes.Words(1, 0, 0, 0, A, V, unchecked((ushort)-80), 0, 0);

        var kern = Read(new TestKernBuilder().RawSubtable(Horizontal, padded).Subtable(Horizontal, (A, W, -60)));

        Assert.Equal(-80, kern.Adjustment(A, V));
        Assert.Equal(-60, kern.Adjustment(A, W));
    }

    // One pair needs 20 bytes: before another subtable, a length of 18 is neither that nor that modulo 65,536, so the table
    // is refused, as fontTools can't read it either.
    [Fact]
    public void ALengthThatFitsNeitherWayIsRefused()
    {
        var kern = new TestKernBuilder().Subtable(Horizontal, (A, V, -80)).Subtable(Horizontal, (A, W, -60)).Build();
        kern[7] = 18;

        Assert.Throws<InvalidDataException>(() => LegacyKerningTable.Read(kern));
    }

    // A table's only subtable needs no length to step over, and fontTools ignores it there, as fonts such as Open Sans and
    // Calibri set it wrong (the review's finding 2): its pairs are read whatever it says.
    [Theory]
    [InlineData(18)]
    [InlineData(0)]
    [InlineData(255)]
    public void AnOnlySubtablesLengthIsntChecked(byte length)
    {
        var kern = new TestKernBuilder().Subtable(Horizontal, (A, V, -80)).Build();
        kern[6] = length == 255 ? (byte)1 : (byte)0;
        kern[7] = length;

        Assert.Equal(-80, Read(kern).Adjustment(A, V));
    }

    [Fact]
    public void ApplesVersion1IsntRead() =>
        Assert.Null(LegacyKerningTable.Read(new TestKernBuilder().Version(0x00010000).Subtable(Horizontal, (A, V, -80)).Build()));

    public static TheoryData<string, byte[]> Damaged => new()
    {
        { "version 2", new TestKernBuilder().Version(2).Subtable(Horizontal, (A, V, -80)).Build() },
        { "pairs out of order", new TestKernBuilder().Subtable(Horizontal, (A, W, -1), (A, V, -2)).Build() },
        { "a pair twice", new TestKernBuilder().Subtable(Horizontal, (A, V, -1), (A, V, -2)).Build() },
        { "more pairs than the table holds", new TestKernBuilder().RawSubtable(Horizontal, TestLayoutBytes.Words(5, 0, 0, 0, A, V, unchecked((ushort)-80))).Build() },
    };

    [Theory]
    [MemberData(nameof(Damaged))]
    public void ADamagedTableIsRefused(string damage, byte[] kern)
    {
        _ = damage;
        var error = Assert.Throws<InvalidDataException>(() => LegacyKerningTable.Read(kern));

        Assert.StartsWith("The 'kern' table ", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryTruncationIsRefused()
    {
        var valid = new TestKernBuilder().Subtable(0x0000, (A, V, -1)).RawSubtable(0x0201, TestLayoutBytes.Words(9, 8)).Subtable(Horizontal, (A, V, -80), (A, W, -60)).Build();
        Read(valid);

        for (var length = 0; length < valid.Length; length++)
        {
            var truncated = valid[..length];
            Assert.Throws<InvalidDataException>(() => LegacyKerningTable.Read(truncated));
        }
    }

    private static LegacyKerningTable Read(TestKernBuilder builder) => Read(builder.Build());

    private static LegacyKerningTable Read(byte[] kern) => Assert.IsType<LegacyKerningTable>(LegacyKerningTable.Read(kern));
}
