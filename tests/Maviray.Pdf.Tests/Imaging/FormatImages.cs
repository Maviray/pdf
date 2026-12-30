using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The image formats sampler's files (P4.15 plan, ruling 2): the landscape of 320 by 240 pixels as WebP, GIF, BMP and TIFF
/// files, and a scan of three pages. Those whose encoder is another library's are in the images folder. The others are built
/// here, from the pixels of the lossless WebP as the package's decoder reads them. That only makes the files: what they are
/// compared with is read from each file by Pillow, or worked out from it by the test script.
/// </summary>
internal static class FormatImages
{
    public const int Width = 320;
    public const int Height = 240;

    private const int IccProfile = 34675;

    // The whole picture, that under its transparent pixels too, which the package doesn't write.
    private static readonly Lazy<byte[]> Landscape = new(() =>
    {
        var decoder = new Vp8lDecoder(WebPFile.Read(Of("lossless-alpha.webp")).Image.Data, Width, Height);
        var (row, colours) = (new uint[Width], new byte[3 * Width * Height]);
        for (var i = 0; i < Width * Height; i++)
        {
            if (i % Width == 0)
            {
                decoder.ReadRow(row);
            }

            var pixel = row[i % Width];
            (colours[3 * i], colours[(3 * i) + 1], colours[(3 * i) + 2]) = ((byte)(pixel >> 16), (byte)(pixel >> 8), (byte)pixel);
        }

        return colours;
    });

    // The cube's colours, and one more, for what is transparent or at the end of the table.
    private static readonly (byte R, byte G, byte B)[] Cube =
        [.. Enumerable.Range(0, 216).Select(i => ((byte)(i / 36 * 51), (byte)(i / 6 % 6 * 51), (byte)(i % 6 * 51)))];

    // The cube's colours with the errors diffused, by Floyd and Steinberg's 16ths.
    private static readonly Lazy<byte[]> Diffused = new(() =>
    {
        var indices = new byte[Width * Height];
        foreach (var (channel, weight) in new[] { (0, 36), (1, 6), (2, 1) })
        {
            var errors = new int[Height + 1, Width + 2];
            for (var i = 0; i < indices.Length; i++)
            {
                var (y, x) = Math.DivRem(i, Width);
                var wanted = (16 * Landscape.Value[(3 * i) + channel]) + errors[y, x + 1];
                var level = Math.Clamp((wanted + (8 * 51)) / (16 * 51), 0, 5);
                indices[i] += (byte)(weight * level);
                var error = (wanted - (16 * 51 * level)) / 16;
                errors[y, x + 2] += 7 * error;
                errors[y + 1, x] += 3 * error;
                errors[y + 1, x + 1] += 5 * error;
                errors[y + 1, x + 2] += error;
            }
        }

        return indices;
    });

    /// <summary>The sampler's file <paramref name="name"/>: one built here, or <c>sampler-&lt;name&gt;</c> of the images folder.</summary>
    public static byte[] Of(string name) => name switch
    {
        "frame.gif" => FrameOnItsCanvas(),
        "24.bmp" => Bmp24(),
        "32.bmp" => Bmp32(),
        "16.bmp" => Bmp16(),
        "palette.bmp" => BmpPalette(),
        "rle8.bmp" => BmpRunLengths(),
        "lzw.tif" => TiffLzw(),
        "grey16.tif" => TiffDeepGrey(),
        "palette.tif" => TiffPalette(),
        "alpha.tif" => TiffAlpha(),
        "jpeg-tiles.tif" => TiffJpegTiles(),
        "cmyk.tif" => TiffCmyk(),
        _ => TestImages.Bytes("sampler-" + name),
    };

    /// <summary>A GIF whose first frame is 240 by 180 pixels at (40, 30) on its canvas, and whose second is upside down.</summary>
    private static byte[] FrameOnItsCanvas()
    {
        const int ScreenAndTable = 13 + (3 * 256);
        byte[] part = [.. Enumerable.Range(0, 240 * 180).Select(i => Diffused.Value[((30 + (i / 240)) * Width) + 40 + (i % 240)])];
        TestGifBuilder Frame(byte[] indices) =>
            new TestGifBuilder(240, 180, [.. Cube, .. new (byte, byte, byte)[40]]).Canvas(Width, Height).At(40, 30).Pixels(indices);
        return Frame(part).After(Frame([.. part.Reverse()]).Build()[ScreenAndTable..^1]).Build();
    }

    private static byte[] Bmp24() => new TestBmpBuilder(Width, Height, 24)
        .Values([.. Pixels((r, g, b, _) => (uint)((r << 16) | (g << 8) | b))]).Build();

    private static byte[] Bmp32() => new TestBmpBuilder(Width, Height, 32).Header(108)
        .Masks(0x00FF0000, 0x0000FF00, 0x000000FF, 0xFF000000)
        .Values([.. Pixels((r, g, b, i) => ((uint)Alpha(i) << 24) | (uint)((r << 16) | (g << 8) | b))]).Build();

    private static byte[] Bmp16() => new TestBmpBuilder(Width, Height, 16).Masks(0xF800, 0x07E0, 0x001F)
        .Values([.. Pixels((r, g, b, _) => (uint)(((r >> 3) << 11) | ((g >> 2) << 5) | (b >> 3)))]).Build();

    private static byte[] BmpPalette() =>
        new TestBmpBuilder(Width, Height, 8).Palette(Cube).Values([.. Diffused.Value.Select(index => (uint)index)]).Build();

    private static byte[] BmpRunLengths() => new TestBmpBuilder(Width, Height, 8).Palette(Cube).Compression(1)
        .Data(TestBmpBuilder.RunLengths(8, Width, Posterised(), absolute: true)).Build();

    private static byte[] TiffLzw() => Tiff(8, 2, [.. Landscape.Value.Select(sample => (int)sample)])
        .Compression(5, predictor: true).Strips(16).Build();

    // The luma, whose low bytes aren't its high ones.
    private static byte[] TiffDeepGrey() => Tiff(16, 1, [.. Pixels((r, g, b, _) => ((299 * r) + (587 * g) + (114 * b)) * 257 / 1000)])
        .Compression(8, predictor: true).Strips(32).Build();

    private static byte[] TiffPalette()
    {
        // All the reds, then the greens and the blues, at 16 bits.
        var colours = Cube.Concat(new (byte R, byte G, byte B)[256 - Cube.Length]).ToList();
        long[] map =
        [
            .. colours.Select(colour => colour.R * 257L),
            .. colours.Select(colour => colour.G * 257L),
            .. colours.Select(colour => colour.B * 257L),
        ];
        return Tiff(8, 3, [.. Diffused.Value.Select(index => (int)index)]).Field(320, 3, map).Compression(32773).Build();
    }

    // The colours are multiplied by the alpha, as design programs write them.
    private static byte[] TiffAlpha() => Tiff(8, 2, [.. Pixels((r, g, b, i) =>
        new[] { r, g, b, 255 }.Select(value => value * Alpha(i) / 255)).SelectMany(pixel => pixel)]).Extra(1).Build();

    private static byte[] TiffJpegTiles() => TestTiffJpegs.InParts(
        Width, Height, 6, 3, 128, 128,
        (x, y, channel) => Landscape.Value[(3 * ((Math.Min(y, Height - 1) * Width) + Math.Min(x, Width - 1))) + channel], (2, 2)).Build();

    private static byte[] TiffCmyk() => Tiff(8, 5, [.. Pixels((r, g, b, _) =>
    {
        var black = 255 - Math.Max(r, Math.Max(g, b));
        return (int[])[255 - r - black, 255 - g - black, 255 - b - black, black];
    }).SelectMany(pixel => pixel)]).Compression(5, predictor: true).Bytes(IccProfile, TestProfiles.Cmyk).Build();

    private static TestTiffBuilder Tiff(int bits, int photometric, int[] samples) =>
        new TestTiffBuilder().Page(Width, Height, bits, photometric, samples);

    private static IEnumerable<T> Pixels<T>(Func<int, int, int, int, T> of) => Enumerable.Range(0, Width * Height)
        .Select(i => of(Landscape.Value[3 * i], Landscape.Value[(3 * i) + 1], Landscape.Value[(3 * i) + 2], i));

    // An ellipse, 160 in a ring at its edge, as the WebP files have it.
    private static int Alpha(int i)
    {
        var (dx, dy) = ((i % Width) - 160L, (i / Width) - 120L);
        long From(long across, long down) => (dx * dx * down * down) + (dy * dy * across * across) - (across * across * down * down);
        return From(156, 117) >= 0 ? 0 : From(144, 108) >= 0 ? 160 : 255;
    }

    // The nearest of the cube's colours.
    private static byte[] Posterised() =>
        [.. Pixels((r, g, b, _) => (byte)((36 * ((r + 25) / 51)) + (6 * ((g + 25) / 51)) + ((b + 25) / 51)))];
}
