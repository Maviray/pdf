using Maviray.Pdf.Fonts.Layout;

namespace Maviray.Pdf.Tests.Fonts.Layout;

// GDEF: the glyph classes, the mark attachment classes and the mark glyph sets that the lookup flags need (P3 kerning,
// ligatures and benchmarks spec, OT-01 and OT-02; P3.2 plan, ruling 11).
public sealed class GlyphDefinitionTableTests
{
    [Fact]
    public void Version10GivesTheClasses()
    {
        var gdef = GlyphDefinitionTable.Read(new TestGdefBuilder()
            .Version(1, 0)
            .GlyphClasses((1, 1), (2, 2), (3, 3), (4, 4))
            .MarkAttachmentClasses((3, 5))
            .Build());

        Assert.Equal([1, 2, 3, 4, 0], new ushort[] { 1, 2, 3, 4, 5 }.Select(gdef.GlyphClass).Select(c => (int)c));
        Assert.Equal(5, gdef.MarkAttachmentClass(3));
        Assert.Equal(0, gdef.MarkAttachmentClass(4));
        Assert.False(gdef.IsInMarkSet(0, 3));
    }

    [Fact]
    public void Version12GivesTheMarkSets()
    {
        var gdef = GlyphDefinitionTable.Read(new TestGdefBuilder()
            .GlyphClasses((3, 3), (4, 3))
            .MarkSet(3)
            .MarkSet(4, 3)
            .Build());

        Assert.True(gdef.IsInMarkSet(0, 3));
        Assert.False(gdef.IsInMarkSet(0, 4));
        Assert.True(gdef.IsInMarkSet(1, 3));
        Assert.True(gdef.IsInMarkSet(1, 4));
        Assert.False(gdef.IsInMarkSet(2, 3)); // a set it doesn't have holds no glyph
        Assert.False(gdef.IsInMarkSet(65535, 3));
    }

    [Fact]
    public void Version13IsReadWithoutItsVariationStore()
    {
        var gdef = GlyphDefinitionTable.Read(new TestGdefBuilder()
            .Version(1, 3)
            .GlyphClasses((3, 3))
            .MarkSet(3)
            .VariationStoreOffset(0xFFFFFFF0)
            .Build());

        Assert.Equal(3, gdef.GlyphClass(3));
        Assert.True(gdef.IsInMarkSet(0, 3));
    }

    // 30,000 mark sets that share one coverage read it once (the review's C1).
    [Fact]
    public void MarkSetsSharingOneCoverageReadItOnce()
    {
        var bytes = new TestGdefBuilder().GlyphClasses((3, 3)).MarkSetsSharingOneCoverage(30_000, 3).Build();
        GlyphDefinitionTable.Read(bytes);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var gdef = GlyphDefinitionTable.Read(bytes);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(gdef.IsInMarkSet(29_999, 3));
        Assert.True(allocated < 4L * bytes.Length, $"Reading {bytes.Length} bytes allocated {allocated}.");
    }

    [Fact]
    public void OffsetsOf0MeanNoClasses()
    {
        var gdef = GlyphDefinitionTable.Read(new TestGdefBuilder().Version(1, 0).Build());

        Assert.All(new ushort[] { 0, 1, 65535 }, glyph =>
        {
            Assert.Equal(0, gdef.GlyphClass(glyph));
            Assert.Equal(0, gdef.MarkAttachmentClass(glyph));
        });
    }

    [Fact]
    public void Version2IsRefused()
    {
        var error = Assert.Throws<InvalidDataException>(() => GlyphDefinitionTable.Read(new TestGdefBuilder().Version(2, 0).Build()));

        Assert.Equal("The 'GDEF' table has version 2.0, which isn't 1.x.", error.Message);
    }

    public static TheoryData<string, byte[]> Damaged => new()
    {
        { "mark sets of format 2", new TestGdefBuilder().GlyphClasses((3, 3)).MarkSet(3).MarkSetsFormat(2).Build() },
        { "a mark set outside the table", new TestGdefBuilder().GlyphClasses((3, 3)).MarkSet(3).FirstMarkSetOffset(4000).Build() },
        { "a mark set far outside it", new TestGdefBuilder().GlyphClasses((3, 3)).MarkSet(3).FirstMarkSetOffset(0xFFFFFFF0).Build() },
    };

    [Theory]
    [MemberData(nameof(Damaged))]
    public void ADamagedTableIsRefused(string damage, byte[] gdef)
    {
        _ = damage;
        var error = Assert.Throws<InvalidDataException>(() => GlyphDefinitionTable.Read(gdef));

        Assert.StartsWith("The 'GDEF' table ", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    public void ATruncatedHeaderIsRefused(ushort minor)
    {
        var valid = new TestGdefBuilder().Version(1, minor).Build();
        GlyphDefinitionTable.Read(valid);

        for (var length = 0; length < valid.Length; length++)
        {
            var truncated = valid[..length];
            Assert.Throws<InvalidDataException>(() => GlyphDefinitionTable.Read(truncated));
        }
    }
}
