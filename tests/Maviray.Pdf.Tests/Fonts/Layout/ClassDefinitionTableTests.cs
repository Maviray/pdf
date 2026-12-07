using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Layout;

namespace Maviray.Pdf.Tests.Fonts.Layout;

// OpenType class definition tables, formats 1 and 2 (P3 kerning, ligatures and benchmarks spec, OT-01 and OT-02; P3.2
// plan, ruling 4): each glyph's class, 0 for a glyph none names, and every damaged form refused.
public sealed class ClassDefinitionTableTests
{
    [Fact]
    public void AFormat1DefinitionGivesEachGlyphItsClass()
    {
        var classes = Read(TestLayoutBytes.ClassDefinition(5, 1, 0, 2));

        Assert.Equal([0, 1, 0, 2, 0], new ushort[] { 4, 5, 6, 7, 8 }.Select(classes.ClassOf).Select(c => (int)c));
        Assert.Equal(0, classes.ClassOf(65535));
        Assert.Equal(2, classes.HighestClass);
    }

    [Fact]
    public void AFormat2DefinitionGivesEachRangeItsClass()
    {
        var classes = Read(TestLayoutBytes.ClassRanges((10, 12, 1), (20, 21, 3)));

        Assert.Equal(1, classes.ClassOf(11));
        Assert.Equal(0, classes.ClassOf(15));
        Assert.Equal(3, classes.ClassOf(21));
        Assert.Equal(0, classes.ClassOf(9));
        Assert.Equal(0, classes.ClassOf(22));
        Assert.Equal(3, classes.HighestClass);
    }

    [Fact]
    public void TheEmptyDefinitionGivesClass0()
    {
        Assert.All(new ushort[] { 0, 1, 1000, 65535 }, glyph => Assert.Equal(0, ClassDefinitionTable.Empty.ClassOf(glyph)));
        Assert.Equal(0, ClassDefinitionTable.Empty.HighestClass);
    }

    public static TheoryData<string, byte[]> Damaged => new()
    {
        { "format 0", TestLayoutBytes.Words(0, 0) },
        { "format 3", TestLayoutBytes.Words(3, 0) },
        { "a range ending before it starts", TestLayoutBytes.ClassRanges((12, 10, 1)) },
        { "overlapping ranges", TestLayoutBytes.ClassRanges((10, 12, 1), (12, 14, 2)) },
        { "ranges out of order", TestLayoutBytes.ClassRanges((20, 21, 1), (10, 12, 2)) },
        { "glyphs past 65,535", TestLayoutBytes.ClassDefinition(65535, 1, 2) },
    };

    [Theory]
    [MemberData(nameof(Damaged))]
    public void ADamagedDefinitionIsRefused(string damage, byte[] bytes)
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
        var valid = format == 1 ? TestLayoutBytes.ClassDefinition(5, 1, 0, 2) : TestLayoutBytes.ClassRanges((10, 12, 1), (20, 21, 3));
        Read(valid);

        for (var length = 0; length < valid.Length; length++)
        {
            var truncated = valid[..length];
            Assert.Throws<InvalidDataException>(() => Read(truncated));
        }
    }

    public static TheoryData<string, byte[]> Definitions => new()
    {
        { "format 1, empty, from glyph 5", TestLayoutBytes.ClassDefinition(5) },
        { "format 1, to glyph 65,535", TestLayoutBytes.ClassDefinition(65_533, 1, 2, 3) },
        { "format 1", TestLayoutBytes.ClassDefinition(10, 1, 0, 2) },
        { "format 2, empty", TestLayoutBytes.ClassRanges() },
        { "format 2, to glyph 65,535", TestLayoutBytes.ClassRanges((4, 9, 1), (65_530, 65_535, 2)) },
    };

    // P3.5 plan, Task 6a, and its review's Critical 1: the array a hot path reads gives every glyph the class ClassOf
    // gives it, 0 past its end, whatever the definition holds, an empty one too.
    [Theory]
    [MemberData(nameof(Definitions))]
    public void ToArrayGivesEachGlyphItsClass(string name, byte[] bytes)
    {
        var definition = Read(bytes);

        var classes = definition.ToArray();

        for (var glyph = 0; glyph <= ushort.MaxValue; glyph++)
        {
            var expected = definition.ClassOf((ushort)glyph);
            Assert.True(expected == (glyph < classes.Length ? classes[glyph] : 0), $"{name}: glyph {glyph}");
        }
    }

    [Fact]
    public void TheEmptyDefinitionsArrayIsEmpty() => Assert.Empty(ClassDefinitionTable.Empty.ToArray());

    private static ClassDefinitionTable Read(byte[] bytes) => ClassDefinitionTable.Read(new FontTableReader(bytes, "GPOS"), 0);
}
