using System.Buffers.Binary;
using System.Text;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Builds a small colour profile with the header and tag table of ICC.1:2004-10, 7.2 and 7.3 (P4.2 plan, ruling 9): 164
/// bytes of version 2.1, class <c>mntr</c>, connection space <c>XYZ </c>, with one tag, <c>wtpt</c>, of 20 bytes at
/// 144. Each setter changes one field, so a test damages exactly what it names.
/// </summary>
internal sealed class TestProfileBuilder
{
    private readonly string _space;
    private byte _version = 2;
    private string _class = "mntr";
    private string _connection = "XYZ ";
    private string _signature = "acsp";
    private uint? _size;
    private uint _tagCount = 1;
    private string _tag = "wtpt";
    private uint _tagOffset = 144;
    private uint _tagSize = 20;
    private int _length = 164;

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

    /// <summary>Sets the tag count, bytes 128 to 131.</summary>
    public TestProfileBuilder TagCount(uint count)
    {
        _tagCount = count;
        return this;
    }

    /// <summary>Sets the first tag's entry in the tag table, bytes 132 to 143.</summary>
    public TestProfileBuilder Tag(string signature, uint offset, uint size)
    {
        _tag = signature;
        _tagOffset = offset;
        _tagSize = size;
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
        var bytes = new byte[Math.Max(_length, 164)];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, _size ?? (uint)_length);
        bytes[8] = _version;
        bytes[9] = 0x10;
        Put(bytes, 12, _class);
        Put(bytes, 16, _space);
        Put(bytes, 20, _connection);
        Put(bytes, 36, _signature);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(128), _tagCount);
        Put(bytes, 132, _tag);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(136), _tagOffset);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(140), _tagSize);
        Put(bytes, 144, "XYZ ");
        return bytes[.._length];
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
