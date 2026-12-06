using System.Buffers.Binary;

namespace Maviray.Pdf.Tests.Fonts.Layout;

/// <summary>
/// Big-endian writers for the parts of OpenType's layout tables, so each test builds exactly the bytes it reads. Each
/// writer gives a part on its own; a part that points to others lays them out after itself, with offsets from its start.
/// </summary>
internal static class TestLayoutBytes
{
    /// <summary>A format-1 coverage that lists <paramref name="glyphs"/> in the order given.</summary>
    public static byte[] Coverage(params ushort[] glyphs) => Words([1, (ushort)glyphs.Length, .. glyphs]);

    /// <summary>A format-2 coverage of <paramref name="ranges"/>, each with the start index given.</summary>
    public static byte[] CoverageRanges(params (ushort Start, ushort End, ushort StartIndex)[] ranges) =>
        Words([2, (ushort)ranges.Length, .. ranges.SelectMany(r => new[] { r.Start, r.End, r.StartIndex })]);

    /// <summary>A format-1 class definition: <paramref name="classes"/> for the glyphs from <paramref name="startGlyph"/>.</summary>
    public static byte[] ClassDefinition(ushort startGlyph, params ushort[] classes) =>
        Words([1, startGlyph, (ushort)classes.Length, .. classes]);

    /// <summary>A format-2 class definition of <paramref name="ranges"/>.</summary>
    public static byte[] ClassRanges(params (ushort Start, ushort End, ushort Class)[] ranges) =>
        Words([2, (ushort)ranges.Length, .. ranges.SelectMany(r => new[] { r.Start, r.End, r.Class })]);

    /// <summary>An extension subtable (GSUB type 7, GPOS type 9) of <paramref name="type"/>, with the subtable after it.</summary>
    public static byte[] Extension(ushort type, byte[] subtable) => [.. Words(1, type, 0, 8), .. subtable];

    /// <summary>Each value as a big-endian uint16.</summary>
    public static byte[] Words(params ushort[] values)
    {
        var bytes = new byte[2 * values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(2 * i), values[i]);
        }

        return bytes;
    }
}
