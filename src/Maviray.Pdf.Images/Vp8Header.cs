using System.Buffers.Binary;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// What a WebP's lossy data says before its compressed parts (RFC 6386, section 9.1): the image's size, and the length of the
/// first partition, which follows. The two bits beside each side ask the player to scale the image, and don't count (WP-03).
/// </summary>
internal readonly record struct Vp8Header(int Width, int Height, int FirstPartition)
{
    /// <summary>The header's length in bytes.</summary>
    public const int Length = 10;

    private const int LastVersion = 3;

    private static ReadOnlySpan<byte> StartCode => [0x9D, 0x01, 0x2A];

    /// <summary>Reads the header that <paramref name="data"/>, the whole of the lossy data, starts with.</summary>
    /// <exception cref="NotSupportedException">The data is of a version over 3.</exception>
    /// <exception cref="InvalidDataException">The data doesn't start with a key frame's header, or is shorter than the header
    /// and the first partition.</exception>
    public static Vp8Header Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < Length)
        {
            throw WebPFile.EndsEarly();
        }

        // From the lowest bit: 0 for a key frame, 3 bits of the version, 1 where the image is shown, and the partition's length.
        var tag = data[0] | (data[1] << 8) | (data[2] << 16);
        if ((tag & 1) != 0)
        {
            throw WebPFile.Damaged("its image isn't a key frame");
        }

        var version = (tag >> 1) & 7;
        if (version > LastVersion)
        {
            throw new NotSupportedException($"The WebP has version {version} of the lossy format, which the library doesn't read.");
        }

        if ((tag & 0x10) == 0)
        {
            throw WebPFile.Damaged("its image is marked as not shown");
        }

        var code = data.Slice(3, StartCode.Length);
        if (!code.SequenceEqual(StartCode))
        {
            throw WebPFile.Damaged($"its image data has the start code {code[0]:X2} {code[1]:X2} {code[2]:X2}, not 9D 01 2A");
        }

        var width = BinaryPrimitives.ReadUInt16LittleEndian(data[6..]) & 0x3FFF;
        var height = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]) & 0x3FFF;
        if (width == 0 || height == 0)
        {
            throw WebPFile.Damaged($"its image is {width} by {height} pixels");
        }

        var firstPartition = tag >> 5;
        return firstPartition <= data.Length - Length
            ? new Vp8Header(width, height, firstPartition)
            : throw WebPFile.EndsEarly();
    }
}
