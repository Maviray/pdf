using System.Buffers.Binary;
using System.Text;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>Builds a WebP file's chunks (P4.11 plan, Task 1), by RFC 9649, section 2.</summary>
internal static class TestWebP
{
    /// <summary><c>VP8X</c>'s animation flag, with which the image is in the first <c>ANMF</c>.</summary>
    public const byte Animation = 0x02;

    /// <summary><c>VP8X</c>'s flag for transparency.</summary>
    public const byte Alpha = 0x10;

    /// <summary>A file of <paramref name="chunks"/>, which its <c>RIFF</c> chunk counts whole.</summary>
    public static byte[] File(params byte[][] chunks)
    {
        byte[] contents = [.. "WEBP"u8, .. chunks.SelectMany(chunk => chunk)];
        return [.. "RIFF"u8, .. Number(contents.Length), .. contents];
    }

    /// <summary>A chunk, with a byte of padding after an odd number of them.</summary>
    public static byte[] Chunk(string id, params byte[] data) =>
        [.. Encoding.ASCII.GetBytes(id), .. Number(data.Length), .. data, .. new byte[data.Length & 1]];

    /// <summary>A <c>VP8X</c> chunk: its flags, and the canvas's size.</summary>
    public static byte[] Extended(int width, int height, byte flags = 0) =>
        Chunk("VP8X", [flags, 0, 0, 0, .. Number(width - 1)[..3], .. Number(height - 1)[..3]]);

    /// <summary>
    /// An <c>ANMF</c> chunk: a frame of the size stated, at a place whose two numbers are even, shown for 100 ms, and its
    /// chunks.
    /// </summary>
    public static byte[] Frame(int x, int y, int width, int height, params byte[][] chunks) => Chunk(
        "ANMF",
        [
            .. Number(x / 2)[..3], .. Number(y / 2)[..3], .. Number(width - 1)[..3], .. Number(height - 1)[..3], 100, 0, 0, 0,
            .. chunks.SelectMany(chunk => chunk),
        ]);

    /// <summary>The five bytes that lossless data starts with: 0x2F, the image's size, its alpha bit and its version.</summary>
    public static byte[] Header(int width, int height, bool alpha = false, int version = 0) =>
        [0x2F, .. Number((width - 1) | ((height - 1) << 14) | (alpha ? 1 << 28 : 0) | (version << 29))];

    /// <summary>
    /// The ten bytes that lossy data starts with (RFC 6386, section 9.1): a key frame's tag, with the length of its first
    /// partition, 0x9D 0x01 0x2A, and the image's size.
    /// </summary>
    public static byte[] LossyHeader(int width, int height, int version = 0, int firstPartition = 0, bool shown = true) =>
    [
        .. Number((version << 1) | (shown ? 0x10 : 0) | (firstPartition << 5))[..3], 0x9D, 0x01, 0x2A,
        .. Number(width)[..2], .. Number(height)[..2],
    ];

    private static byte[] Number(int value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        return bytes;
    }
}
