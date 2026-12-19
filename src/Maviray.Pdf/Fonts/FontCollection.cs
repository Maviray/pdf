using System.Buffers.Binary;
using System.Text;

namespace Maviray.Pdf.Fonts;

/// <summary>
/// A font file's faces (spec FC-01): a single font is its own face 0, and a TrueType or OpenType collection
/// (<c>ttcf</c>, versions 1.0 and 2.0) lists its faces' table directories, whose tables' offsets count from the file's
/// start. A face loads from a font file of its own, cut out of the collection, so it is read, matched, laid out and
/// embedded as that file would be, and keeps only its own tables (P3.26 plan, rulings 3 to 5).
/// </summary>
internal static class FontCollection
{
    private const uint CollectionTag = 0x74746366; // 'ttcf'

    /// <summary>
    /// Where each face's table directory starts: 0 for a single font, and the collection's offsets for a collection,
    /// each with room for a directory's header.
    /// </summary>
    /// <exception cref="NotSupportedException">The file is a web font.</exception>
    /// <exception cref="InvalidDataException">The file isn't a font, the collection's header is damaged, or its faces
    /// cost more than the reader's allowance.</exception>
    public static IReadOnlyList<long> FaceOffsets(FontFileReader file)
    {
        if (file.Length < 4)
        {
            throw new InvalidDataException(TableDirectory.TooShort(file.Length));
        }

        var version = BinaryPrimitives.ReadUInt32BigEndian(file.Read(0, 4));
        if (version is TableDirectory.WoffVersion or TableDirectory.Woff2Version)
        {
            throw new NotSupportedException(TableDirectory.WebFontRefusal);
        }

        if (TableDirectory.IsFontVersion(version))
        {
            return [0];
        }

        if (version != CollectionTag)
        {
            throw new InvalidDataException(TableDirectory.NotAFont(version));
        }

        if (file.Length < 12)
        {
            throw new InvalidDataException($"The collection's header is too short: it needs 12 bytes and the file has {file.Length}.");
        }

        var header = file.Read(0, 12);
        var collectionVersion = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(4));
        if (collectionVersion is not (0x00010000 or 0x00020000))
        {
            throw new InvalidDataException(
                $"The collection's version is 0x{collectionVersion:X8}; collections have versions 1.0 and 2.0.");
        }

        var count = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(8));
        if (count == 0)
        {
            throw new InvalidDataException("The collection has no faces.");
        }

        var offsetsEnd = 12 + (4L * count);
        if (offsetsEnd > file.Length)
        {
            throw new InvalidDataException(
                $"The collection lists {count} faces, whose offsets need {offsetsEnd} bytes; the file has {file.Length}.");
        }

        // Each face costs a listing before its offset is read; loading's reader has no allowance to run out of.
        file.Spend(count * (long)FontFileReader.FaceCost);
        var entries = file.Read(12, (int)(4 * count));
        var offsets = new long[count];
        for (var i = 0; i < offsets.Length; i++)
        {
            offsets[i] = BinaryPrimitives.ReadUInt32BigEndian(entries.AsSpan(4 * i));
            if (offsets[i] + 12 > file.Length)
            {
                throw new InvalidDataException($"Face {i}'s table directory starts at {offsets[i]}, and the file has {file.Length} bytes.");
            }
        }

        return offsets;
    }

    /// <summary>Whether the file, which is at least four bytes long, is a collection.</summary>
    public static bool IsCollection(ReadOnlySpan<byte> file) => BinaryPrimitives.ReadUInt32BigEndian(file) == CollectionTag;

    /// <summary>
    /// The directory of face <paramref name="faceIndex"/> of a collection, at <paramref name="offset"/>: read as a font's,
    /// and with tables that add up to no more than the file, since its own file copies each (P3.26 plan, ruling 4). Every
    /// message starts with the face.
    /// </summary>
    /// <exception cref="InvalidDataException">The directory is damaged.</exception>
    public static TableDirectory FaceDirectory(FontFileReader file, int faceIndex, long offset)
    {
        try
        {
            var directory = TableDirectory.ReadFace(file, offset);
            var sum = directory.Tags.Sum(tag => (long)directory.RangeOf(tag).Length);
            if (sum > file.Length)
            {
                throw new InvalidDataException($"Its tables add up to {sum} bytes, more than the file's {file.Length}.");
            }

            return directory;
        }
        catch (InvalidDataException error) when (!file.Exhausted)
        {
            throw InFace(faceIndex, error);
        }
    }

    /// <summary>Damage in face <paramref name="faceIndex"/> of a collection, with the face in front of its message.</summary>
    public static InvalidDataException InFace(int faceIndex, InvalidDataException error) =>
        new($"Face {faceIndex}: {error.Message}", error);

    /// <summary>
    /// The file of face <paramref name="faceIndex"/>: <paramref name="file"/> itself for a single font, untouched, and
    /// for a collection a font file of the face's own: its directory, in the collection's order and with its checksums,
    /// then each table's bytes, unchanged, from 4-byte boundaries.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The file has no face <paramref name="faceIndex"/>.</exception>
    /// <exception cref="NotSupportedException">The file is a web font.</exception>
    /// <exception cref="InvalidDataException">The file isn't a font, or its header or the face's directory is
    /// damaged.</exception>
    public static byte[] FaceFile(byte[] file, int faceIndex)
    {
        var reader = new FontFileReader(new MemoryStream(file, writable: false));
        var offsets = FaceOffsets(reader);
        CheckIndex(faceIndex, offsets.Count);
        if (!IsCollection(file))
        {
            return file;
        }

        var directory = FaceDirectory(reader, faceIndex, offsets[faceIndex]);
        var count = directory.Tags.Count;
        var length = 12L + (16L * count) + directory.Tags.Sum(tag => (long)Padded(directory.RangeOf(tag).Length));
        if (length > Array.MaxLength)
        {
            throw new InvalidDataException($"Face {faceIndex}: Its file would have {length} bytes, more than one array holds.");
        }

        var face = new byte[length];
        var span = face.AsSpan();
        var power = count == 0 ? 0 : 1 << (31 - int.LeadingZeroCount(count));
        BinaryPrimitives.WriteUInt32BigEndian(span, directory.SfntVersion);
        BinaryPrimitives.WriteUInt16BigEndian(span[4..], (ushort)count);
        BinaryPrimitives.WriteUInt16BigEndian(span[6..], (ushort)(16 * power));
        BinaryPrimitives.WriteUInt16BigEndian(span[8..], (ushort)(power == 0 ? 0 : int.Log2(power)));
        BinaryPrimitives.WriteUInt16BigEndian(span[10..], (ushort)((16 * count) - (16 * power)));
        var at = 12 + (16 * count);
        for (var i = 0; i < count; i++)
        {
            var tag = directory.Tags[i];
            var (offset, tableLength) = directory.RangeOf(tag);
            var record = span[(12 + (16 * i))..];
            Encoding.Latin1.GetBytes(tag, record);
            BinaryPrimitives.WriteUInt32BigEndian(record[4..], directory.ChecksumOf(tag));
            BinaryPrimitives.WriteUInt32BigEndian(record[8..], (uint)at);
            BinaryPrimitives.WriteUInt32BigEndian(record[12..], (uint)tableLength);
            file.AsSpan(offset, tableLength).CopyTo(span[at..]);
            at += Padded(tableLength);
        }

        return face;
    }

    /// <summary>Refuses a negative face index, which no file has, before the file is read (the review's minor 4 of
    /// P3.26). Its message can't give the face count, which only the file holds.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="faceIndex"/> is negative.</exception>
    public static void CheckIndex(int faceIndex)
    {
        if (faceIndex < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(faceIndex), faceIndex, "A file's faces are counted from 0, so the face index can't be negative.");
        }
    }

    /// <exception cref="ArgumentOutOfRangeException">The file has no face <paramref name="faceIndex"/>.</exception>
    public static void CheckIndex(int faceIndex, int count)
    {
        if (faceIndex < 0 || faceIndex >= count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(faceIndex),
                faceIndex,
                count == 1
                    ? "The file has 1 face, so the face index must be 0."
                    : $"The file has {count} faces, so the face index must be from 0 to {count - 1}.");
        }
    }

    private static int Padded(int length) => (length + 3) & ~3;
}
