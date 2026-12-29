using System.Buffers.Binary;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// The tables that the strips or tiles of a JPEG page share (spec TF-05). Their field, <c>JPEGTables</c>, holds them as a JPEG
/// file without a picture: a start, segments and an end.
/// </summary>
internal static class TiffJpegTables
{
    private const byte Quantizers = 0xDB;
    private const byte Codes = 0xC4;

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

        return place.Start + place.Length <= file.Length
            ? Read(file.AsSpan((int)place.Start, (int)place.Length))
            : throw TiffPages.Damaged("its JPEGTables runs past the end of the file");
    }

    private static byte[] Read(ReadOnlySpan<byte> list)
    {
        // Twelve at most, by kind and number, each in a segment of its own: 2,748 bytes. The tables are read again for each strip
        // or tile, and a long list would ask for much more work than its size, so the shorter is kept (P4.14 plan, ruling 7).
        var tables = new OrderedDictionary<(byte Marker, int Number), byte[]>();
        var segments = new MemoryStream();
        for (var at = 0; ;)
        {
            var marker = at + 2 <= list.Length && list[at] == 0xFF ? list[at + 1] : (byte)0;
            at += 2;
            switch (marker)
            {
                case 0xD8 when at == 2:
                    continue;
                case 0xD9 when at > 2:
                    return tables.Values.Sum(table => table.Length) < segments.Length
                        ? [.. tables.Values.SelectMany(table => table)]
                        : segments.ToArray();
                case 0xFF when at > 2:
                    // A fill byte before a marker.
                    at--;
                    continue;
                case Codes or 0xCC or Quantizers or 0xDD or (>= 0xE0 and <= 0xEF) or 0xFE when at > 2 && at + 2 <= list.Length:
                    var length = BinaryPrimitives.ReadUInt16BigEndian(list[at..]);
                    if (length < 2 || at + length > list.Length)
                    {
                        break;
                    }

                    // A restart interval doesn't outlast the list (T.81, B.2.4.4), and arithmetic coding isn't read.
                    if (marker is Codes or Quantizers)
                    {
                        if (!Add(tables, marker, list.Slice(at + 2, length - 2)))
                        {
                            break;
                        }

                        segments.Write(list.Slice(at - 2, 2 + length));
                    }

                    at += length;
                    continue;
            }

            throw TiffPages.Damaged("its JPEGTables hold no list of tables");
        }
    }

    // Takes the tables of a segment, each in place of an earlier one with its number, or says that they aren't tables. Each
    // starts with its number, up to 3, and 16 for quantizers of 16 bits or codes of AC values (T.81, B.2.4.1 and B.2.4.2).
    private static bool Add(OrderedDictionary<(byte Marker, int Number), byte[]> tables, byte marker, ReadOnlySpan<byte> list)
    {
        while (!list.IsEmpty)
        {
            var (kind, number) = (list[0] >> 4, list[0] & 15);
            var length = 1 + (marker == Codes ? 16 : InverseDct.BlockSize * (kind + 1));
            if (kind > 1 || number > 3 || list.Length < length)
            {
                return false;
            }

            if (marker == Codes)
            {
                var symbols = 0;
                foreach (var count in list[1..length])
                {
                    symbols += count;
                }

                length += symbols;
                if (symbols > 256 || list.Length < length)
                {
                    return false;
                }
            }

            var size = 2 + length;
            tables[(marker, marker == Codes ? list[0] : number)] = [0xFF, marker, (byte)(size >> 8), (byte)size, .. list[..length]];
            list = list[length..];
        }

        return true;
    }
}
