using System.Buffers.Binary;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fuzz;
using Maviray.Pdf.Tests.Fonts.Cff;
using Maviray.Pdf.Tests.Fonts.Layout;

namespace Maviray.Pdf.Tests.Fonts;

/// <summary>
/// Fonts are untrusted input (spec F-02): whatever the bytes, loading, every lookup and building a subset either work
/// or throw <see cref="InvalidDataException"/> or <see cref="NotSupportedException"/>, a font that loads keeps its
/// mapping contract, and a subset that builds is a readable file. These tests damage two small built fonts, one per
/// <c>cmap</c> format, in every way one truncation or one changed byte can, which is cheap and deterministic; fuzzing
/// follows in P2. Two more carry the layout tables (P3.2 plan, Task 8): GDEF, GSUB and GPOS with plain and extended
/// lookups, and a legacy <c>kern</c> table of two subtables. Two more have CFF outlines (P3.24 plan, Task 5), one
/// name-keyed and one CID-keyed, whose glyphs' programs are built too.
/// </summary>
public sealed class DamagedFontTests
{
    private static readonly byte[] Format4Font = new TestFontBuilder()
        .CompositeGlyph(700, new TestComponent(2, 0x0001), new TestComponent(3, 0x0008))
        .Build();

    private static readonly byte[] Format12Font = new TestFontBuilder()
        .CmapFormat12()
        .Map(0x1F600, 4)
        .CompositeGlyph(700, new TestComponent(2, 0x00C9), new TestComponent(3, 0x0040), new TestComponent(1, 0x0180))
        .CompositeGlyph(800, new TestComponent(4, 0x0002), new TestComponent(2, 0x0002))
        .Build();

    private static readonly byte[] LayoutFont = new TestFontBuilder()
        .Table("GDEF", new TestGdefBuilder().GlyphClasses((2, 1), (3, 3)).MarkSet(3).Build())
        .Table("GSUB", new TestLayoutTable()
            .Lookup(4, 0, TestLayoutBytes.Ligatures(([2, 2], 1)))
            .Lookup(7, 0x0010, 0, TestLayoutBytes.Extension(4, TestLayoutBytes.Ligatures(([2, 3], 1))))
            .Feature("liga", [0, 1], "DFLT", "latn")
            .Build())
        .Table("GPOS", new TestLayoutTable()
            .Lookup(2, 0x0008, TestLayoutBytes.KernPairs((2, 2, -80), (2, 3, -40)))
            .Lookup(9, 0, TestLayoutBytes.Extension(2, TestLayoutBytes.KernClasses([2, 3], TestLayoutBytes.ClassRanges((2, 2, 1)), TestLayoutBytes.ClassRanges((3, 3, 1)), new short[,] { { 0, 0 }, { 0, -30 } })))
            .Feature("kern", [0, 1], "DFLT", "latn")
            .Build())
        .Build();

    private static readonly byte[] LegacyKernFont = new TestFontBuilder()
        .Table("kern", new TestKernBuilder().Subtable(0x0001, (2, 3, -50)).Subtable(0x0001, (2, 2, -20), (3, 2, -10)).Build())
        .Build();

    // Two global and two local subroutines, the second of each calling on; a hintmask after an implied vstem; a width;
    // and A, acute and Aacute, accented (P3.24 plan, Task 5).
    private static readonly byte[] CffNameKeyedFont = CffFont(
        new TestCffBuilder().ClearGlyphs()
            .Glyph(TestCharString.Of("0 0 rmoveto 500 0 rlineto 0 700 rlineto -500 0 rlineto endchar"), 0)
            .Glyph(TestCharString.Of("0 0 rmoveto -107 callsubr endchar"), 34)
            .Glyph(TestCharString.Of("50 200 rmoveto -107 callgsubr endchar"), 125)
            .Glyph(TestCharString.Of("20 30 65 194 endchar"), 300)
            .Glyph(TestCharString.Of("0 50 hstemhm 0 10 hintmask 0xC0 0 0 rmoveto -106 callgsubr endchar"), 35)
            .Glyph(TestCharString.Of("200 0 0 rmoveto 50 0 rlineto endchar"), 36)
            .GlobalSubrs(TestCharString.Of("10 0 rlineto return"), TestCharString.Of("50 0 rlineto -106 callsubr return"))
            .LocalSubrs(0, TestCharString.Of("100 0 rlineto 0 100 rlineto return"), TestCharString.Of("0 50 rlineto return"))
            .Widths(0, 500, 500),
        [500, 600, 300, 600, 650, 700],
        ('A', 1), ('B', 4), ('C', 5), (0xC1, 3));

    // Two Font DICTs, chosen by an FDSelect in format 3; a local subroutine in each; and a hintmask in a subroutine.
    private static readonly byte[] CffCidKeyedFont = CffFont(
        new TestCffBuilder().CidKeyed(2).ClearGlyphs()
            .Glyph(TestCharString.Of("endchar"), fontDict: 0)
            .Glyph(TestCharString.Of("0 0 rmoveto -107 callsubr endchar"), fontDict: 0)
            .Glyph(TestCharString.Of("0 10 hstem 0 10 vstem -107 callsubr 0 0 rmoveto 20 0 rlineto endchar"), fontDict: 1)
            .Glyph(TestCharString.Of("0 0 rmoveto 30 0 rlineto endchar"), fontDict: 1)
            .LocalSubrs(0, TestCharString.Of("100 0 rlineto 0 100 rlineto return"))
            .LocalSubrs(1, TestCharString.Of("hintmask 0xC0 return")),
        [500, 600, 650, 700],
        ('A', 1), ('B', 2), ('C', 3));

    public static TheoryData<string> Fonts => new() { "format 4", "format 12", "layout", "legacy kern", "cff name-keyed", "cff cid-keyed" };

    [Theory]
    [MemberData(nameof(Fonts))]
    public void EveryTruncationThrowsInvalidData(string kind)
    {
        var valid = FontOf(kind);
        var end = EndOfLastTable(valid);

        for (var length = 0; length < end; length++)
        {
            var file = valid[..length];
            Assert.Throws<InvalidDataException>(() => TrueTypeFont.Load(file));
        }

        for (var length = end; length <= valid.Length; length++)
        {
            FuzzTargets.ExerciseFont(TrueTypeFont.Load(valid[..length]));
        }
    }

    [Theory]
    [MemberData(nameof(Fonts))]
    public void EveryByteChangeLoadsOrThrowsTheDocumentedExceptions(string kind)
    {
        var valid = FontOf(kind);
        var escapes = new List<string>();
        for (var offset = 0; offset < valid.Length; offset++)
        {
            foreach (var value in new byte[] { 0x00, 0x7F, 0x80, 0xFF })
            {
                var file = (byte[])valid.Clone();
                file[offset] = value;
                TrueTypeFont font;
                try
                {
                    font = TrueTypeFont.Load(file);
                }
                catch (Exception error) when (error is InvalidDataException or NotSupportedException)
                {
                    continue; // documented
                }
#pragma warning disable CA1031 // every other exception is the finding this test reports
                catch (Exception error)
                {
                    escapes.Add($"byte {offset} = 0x{value:X2}, loading: {error.GetType().Name}: {error.Message}");
                    continue;
                }

                try
                {
                    FuzzTargets.ExerciseFont(font);
                }
                catch (Exception error)
                {
                    escapes.Add($"byte {offset} = 0x{value:X2}, lookups: {error.GetType().Name}: {error.Message}");
                }
#pragma warning restore CA1031
            }
        }

        Assert.True(escapes.Count == 0, $"{escapes.Count} changes escaped. The first: {string.Join(" | ", escapes.Take(5))}");
    }

    internal static byte[] FontOf(string kind) => kind switch
    {
        "format 4" => Format4Font,
        "format 12" => Format12Font,
        "layout" => LayoutFont,
        "legacy kern" => LegacyKernFont,
        "cff name-keyed" => CffNameKeyedFont,
        "cff cid-keyed" => CffCidKeyedFont,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a damaged font's kind."),
    };

    // A font with these CFF outlines: a glyph of each advance, and the mappings given.
    private static byte[] CffFont(TestCffBuilder cff, ushort[] advances, params (int CodePoint, ushort Glyph)[] mappings)
    {
        var builder = new TestFontBuilder().ClearGlyphs();
        foreach (var advance in advances)
        {
            builder.EmptyGlyph(advance);
        }

        foreach (var (codePoint, glyph) in mappings)
        {
            builder.Map(codePoint, glyph);
        }

        return builder.CffOutlines(cff.Build().Data).Build();
    }

    private static int EndOfLastTable(byte[] file)
    {
        var count = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(4));
        var end = 0;
        for (var i = 0; i < count; i++)
        {
            var record = file.AsSpan(12 + (16 * i));
            end = Math.Max(end, (int)(BinaryPrimitives.ReadUInt32BigEndian(record[8..]) + BinaryPrimitives.ReadUInt32BigEndian(record[12..])));
        }

        return end;
    }
}
