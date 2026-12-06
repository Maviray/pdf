using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Layout;

namespace Maviray.Pdf.Tests.Fonts.Layout;

// OpenType coverage tables, formats 1 and 2 (P3 kerning, ligatures and benchmarks spec, OT-01 and OT-02; P3.2 plan,
// ruling 4): each covered glyph's index, and every damaged form refused.
public sealed class CoverageTableTests
{
    [Fact]
    public void AFormat1CoverageIndexesItsGlyphs()
    {
        var coverage = Read(TestLayoutBytes.Coverage(3, 7, 9));

        Assert.Equal(3, coverage.Count);
        Assert.Equal([0, 1, 2], new ushort[] { 3, 7, 9 }.Select(coverage.IndexOf));
        Assert.All(new ushort[] { 0, 5, 8, 10, 65535 }, glyph => Assert.Equal(-1, coverage.IndexOf(glyph)));
    }

    [Fact]
    public void AFormat2CoverageIndexesItsRanges()
    {
        var coverage = Read(TestLayoutBytes.CoverageRanges((10, 12, 0), (20, 20, 3)));

        Assert.Equal(4, coverage.Count);
        Assert.Equal(0, coverage.IndexOf(10));
        Assert.Equal(2, coverage.IndexOf(12));
        Assert.Equal(3, coverage.IndexOf(20));
        Assert.All(new ushort[] { 0, 9, 13, 19, 21, 65535 }, glyph => Assert.Equal(-1, coverage.IndexOf(glyph)));
    }

    // A range is kept as a range, so a font can't make the reader hold one entry per glyph (Review Focus 1).
    [Fact]
    public void AWideRangeIsntExpanded()
    {
        var bytes = TestLayoutBytes.CoverageRanges((0, 65535, 0));
        Read(bytes);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var coverage = Read(bytes);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(65535, coverage.IndexOf(65535));
        Assert.Equal(65536, coverage.Count);
        Assert.True(allocated < 1024, $"Reading one range allocated {allocated} bytes.");
    }

    [Fact]
    public void AnUnknownFormatIsRefused()
    {
        var error = Assert.Throws<InvalidDataException>(() => Read(TestLayoutBytes.Words(3, 0)));

        Assert.Equal("The 'GPOS' table has a coverage of format 3, which isn't 1 or 2.", error.Message);
    }

    public static TheoryData<string, byte[]> Damaged => new()
    {
        { "a glyph twice", TestLayoutBytes.Coverage(7, 7) },
        { "glyphs falling", TestLayoutBytes.Coverage(9, 7) },
        { "a range ending before it starts", TestLayoutBytes.CoverageRanges((12, 10, 0)) },
        { "overlapping ranges", TestLayoutBytes.CoverageRanges((10, 12, 0), (12, 14, 3)) },
        { "ranges out of order", TestLayoutBytes.CoverageRanges((20, 21, 0), (10, 12, 2)) },
        { "a first start index of 1", TestLayoutBytes.CoverageRanges((10, 12, 1)) },
        { "a second start index of 2", TestLayoutBytes.CoverageRanges((10, 12, 0), (20, 20, 2)) },
    };

    [Theory]
    [MemberData(nameof(Damaged))]
    public void ADamagedCoverageIsRefused(string damage, byte[] bytes)
    {
        _ = damage;
        var error = Assert.Throws<InvalidDataException>(() => Read(bytes));

        Assert.StartsWith("The 'GPOS' table ", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void EveryTruncationIsRefused(int format)
    {
        var valid = format == 1 ? TestLayoutBytes.Coverage(3, 7, 9) : TestLayoutBytes.CoverageRanges((10, 12, 0), (20, 20, 3));
        Read(valid);

        for (var length = 0; length < valid.Length; length++)
        {
            var truncated = valid[..length];
            Assert.Throws<InvalidDataException>(() => Read(truncated));
        }
    }

    private static CoverageTable Read(byte[] bytes) => CoverageTable.Read(new FontTableReader(bytes, "GPOS"), 0);
}
