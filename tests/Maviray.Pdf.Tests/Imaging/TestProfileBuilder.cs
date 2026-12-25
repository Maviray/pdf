using System.Buffers.Binary;
using System.Text;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Builds a small colour profile with the header and tag table of ICC.1:2004-10, 7.2 and 7.3 (P4.2 plan, ruling 9): 164
/// bytes of version 2.1, class <c>mntr</c>, connection space <c>XYZ </c>, with one tag, <c>A2B0</c>, of 20 bytes at
/// 144, which hold its type, <c>mft2</c>, and zeros. IC-06 accepts that tag in every colour space, so the profile is kept
/// (P4.5 plan, ruling 6). Each setter changes one field, so a test damages exactly what it names.
/// </summary>
internal sealed class TestProfileBuilder
{
    private const int TagTableStart = 132;
    private const int EntryLength = 12;
    private const int DataLength = 20;

    private readonly string _space;
    private readonly List<(string Signature, uint Offset, uint Size)> _entries = [("A2B0", 144, 20)];
    private readonly List<(uint Offset, string Type)> _data = [(144, "mft2")];
    private int _natural = 164;
    private byte _version = 2;
    private string _class = "mntr";
    private string _connection = "XYZ ";
    private string _signature = "acsp";
    private uint? _size;
    private uint? _tagCount;
    private (string Signature, uint Offset, uint Size)? _firstTag;
    private int? _length;

    /// <param name="space">The colour space's signature, such as <c>GRAY</c>, <c>RGB </c> or <c>CMYK</c>.</param>
    public TestProfileBuilder(string space) => _space = space;

    /// <summary>Sets the major version, byte 8.</summary>
    public TestProfileBuilder Version(byte major)
    {
        _version = major;
        return this;
    }

    /// <summary>Sets the profile's class, bytes 12 to 15.</summary>
    public TestProfileBuilder Class(string signature)
    {
        _class = signature;
        return this;
    }

    /// <summary>Sets the connection space, bytes 20 to 23.</summary>
    public TestProfileBuilder Connection(string signature)
    {
        _connection = signature;
        return this;
    }

    /// <summary>Sets the file signature, bytes 36 to 39, which is <c>acsp</c> in a whole profile.</summary>
    public TestProfileBuilder Signature(string signature)
    {
        _signature = signature;
        return this;
    }

    /// <summary>Sets the size the header gives, bytes 0 to 3. Without it, the header gives the length.</summary>
    public TestProfileBuilder Size(uint size)
    {
        _size = size;
        return this;
    }

    /// <summary>
    /// Replaces the tag table with <paramref name="tags"/>, in their order: the entries from byte 132, then each tag's
    /// 20 bytes of data, its type and zeros, in the same order. The profile is 132 bytes and 32 for each tag.
    /// </summary>
    public TestProfileBuilder Tags(params (string Signature, string Type)[] tags)
    {
        _entries.Clear();
        _data.Clear();
        var start = TagTableStart + (EntryLength * tags.Length);
        for (var i = 0; i < tags.Length; i++)
        {
            var offset = (uint)(start + (DataLength * i));
            _entries.Add((tags[i].Signature, offset, DataLength));
            _data.Add((offset, tags[i].Type));
        }

        _natural = start + (DataLength * tags.Length);
        return this;
    }

    /// <summary>
    /// Gives <paramref name="signature"/>'s entry the offset and size of <paramref name="with"/>'s, so the two tags share
    /// one piece of data. The entry's own data stays, unused.
    /// </summary>
    public TestProfileBuilder ShareData(string signature, string with)
    {
        var index = IndexOf(signature, nameof(signature));
        var other = _entries[IndexOf(with, nameof(with))];
        _entries[index] = (signature, other.Offset, other.Size);
        return this;
    }

    /// <summary>Sets the tag count, bytes 128 to 131, whatever the table holds.</summary>
    public TestProfileBuilder TagCount(uint count)
    {
        _tagCount = count;
        return this;
    }

    /// <summary>Sets the first tag's entry in the tag table, bytes 132 to 143.</summary>
    public TestProfileBuilder Tag(string signature, uint offset, uint size)
    {
        _firstTag = (signature, offset, size);
        return this;
    }

    /// <summary>Sets the profile's length: shorter cuts it, longer pads it with zeros.</summary>
    public TestProfileBuilder Length(int length)
    {
        _length = length;
        return this;
    }

    /// <summary>The profile's bytes.</summary>
    public byte[] Build()
    {
        var length = _length ?? _natural;
        var bytes = new byte[Math.Max(length, Math.Max(_natural, TagTableStart + EntryLength))];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, _size ?? (uint)length);
        bytes[8] = _version;
        bytes[9] = 0x10;
        Put(bytes, 12, _class);
        Put(bytes, 16, _space);
        Put(bytes, 20, _connection);
        Put(bytes, 36, _signature);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(128), _tagCount ?? (uint)_entries.Count);
        for (var i = 0; i < _entries.Count; i++)
        {
            PutEntry(bytes, TagTableStart + (EntryLength * i), _entries[i]);
        }

        if (_firstTag is { } first)
        {
            PutEntry(bytes, TagTableStart, first);
        }

        foreach (var (offset, type) in _data)
        {
            Put(bytes, (int)offset, type);
        }

        return bytes[..length];
    }

    // Where signature's entry is in the table; a missing one is an ArgumentException that names parameter.
    private int IndexOf(string signature, string parameter)
    {
        var index = _entries.FindIndex(entry => entry.Signature == signature);
        return index >= 0 ? index : throw new ArgumentException($"The tag table has no '{signature}' entry.", parameter);
    }

    private static void PutEntry(byte[] bytes, int entry, (string Signature, uint Offset, uint Size) tag)
    {
        Put(bytes, entry, tag.Signature);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(entry + 4), tag.Offset);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(entry + 8), tag.Size);
    }

    private static void Put(byte[] bytes, int offset, string signature)
    {
        if (Encoding.Latin1.GetBytes(signature) is not { Length: 4 } field)
        {
            throw new ArgumentException($"A signature has four bytes, and '{signature}' doesn't.", nameof(signature));
        }

        field.CopyTo(bytes, offset);
    }
}
