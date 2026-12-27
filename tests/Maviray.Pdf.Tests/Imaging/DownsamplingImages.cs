using System.Text;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The downsampling sampler's images (P4.9 plan, ruling 1): one landscape in every kind of file, of 480 by 360 pixels, or
/// of 960 by 720 as a palette and at 1 bit, and a PNG of two flat colours. The landscape's PNGs are made from the pixels of
/// its 4:4:4 JPEG, as the library's decoder reads them. That only makes the files: what they are compared with is read from
/// each file by Pillow.
/// </summary>
internal static class DownsamplingImages
{
    public const int Width = 480;
    public const int Height = 360;

    private static readonly Lazy<byte[]> Landscape =
        new(() => JpegDecoderTests.Rows(JpegDecoderTests.Decoded(TestImages.Bytes("landscape-444.jpg"))));

    public static byte[] Jpeg(string kind) => TestImages.Bytes($"landscape-{kind}.jpg");

    // The 4:4:4 file, its frame marker saying extended sequential instead of baseline.
    public static byte[] ExtendedJpeg()
    {
        var file = Jpeg("444");
        var frame = file.AsSpan().IndexOf((ReadOnlySpan<byte>)[0xFF, 0xC0]);
        file[frame + 1] = 0xC1;
        return file;
    }

    // The 4:2:0 file with a comment: another file, so another image, with the same picture.
    public static byte[] Copy(string name)
    {
        var file = Jpeg("420");
        return [.. file[..2], 0xFF, 0xFE, 0, (byte)(name.Length + 2), .. Encoding.ASCII.GetBytes(name), .. file[2..]];
    }

    public static byte[] RgbPng() => Builder(2, 8, (x, y) => Colour(x, y)).Build();

    // The picture in an ellipse with a half-transparent ring, and black outside, which mustn't darken the edge.
    public static byte[] AlphaPng() => Builder(6, 8, (x, y) => Alpha(x, y) switch
    {
        0 => [0, 0, 0, 0],
        var alpha => [.. Colour(x, y), alpha],
    }).Build();

    public static byte[] DeepGreyPng() => Builder(0, 16, (x, y) => [Luma(x, y)]).Build();

    // The same ellipse at twice the size each way, its colours' errors diffused, so its indices are hard to compress: in
    // flat colours at the picture's own size it would be smaller as it is, and kept.
    public static byte[] PalettePng()
    {
        var palette = new List<(byte R, byte G, byte B)> { (0, 0, 0), (255, 255, 255) };
        for (var i = 0; i < 216; i++)
        {
            palette.Add(((byte)(i / 36 * 51), (byte)(i / 6 % 6 * 51), (byte)(i % 6 * 51)));
        }

        int[][] levels =
            [.. Enumerable.Range(0, 3).Select(channel => Diffused((x, y) => Colour(x, y)[channel], 5))];
        return new TestPngBuilder(2 * Width, 2 * Height, 3, 8).Palette([.. palette]).Transparency(0, 160).Pixels(
            [.. Enumerable.Range(0, 4 * Width * Height).Select(i => Alpha(i % (2 * Width) / 2, i / (2 * Width) / 2) switch
            {
                0 => (ushort)0,
                255 => (ushort)(2 + (36 * levels[0][i]) + (6 * levels[1][i]) + levels[2][i]),
                _ => (ushort)1,
            })]).Build();
    }

    public static byte[] BlackAndWhitePng() => new TestPngBuilder(2 * Width, 2 * Height, 0, 1)
        .Pixels([.. Diffused((x, y) => Luma(x, y) / 257, 1).Select(level => (ushort)level)]).Build();

    // Diagonal stripes of two colours, which are smaller as they are.
    public static byte[] FlatPng() => new TestPngBuilder(240, 160, 3, 1).Palette((15, 118, 110), (204, 251, 241))
        .Pixels([.. Enumerable.Range(0, 240 * 160).Select(i => (ushort)(((i % 240) + (i / 240)) / 24 % 2))]).Build();

    // Floyd and Steinberg's error diffusion, in 16ths, of the picture at twice its size, to levels from 0 to the top one.
    private static int[] Diffused(Func<int, int, int> value, int top)
    {
        const int Across = 2 * Width;
        const int Down = 2 * Height;
        var levels = new int[Across * Down];
        var errors = new int[Down + 1, Across + 2];
        for (var y = 0; y < Down; y++)
        {
            for (var x = 0; x < Across; x++)
            {
                var wanted = (16 * value(x / 2, y / 2)) + errors[y, x + 1];
                var level = Math.Clamp(((wanted * top) + (8 * 255)) / (16 * 255), 0, top);
                levels[(y * Across) + x] = level;
                var error = (wanted - (16 * 255 * level / top)) / 16;
                errors[y, x + 2] += 7 * error;
                errors[y + 1, x] += 3 * error;
                errors[y + 1, x + 1] += 5 * error;
                errors[y + 1, x + 2] += error;
            }
        }

        return levels;
    }

    // 255 inside the ellipse, 160 in the ring at its edge, and 0 outside.
    private static ushort Alpha(int x, int y)
    {
        var (dx, dy) = (x - 240L, y - 180L);
        var distance = (dx * dx * 170 * 170) + (dy * dy * 230 * 230);
        const long Whole = 230L * 230 * 170 * 170;
        return (ushort)(distance >= Whole ? 0 : distance * 100 >= Whole * 85 ? 160 : 255);
    }

    // At 16 bits, so more than the 8 bits it comes from are used.
    private static ushort Luma(int x, int y)
    {
        var colour = Colour(x, y);
        return (ushort)(((299 * colour[0]) + (587 * colour[1]) + (114 * colour[2])) * 257 / 1000);
    }

    private static ushort[] Colour(int x, int y)
    {
        var at = 3 * ((y * Width) + x);
        return [Landscape.Value[at], Landscape.Value[at + 1], Landscape.Value[at + 2]];
    }

    private static TestPngBuilder Builder(int type, int depth, Func<int, int, ushort[]> pixel) =>
        new TestPngBuilder(Width, Height, type, depth)
            .Filters(4)
            .Pixels([.. Enumerable.Range(0, Width * Height).SelectMany(i => pixel(i % Width, i / Width))]);
}
