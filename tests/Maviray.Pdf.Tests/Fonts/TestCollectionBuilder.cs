using System.Buffers.Binary;
using System.Text;

namespace Maviray.Pdf.Tests.Fonts;

/// <summary>
/// Builds a font collection (<c>ttcf</c>) from single fonts' files, as fontTools lays one out (P3.26 plan, ruling 9):
/// the header and the faces' offsets, then each face's table directory, then each table once, by tag and bytes, in
/// order of first use, from 4-byte boundaries. Every offset counts from the file's start.
/// </summary>
internal sealed class TestCollectionBuilder
{
    private const uint CollectionTag = 0x74746366; // 'ttcf'
    private const uint VersionTwo = 0x00020000;

    private readonly List<(byte[] Font, int Times)> _faces = [];
    private uint _version = 0x00010000;
    private uint? _faceCount;

    /// <summary>Adds a single font's file as a face, listed <paramref name="times"/> times, every entry pointing at
    /// its one directory.</summary>
    public TestCollectionBuilder Face(byte[] font, int times = 1)
    {
        _faces.Add((font, times));
        return this;
    }

    /// <summary>The header's version: 1.0 by default; 2.0 adds the three signature fields, as zeros.</summary>
    public TestCollectionBuilder Version(uint version)
    {
        _version = version;
        return this;
    }

    /// <summary>Writes <paramref name="count"/> as the header's face count, in place of the faces'.</summary>
    public TestCollectionBuilder FaceCount(uint count)
    {
        _faceCount = count;
        return this;
    }

    public byte[] Build()
    {
        var faces = _faces.Select(face => (face.Font, face.Times, Records: Records(face.Font))).ToList();
        var entries = faces.Sum(face => face.Times);
        var at = 12 + (4 * entries) + (_version == VersionTwo ? 12 : 0);
        var directories = new int[faces.Count];
        for (var i = 0; i < faces.Count; i++)
        {
            directories[i] = at;
            at += 12 + (16 * faces[i].Records.Count);
        }

        at = Align(at);
        var tables = new List<(string Tag, byte[] Data, int Offset)>();
        var offsets = faces.Select(face => face.Records.Select(record =>
        {
            var existing = tables.FindIndex(table => table.Tag == record.Tag && table.Data.AsSpan().SequenceEqual(record.Data));
            if (existing >= 0)
            {
                return tables[existing].Offset;
            }

            tables.Add((record.Tag, record.Data, at));
            var offset = at;
            at = Align(at + record.Data.Length);
            return offset;
        }).ToArray()).ToList();

        var file = new byte[at];
        var span = file.AsSpan();
        BinaryPrimitives.WriteUInt32BigEndian(span, CollectionTag);
        BinaryPrimitives.WriteUInt32BigEndian(span[4..], _version);
        BinaryPrimitives.WriteUInt32BigEndian(span[8..], _faceCount ?? (uint)entries);
        var entry = 12;
        for (var i = 0; i < faces.Count; i++)
        {
            for (var time = 0; time < faces[i].Times; time++)
            {
                BinaryPrimitives.WriteUInt32BigEndian(span[entry..], (uint)directories[i]);
                entry += 4;
            }
        }

        for (var i = 0; i < faces.Count; i++)
        {
            var (font, _, records) = faces[i];
            var directory = span[directories[i]..];
            font.AsSpan(0, 12).CopyTo(directory);
            for (var r = 0; r < records.Count; r++)
            {
                var record = directory[(12 + (16 * r))..];
                Encoding.Latin1.GetBytes(records[r].Tag, record);
                BinaryPrimitives.WriteUInt32BigEndian(record[4..], records[r].Checksum);
                BinaryPrimitives.WriteUInt32BigEndian(record[8..], (uint)offsets[i][r]);
                BinaryPrimitives.WriteUInt32BigEndian(record[12..], (uint)records[r].Data.Length);
            }
        }

        foreach (var (_, data, offset) in tables)
        {
            data.CopyTo(span[offset..]);
        }

        return file;
    }

    private static int Align(int offset) => (offset + 3) & ~3;

    // A single font's records, in its directory's order, each with its table's bytes.
    private static List<(string Tag, uint Checksum, byte[] Data)> Records(byte[] font)
    {
        var count = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
        var records = new List<(string Tag, uint Checksum, byte[] Data)>(count);
        for (var i = 0; i < count; i++)
        {
            var record = font.AsSpan(12 + (16 * i), 16);
            var offset = (int)BinaryPrimitives.ReadUInt32BigEndian(record[8..]);
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(record[12..]);
            records.Add((Encoding.Latin1.GetString(record[..4]), BinaryPrimitives.ReadUInt32BigEndian(record[4..]), font[offset..(offset + length)]));
        }

        return records;
    }
}
