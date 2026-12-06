using System.Buffers.Binary;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fuzz;
using Maviray.Pdf.Tests.Fonts.Layout;

namespace Maviray.Pdf.Tests.Fonts;

/// <summary>
/// Fonts are untrusted input (spec F-02): whatever the bytes, loading, every lookup and building a subset either work
/// or throw <see cref="InvalidDataException"/> or <see cref="NotSupportedException"/>, a font that loads keeps its
/// mapping contract, and a subset that builds is a readable file. These tests damage two small built fonts, one per
/// <c>cmap</c> format, in every way one truncation or one changed byte can, which is cheap and deterministic; fuzzing
/// follows in P2. Two more carry the layout tables (P3.2 plan, Task 8): GDEF, GSUB and GPOS with plain and extended
/// lookups, and a legacy <c>kern</c> table of two subtables.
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

    public static TheoryData<string> Fonts => new() { "format 4", "format 12", "layout", "legacy kern" };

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
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a damaged font's kind."),
    };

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
