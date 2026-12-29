using System.Buffers.Binary;
using System.Globalization;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// The tables that the strips or tiles of a JPEG page share (spec TF-05). Their field, <c>JPEGTables</c>, holds them as a JPEG
/// file without a picture: a start, segments and an end.
/// </summary>
internal static class TiffJpegTables
{
    // Twelve tables are all that a JPEG can have, and take under 2,800 bytes. They are read again for each strip or tile, so that
    // a longer list would let a small file ask for much work (P4.14 plan, ruling 7).
    private const int Most = 8_192;

    /// <summary>The segments of the page's tables, one after another, without anything else that the field holds. Empty where
    /// the page has none.</summary>
    /// <param name="file">The file.</param>
    /// <param name="directory">The page's directory in it.</param>
    /// <exception cref="InvalidDataException">The field is damaged.</exception>
    public static ReadOnlyMemory<byte> Read(byte[] file, TiffDirectory directory)
    {
        if (directory.Bytes(TiffTag.JpegTables) is not { } place)
        {
            return default;
        }

        if (place.Start + place.Length > file.Length)
        {
            throw TiffPages.Damaged("its JPEGTables runs past the end of the file");
        }

        var tables = Read(file.AsSpan((int)place.Start, (int)place.Length));
        return tables.Length <= Most
            ? tables
            : throw TiffPages.Damaged(string.Create(
                CultureInfo.InvariantCulture, $"its JPEGTables hold {tables.Length:N0} bytes of tables, more than a JPEG has"));
    }

    private static byte[] Read(ReadOnlySpan<byte> list)
    {
        var tables = new MemoryStream();
        for (var at = 0; ;)
        {
            var marker = at + 2 <= list.Length && list[at] == 0xFF ? list[at + 1] : (byte)0;
            at += 2;
            switch (marker)
            {
                case 0xD8 when at == 2:
                    continue;
                case 0xD9 when at > 2:
                    return tables.ToArray();
                case 0xFF when at > 2:
                    // A fill byte before a marker.
                    at--;
                    continue;
                case 0xC4 or 0xCC or 0xDB or 0xDD or (>= 0xE0 and <= 0xEF) or 0xFE when at > 2 && at + 2 <= list.Length:
                    var length = BinaryPrimitives.ReadUInt16BigEndian(list[at..]);
                    if (length < 2 || at + length > list.Length)
                    {
                        break;
                    }

                    // A restart interval doesn't outlast the list (T.81, B.2.4.4), and arithmetic coding isn't read.
                    if (marker is 0xC4 or 0xDB)
                    {
                        tables.Write(list.Slice(at - 2, 2 + length));
                    }

                    at += length;
                    continue;
            }

            throw TiffPages.Damaged("its JPEGTables hold no list of tables");
        }
    }
}
