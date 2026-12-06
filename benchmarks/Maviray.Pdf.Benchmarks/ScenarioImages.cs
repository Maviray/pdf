using System.Buffers.Binary;
using System.IO.Compression;

namespace Maviray.Pdf.Benchmarks;

/// <summary>
/// The catalogue's 20 distinct images, each 1200 × 900 pixels (P3.1 plan, ruling 5): the ten committed JPEGs, then ten
/// RGB PNGs made here from the same kind of smooth pattern.
/// </summary>
public static class ScenarioImages
{
    /// <summary>Each image's width in pixels.</summary>
    public const int Width = 1200;

    /// <summary>Each image's height in pixels.</summary>
    public const int Height = 900;

    private static readonly Lazy<IReadOnlyList<byte[]>> Images = new(Load);

    /// <summary>The 20 images, as file bytes: the JPEGs 1 to 10, then the PNGs 1 to 10. Made once for the process.</summary>
    public static IReadOnlyList<byte[]> All => Images.Value;

    /// <summary>The path of JPEG <paramref name="n"/>, from 1 to 10, in the build output.</summary>
    public static string JpegPath(int n) => Path.Combine(AppContext.BaseDirectory, "Images", $"catalogue-{n:00}.jpg");

    /// <summary>PNG <paramref name="n"/>, from 1 to 10: 8-bit RGB, not interlaced, every row unfiltered.</summary>
    public static byte[] Png(int n)
    {
        var raw = new byte[Height * ((Width * 3) + 1)];
        var at = 0;
        for (var y = 0; y < Height; y++)
        {
            raw[at++] = 0;
            for (var x = 0; x < Width; x++)
            {
                raw[at++] = (byte)(127 + (127 * Math.Sin((x + (n * 40)) / 90.0)));
                raw[at++] = (byte)(127 + (127 * Math.Cos((y + (n * 30)) / 70.0)));
                raw[at++] = (byte)(127 + (127 * Math.Sin((x + y + (n * 50)) / 130.0)));
            }
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(raw);
        }

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), Height);
        header[8] = 8;
        header[9] = 2;

        using var png = new MemoryStream();
        png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(png, "IHDR", header);
        Chunk(png, "IDAT", compressed.ToArray());
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    private static IReadOnlyList<byte[]> Load()
    {
        var images = new List<byte[]>(20);
        for (var n = 1; n <= 10; n++)
        {
            images.Add(File.ReadAllBytes(JpegPath(n)));
        }

        for (var n = 1; n <= 10; n++)
        {
            images.Add(Png(n));
        }

        return images;
    }

    private static void Chunk(Stream png, string type, byte[] data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        png.Write(number);
        var typed = new byte[4 + data.Length];
        for (var i = 0; i < 4; i++)
        {
            typed[i] = (byte)type[i];
        }

        data.CopyTo(typed, 4);
        png.Write(typed);
        BinaryPrimitives.WriteUInt32BigEndian(number, Crc32(typed));
        png.Write(number);
    }

    // The CRC-32 of PNG's chunks (ISO 3309), bit by bit: it runs once for each image.
    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            }
        }

        return crc ^ 0xFFFFFFFFu;
    }
}
