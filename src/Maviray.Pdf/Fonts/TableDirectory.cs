using System.Buffers.Binary;
using System.Text;

namespace Maviray.Pdf.Fonts;

/// <summary>
/// The table directory of a font: its sfnt version and where each table lies (spec F-02), at the start of a single
/// font's file or at a face's offset in a collection (spec FC-01). Web fonts are refused here, before any table is
/// read; a collection's face is cut out of it before its directory is read as a font's (P3.26 plan, rulings 3 and 4).
/// Table checksums aren't verified, because many fonts in use carry wrong ones.
/// </summary>
internal sealed class TableDirectory
{
    public const uint TrueTypeVersion = 0x00010000;
    public const uint AppleTrueTypeVersion = 0x74727565; // 'true'
    public const uint CffVersion = 0x4F54544F; // 'OTTO'
    public const uint WoffVersion = 0x774F4646; // 'wOFF'
    public const uint Woff2Version = 0x774F4632; // 'wOF2'

    /// <summary>The refusal of a web font, whose file is compressed.</summary>
    public const string WebFontRefusal = "The file is a web font (WOFF or WOFF2), which isn't supported. Use the font's .ttf file.";

    private readonly Dictionary<string, (int Offset, int Length, uint Checksum)> _tables;

    private TableDirectory(uint sfntVersion, Dictionary<string, (int Offset, int Length, uint Checksum)> tables, string[] tags)
    {
        SfntVersion = sfntVersion;
        _tables = tables;
        Tags = tags;
    }

    public uint SfntVersion { get; }

    /// <summary>The tags of the tables, in the order the directory lists them.</summary>
    public IReadOnlyList<string> Tags { get; }

    /// <summary>The message for a file shorter than a font's version.</summary>
    public static string TooShort(long length) => $"The file is too short to be a font: it has {length} bytes.";

    /// <summary>The message for a file whose version is no font's.</summary>
    public static string NotAFont(uint version) => $"The file isn't a TrueType or OpenType font: its version is 0x{version:X8}.";

    /// <summary>Whether <paramref name="version"/> is a single font's: TrueType, <c>true</c> or <c>OTTO</c>.</summary>
    public static bool IsFontVersion(uint version) => version is TrueTypeVersion or AppleTrueTypeVersion or CffVersion;

    /// <exception cref="NotSupportedException">The file is a web font.</exception>
    /// <exception cref="InvalidDataException">The file isn't a single font, or its directory is damaged.</exception>
    public static TableDirectory Read(ReadOnlySpan<byte> file)
    {
        if (file.Length < 4)
        {
            throw new InvalidDataException(TooShort(file.Length));
        }

        var version = BinaryPrimitives.ReadUInt32BigEndian(file);
        if (version is WoffVersion or Woff2Version)
        {
            throw new NotSupportedException(WebFontRefusal);
        }

        if (!IsFontVersion(version))
        {
            throw new InvalidDataException(NotAFont(version));
        }

        if (file.Length < 12)
        {
            throw new InvalidDataException($"The table directory is too short: it needs 12 bytes and the file has {file.Length}.");
        }

        var count = BinaryPrimitives.ReadUInt16BigEndian(file[4..]);
        var recordsEnd = 12 + (16 * count);
        if (recordsEnd > file.Length)
        {
            throw new InvalidDataException(
                $"The table directory lists {count} tables, which need {recordsEnd} bytes; the file has {file.Length}.");
        }

        return FromRecords(version, file[12..recordsEnd], count, file.Length);
    }

    /// <summary>
    /// The directory at <paramref name="offset"/> in <paramref name="file"/>, whose tables' offsets count from the
    /// file's start, as a collection's faces' do (spec FC-01). It is read and checked as <see cref="Read"/> reads a
    /// font's, except that its version must be a single font's.
    /// </summary>
    /// <exception cref="InvalidDataException">The directory is damaged.</exception>
    public static TableDirectory ReadFace(FontFileReader file, long offset)
    {
        if (offset + 12 > file.Length)
        {
            // A collection's header has checked that each face's directory fits, so only a single font gets here.
            throw new InvalidDataException($"The table directory is too short: it needs 12 bytes and the file has {file.Length - offset}.");
        }

        var header = file.Read(offset, 12);
        var version = BinaryPrimitives.ReadUInt32BigEndian(header);
        if (!IsFontVersion(version))
        {
            throw new InvalidDataException($"The table directory's version is 0x{version:X8}, which isn't a TrueType or OpenType font's.");
        }

        var count = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4));
        var recordsEnd = offset + 12 + (16 * count);
        if (recordsEnd > file.Length)
        {
            throw new InvalidDataException(
                $"The table directory lists {count} tables, which need {recordsEnd} bytes; the file has {file.Length}.");
        }

        return FromRecords(version, file.Read(offset + 12, 16 * count), count, file.Length);
    }

    public bool HasTable(string tag) => _tables.ContainsKey(tag);

    /// <summary>Where <paramref name="tag"/> lies in the file, which the directory lists.</summary>
    public (int Offset, int Length) RangeOf(string tag)
    {
        var (offset, length, _) = _tables[tag];
        return (offset, length);
    }

    /// <summary>The checksum the directory records for <paramref name="tag"/>, which it lists.</summary>
    public uint ChecksumOf(string tag) => _tables[tag].Checksum;

    /// <summary>The bytes of <paramref name="tag"/> within <paramref name="file"/>, or an empty span when it's absent.</summary>
    public ReadOnlySpan<byte> GetTable(ReadOnlySpan<byte> file, string tag) =>
        _tables.TryGetValue(tag, out var table) ? file.Slice(table.Offset, table.Length) : default;

    /// <summary>
    /// The bytes of <paramref name="tag"/> within <paramref name="file"/> as memory, which a reader may keep, or empty
    /// memory when it's absent. It isn't an overload of <see cref="GetTable"/>, because a <c>byte[]</c> converts to both a
    /// span and a memory, and every existing call would become ambiguous.
    /// </summary>
    public ReadOnlyMemory<byte> GetTableMemory(ReadOnlyMemory<byte> file, string tag) =>
        _tables.TryGetValue(tag, out var table) ? file.Slice(table.Offset, table.Length) : default;

    private static TableDirectory FromRecords(uint version, ReadOnlySpan<byte> records, int count, long fileLength)
    {
        var tables = new Dictionary<string, (int Offset, int Length, uint Checksum)>(count, StringComparer.Ordinal);
        var tags = new string[count];
        for (var i = 0; i < count; i++)
        {
            var record = records.Slice(16 * i, 16);
            var tag = Encoding.Latin1.GetString(record[..4]);
            var checksum = BinaryPrimitives.ReadUInt32BigEndian(record[4..]);
            var offset = BinaryPrimitives.ReadUInt32BigEndian(record[8..]);
            var length = BinaryPrimitives.ReadUInt32BigEndian(record[12..]);
            if ((ulong)offset + length > (ulong)fileLength)
            {
                throw new InvalidDataException(
                    $"The '{tag}' table lies outside the file: it runs from {offset} to {(ulong)offset + length}, and the file has {fileLength} bytes.");
            }

            if (!tables.TryAdd(tag, ((int)offset, (int)length, checksum)))
            {
                throw new InvalidDataException($"The table directory lists the '{tag}' table twice.");
            }

            tags[i] = tag;
        }

        return new TableDirectory(version, tables, tags);
    }
}
