using System.Buffers.Binary;

namespace Maviray.Pdf.Imaging;

/// <summary>A TIFF file's bytes, read as numbers in the byte order that its first two give.</summary>
/// <param name="file">The file, which starts with <c>II</c> or <c>MM</c>.</param>
internal readonly struct TiffBytes(byte[] file)
{
    /// <summary>Whether a number's first byte is its highest.</summary>
    public bool BigEndian { get; } = file[0] == 'M';

    public int Length => file.Length;

    public int UInt16(int at) => BigEndian
        ? BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(at))
        : BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(at));

    public uint UInt32(int at) => BigEndian
        ? BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(at))
        : BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at));

    /// <summary>A number of 1, 2 or 4 bytes.</summary>
    public long Number(int at, int size) => size switch { 1 => file[at], 2 => UInt16(at), _ => UInt32(at) };
}
