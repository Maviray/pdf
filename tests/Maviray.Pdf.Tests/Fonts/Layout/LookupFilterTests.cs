using Maviray.Pdf.Fonts.Layout;

namespace Maviray.Pdf.Tests.Fonts.Layout;

// The lookup flags, with GDEF's classes (P3 kerning, ligatures and benchmarks spec, OT-01; P3.2 plan, ruling 10). The
// glyphs: 1 a base, 2 a ligature, 3 a mark of attachment class 3 in set 0, 4 a mark of attachment class 2 in set 1,
// 5 a component, and 6 with no class.
public sealed class LookupFilterTests
{
    private static readonly ushort[] Glyphs = [1, 2, 3, 4, 5, 6];

    private static readonly GlyphDefinitionTable Definitions = GlyphDefinitionTable.Read(new TestGdefBuilder()
        .GlyphClasses((1, 1), (2, 2), (3, 3), (4, 3), (5, 4))
        .MarkAttachmentClasses((3, 3), (4, 2))
        .MarkSet(3)
        .MarkSet(4)
        .Build());

    [Fact]
    public void WithoutGdefNothingIsIgnored() =>
        Assert.Empty(Ignored(new LookupFilter(0x001E, 0, null)));

    [Theory]
    [InlineData(0x0002, new ushort[] { 1 })]
    [InlineData(0x0004, new ushort[] { 2 })]
    [InlineData(0x0008, new ushort[] { 3, 4 })]
    [InlineData(0x0001, new ushort[] { })]
    [InlineData(0x000E, new ushort[] { 1, 2, 3, 4 })]
    public void EachFlagIgnoresItsClass(ushort flags, ushort[] ignored) =>
        Assert.Equal(ignored, Ignored(new LookupFilter(flags, 0, Definitions)));

    [Fact]
    public void AnAttachmentTypeKeepsItsOwnMarks() =>
        Assert.Equal([4], Ignored(new LookupFilter(0x0300, 0, Definitions)));

    [Fact]
    public void AMarkFilteringSetKeepsItsOwnMarks() =>
        Assert.Equal([4], Ignored(new LookupFilter(0x0010, 0, Definitions)));

    // Under 0x0010 the set decides, though the attachment type 2 would keep glyph 4 and ignore glyph 3.
    [Fact]
    public void TheSetWinsOverTheAttachmentType() =>
        Assert.Equal([4], Ignored(new LookupFilter(0x0210, 0, Definitions)));

    // A set GDEF doesn't have holds no glyph, so every mark is ignored, and nothing throws (Review Focus 3).
    [Fact]
    public void ASetGdefDoesntHaveIgnoresEveryMark() =>
        Assert.Equal([3, 4], Ignored(new LookupFilter(0x0010, 5, Definitions)));

    [Fact]
    public void TheFlagsAreKept() => Assert.Equal(0x0308, new LookupFilter(0x0308, 0, Definitions).Flags);

    private static ushort[] Ignored(LookupFilter filter) => [.. Glyphs.Where(filter.Ignores)];
}
