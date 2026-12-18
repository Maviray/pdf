using System.Buffers.Binary;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fonts.Cff;

namespace Maviray.Pdf.Tests.Fonts;

// What PDF/A needs of a font that is embedded (E-04): an outline for every glyph that is used, and, for a font embedded
// whole, tables a validator can read. Glyphs 0 to 3 are .notdef, the space, A and B; a test adds glyph 4.
public sealed class ConformingFontTests
{
    private const ushort Subset = 0x0000;
    private const ushort Whole = 0x0100;

    [Theory]
    [MemberData(nameof(TestFonts.Styles), MemberType = typeof(TestFonts))]
    public void EveryGlyphOfNotoSansPasses(string style)
    {
        var font = TestFonts.NotoSans(style);

        ConformingFont.Check(font, [.. Enumerable.Range(0, font.GlyphCount).Select(glyph => (ushort)glyph)]);
    }

    // A CFF font's glyphs are checked when its program is built, in every document, so PDF/A adds nothing to check, and
    // it has no glyf to read (P3.25 plan, ruling 12).
    [Fact]
    public void ACffFontPassesAtOnce() =>
        ConformingFont.Check(TrueTypeFont.Load(new TestFontBuilder().CffOutlines(new TestCffBuilder().Build().Data).Build()), [0, 2]);

    [Theory]
    [InlineData(Subset)]
    [InlineData(Whole)]
    public void ASoundFontPasses(ushort fsType) =>
        ConformingFont.Check(Load(Builder(fsType).CompositeGlyph(500, new TestComponent(2, 0), new TestComponent(3, 0))), [0, 1, 2, 4]);

    public static TheoryData<string, ushort> Damages
    {
        get
        {
            var data = new TheoryData<string, ushort>();
            foreach (var damage in new[] { "cut outline", "short header", "cycle", "component past the font", "damaged component" })
            {
                data.Add(damage, Subset);
                data.Add(damage, Whole);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Damages))]
    public void ADamagedGlyphThatIsUsedThrows(string damage, ushort fsType)
    {
        var font = Load(Damaged(damage, fsType));

        var error = Assert.Throws<InvalidDataException>(() => ConformingFont.Check(font, [0, 2, 4]));

        Assert.StartsWith("TestFont-Regular: The 'glyf' table ", error.Message, StringComparison.Ordinal);
        Assert.EndsWith(" PDF/A needs an undamaged font.", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Damages))]
    public void ADamagedGlyphThatIsntUsedIsAllowed(string damage, ushort fsType) =>
        ConformingFont.Check(Load(Damaged(damage, fsType)), [0, 1, 2, 3]);

    // Version 2.0: 32 bytes of header, the number of glyphs, an index for each, then the names past the 258 standard ones.
    [Theory]
    [InlineData(0x00010000u, new byte[0], true)]
    [InlineData(0x00030000u, new byte[0], true)]
    [InlineData(0x00020000u, new byte[] { 0, 2, 0, 0, 0, 36 }, true)]
    [InlineData(0x00020000u, new byte[] { 0, 2, 0, 0, 1, 2, 1, 65 }, true)]
    [InlineData(0x00020000u, new byte[] { 0, 2, 1, 3, 1, 2, 1, 65, 2, 66, 67, 0 }, true)]
    [InlineData(0x00020000u, new byte[0], false)]
    [InlineData(0x00020000u, new byte[] { 0xFF, 0xFF, 0xFF }, false)]
    [InlineData(0x00020000u, new byte[] { 0, 2, 0, 0, 0 }, false)]
    [InlineData(0x00020000u, new byte[] { 0, 2, 0, 0, 1, 2 }, false)]
    [InlineData(0x00020000u, new byte[] { 0, 2, 0, 0, 1, 2, 2, 65 }, false)]
    [InlineData(0x00020000u, new byte[] { 0, 2, 1, 3, 1, 2, 1, 65 }, false)]
    public void ThePostTableOfAWholeFontMustBeComplete(uint version, byte[] body, bool valid)
    {
        var post = new byte[32 + body.Length];
        BinaryPrimitives.WriteUInt32BigEndian(post, version);
        body.CopyTo(post, 32);

        ConformingFont.Check(Load(Builder(Subset).Table("post", post)), [0, 2]);
        var whole = Load(Builder(Whole).Table("post", post));
        if (valid)
        {
            ConformingFont.Check(whole, [0, 2]);
        }
        else
        {
            var error = Assert.Throws<InvalidDataException>(() => ConformingFont.Check(whole, [0, 2]));
            Assert.StartsWith("TestFont-Regular: The 'post' table ", error.Message, StringComparison.Ordinal);
            Assert.EndsWith(" PDF/A needs an undamaged font.", error.Message, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(Subset)]
    [InlineData(Whole)]
    public void AFontWithoutPostPasses(ushort fsType) => ConformingFont.Check(Load(Builder(fsType).Without("post")), [0, 2]);

    // A second record beside the one the font is read from. Its subtable needs at least its format, two bytes.
    [Theory]
    [InlineData(-2, true)]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1_000_000, false)]
    public void ACmapRecordOfAWholeFontMustPointIntoTheTable(int fromItsEnd, bool valid)
    {
        var cmap = CmapWithASecondRecord(fromItsEnd);

        ConformingFont.Check(Load(Builder(Subset).Cmap(cmap)), [0, 2]);
        var whole = Load(Builder(Whole).Cmap(cmap));
        if (valid)
        {
            ConformingFont.Check(whole, [0, 2]);
        }
        else
        {
            var error = Assert.Throws<InvalidDataException>(() => ConformingFont.Check(whole, [0, 2]));
            Assert.StartsWith("TestFont-Regular: The 'cmap' table ", error.Message, StringComparison.Ordinal);
        }
    }

    // A (3, 1) subtable in format 4 that maps A and B to glyphs 2 and 3, and a (6, 0) record after its record.
    private static byte[] CmapWithASecondRecord(int fromItsEnd)
    {
        const int SubtableOffset = 4 + (2 * 8);
        ushort[] subtable = [4, 32, 0, 4, 4, 1, 0, 'B', 0xFFFF, 0, 'A', 0xFFFF, unchecked((ushort)(2 - 'A')), 1, 0, 0];
        var cmap = new byte[SubtableOffset + (2 * subtable.Length)];
        void Word(int offset, ushort value) => BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(offset), value);

        Word(2, 2);
        Word(4, 3);
        Word(6, 1);
        BinaryPrimitives.WriteUInt32BigEndian(cmap.AsSpan(8), SubtableOffset);
        Word(12, 6);
        BinaryPrimitives.WriteUInt32BigEndian(cmap.AsSpan(16), (uint)(cmap.Length + fromItsEnd));
        for (var i = 0; i < subtable.Length; i++)
        {
            Word(SubtableOffset + (2 * i), subtable[i]);
        }

        return cmap;
    }

    private static TestFontBuilder Damaged(string damage, ushort fsType)
    {
        var builder = Builder(fsType);
        byte[] cut = [0, 5, 0, 0, 0, 0, 0, 0, 0, 0]; // five contours, and nothing after the header
        return damage switch
        {
            "cut outline" => builder.RawGlyph(500, cut),
            "short header" => builder.RawGlyph(500, [0, 1, 0, 0]),
            "cycle" => builder.CompositeGlyph(500, new TestComponent(5, 0)).CompositeGlyph(500, new TestComponent(4, 0)),
            "component past the font" => builder.CompositeGlyph(500, new TestComponent(999, 0)),
            _ => builder.CompositeGlyph(500, new TestComponent(5, 0)).RawGlyph(500, cut),
        };
    }

    private static TestFontBuilder Builder(ushort fsType) => new TestFontBuilder().FsType(fsType);

    private static TrueTypeFont Load(TestFontBuilder builder) => TrueTypeFont.Load(builder.Build());
}
