using System.Buffers.Binary;

namespace Maviray.Pdf.Tests.Fonts.Layout;

/// <summary>
/// Builds a legacy <c>kern</c> table: Microsoft's version 0 header, or Apple's version 1, and its subtables in order.
/// Each subtable's length field is true, modulo 65,536, as a font compiler writes it.
/// </summary>
internal sealed class TestKernBuilder
{
    private readonly List<byte[]> _subtables = [];
    private uint _version;

    /// <summary>A format-0 subtable of <paramref name="pairs"/>, in the order given.</summary>
    public TestKernBuilder Subtable(ushort coverage, params (ushort Left, ushort Right, short Value)[] pairs)
    {
        var body = TestLayoutBytes.Words([(ushort)pairs.Length, 0, 0, 0, .. pairs.SelectMany(p => new[] { p.Left, p.Right, (ushort)p.Value })]);
        return RawSubtable(coverage, body);
    }

    /// <summary>A subtable of <paramref name="coverage"/>, whose format is its high byte, with <paramref name="body"/> as given.</summary>
    public TestKernBuilder RawSubtable(ushort coverage, byte[] body)
    {
        _subtables.Add([.. TestLayoutBytes.Words(0, (ushort)((6 + body.Length) % 65536), coverage), .. body]);
        return this;
    }

    /// <summary>
    /// The header's version: 0x00010000 writes Apple's header, a uint32 version and table count; any other value
    /// Microsoft's, a uint16 version and table count.
    /// </summary>
    public TestKernBuilder Version(uint headerVersion)
    {
        _version = headerVersion;
        return this;
    }

    public byte[] Build()
    {
        byte[] header;
        if (_version == 0x00010000)
        {
            header = new byte[8];
            BinaryPrimitives.WriteUInt32BigEndian(header, _version);
            BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)_subtables.Count);
        }
        else
        {
            header = TestLayoutBytes.Words((ushort)_version, (ushort)_subtables.Count);
        }

        return [.. header, .. _subtables.SelectMany(s => s)];
    }
}
