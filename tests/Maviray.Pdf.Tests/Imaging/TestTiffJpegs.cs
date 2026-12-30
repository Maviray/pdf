using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// TIFF pages whose strips or tiles are JPEGs (P4.14 plan, Task 3): the fields that go with them, JPEGs that hold given
/// samples, and their tables, which a page can have apart from them.
/// </summary>
internal static class TestTiffJpegs
{
    /// <summary>The tag of <c>JPEGTables</c>.</summary>
    public const int JpegTables = 347;

    private const byte StartOfScan = 0xDA;

    /// <summary>A page of JPEG data, whose strips or tiles <see cref="TestTiffBuilder.Segments"/> gives.</summary>
    public static TestTiffBuilder Page(int width, int height, int photometric, int channels, bool bigEndian = false) =>
        new TestTiffBuilder(bigEndian).Page(width, height, 8, photometric).Compression(7).Field(277, 3, channels)
            .Field(258, 3, [.. Enumerable.Repeat(8L, channels)]);

    /// <summary>A picture in strips, or in tiles where <paramref name="partWidth"/> isn't its own width, each a JPEG with its
    /// tables in it. The components of YCbCr come from red, green and blue, and any other's hold the channels as they are.</summary>
    /// <param name="width">The page's width in pixels.</param>
    /// <param name="height">The page's height in pixels.</param>
    /// <param name="photometric">Its photometric interpretation.</param>
    /// <param name="channels">Its channels.</param>
    /// <param name="partWidth">The width of a strip or tile.</param>
    /// <param name="partHeight">The height of a strip or tile. The last strip is as high as the others.</param>
    /// <param name="sample">The sample of a pixel's channel. It is also asked for those of a tile beyond the page's edges.</param>
    /// <param name="lumaFactors">The sampling factors of YCbCr's luma.</param>
    public static TestTiffBuilder InParts(
        int width, int height, int photometric, int channels, int partWidth, int partHeight, Func<int, int, int, int> sample,
        (int Across, int Down) lumaFactors = default)
    {
        var segments = new List<byte[]>();
        for (var top = 0; top < height; top += partHeight)
        {
            for (var left = 0; left < width; left += partWidth)
            {
                var (x0, y0) = (left, top);
                segments.Add(photometric == 6
                    ? JpegEncoder.Encode(
                        [
                            .. Enumerable.Range(0, partWidth * partHeight * 3)
                                .Select(i => (byte)sample(x0 + (i / 3 % partWidth), y0 + (i / 3 / partWidth), i % 3)),
                        ],
                        partWidth, partHeight, 3, lumaFactors, 95)
                    : Holding(
                        partWidth, partHeight,
                        (x, y, channel) => sample(x0 + Math.Min(x, partWidth - 1), y0 + Math.Min(y, partHeight - 1), channel),
                        [.. Enumerable.Range(1, channels).Select(id => (byte)id)]).Build());
            }
        }

        var page = Page(width, height, photometric, channels).Segments([.. segments]);
        return partWidth == width ? page.Strips(partHeight) : page.Tiles(partWidth, partHeight);
    }

    /// <summary>A JPEG whose components, with these <paramref name="ids"/>, hold a picture's channels as they are.</summary>
    /// <param name="width">Its width in pixels.</param>
    /// <param name="height">Its height in pixels.</param>
    /// <param name="sample">The sample of a pixel's channel. It is also asked for those beyond the edges, up to whole
    /// blocks.</param>
    /// <param name="ids">The components' ids.</param>
    public static TestJpegEncoder Holding(int width, int height, Func<int, int, int, int> sample, params byte[] ids)
    {
        var encoder = new TestJpegEncoder(width, height, [.. ids.Select(id => (id, 1, 1))]);
        var samples = new short[64];
        for (var channel = 0; channel < ids.Length; channel++)
        {
            var quantizers = Enumerable.Repeat(encoder.QuantizerOf(channel), 64).ToArray();
            for (var block = 0; block < encoder.BlockCount(channel); block++)
            {
                var (down, across) = Math.DivRem(block, encoder.BlocksWide(channel));
                for (var i = 0; i < 64; i++)
                {
                    samples[i] = (short)(sample((8 * across) + (i % 8), (8 * down) + (i / 8), channel) - 128);
                }

                ForwardDct.Transform(samples, quantizers, encoder.Block(channel, block));
            }
        }

        return encoder;
    }

    /// <summary>What <c>JPEGTables</c> holds for <paramref name="jpeg"/>: its tables, between a start and an end of their
    /// own.</summary>
    public static byte[] Tables(byte[] jpeg) =>
        [0xFF, 0xD8, .. Header(jpeg).Where(segment => IsTable(segment[1])).SelectMany(segment => segment), 0xFF, 0xD9];

    /// <summary><paramref name="jpeg"/> without its tables, as a strip is whose page has them.</summary>
    public static byte[] WithoutTables(byte[] jpeg)
    {
        var header = Header(jpeg);
        return
        [
            0xFF, 0xD8, .. header.Where(segment => !IsTable(segment[1])).SelectMany(segment => segment),
            .. jpeg[(2 + header.Sum(segment => segment.Length))..],
        ];
    }

    /// <summary>Puts a strip's or tile's rows into the page's, as far as they are part of it.</summary>
    public static void Place(byte[] rows, int rowWidth, byte[] page, int pageWidth, int left, int top, int channels)
    {
        var count = Math.Min(rowWidth, pageWidth - left) * channels;
        var pageHeight = page.Length / (pageWidth * channels);
        for (var y = 0; y < rows.Length / (rowWidth * channels) && top + y < pageHeight; y++)
        {
            rows.AsSpan(y * rowWidth * channels, count).CopyTo(page.AsSpan((((top + y) * pageWidth) + left) * channels));
        }
    }

    private static bool IsTable(byte marker) => marker is 0xC4 or 0xDB;

    // The segments before the scan's, each with its marker.
    private static List<byte[]> Header(byte[] jpeg)
    {
        var segments = new List<byte[]>();
        for (var at = 2; jpeg[at + 1] != StartOfScan; at += segments[^1].Length)
        {
            segments.Add(jpeg[at..(at + 2 + ((jpeg[at + 2] << 8) | jpeg[at + 3]))]);
        }

        return segments;
    }
}
