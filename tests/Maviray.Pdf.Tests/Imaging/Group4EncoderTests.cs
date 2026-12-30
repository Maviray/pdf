using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>The writer of Group 4 data (P4 image formats spec, TF-04).</summary>
public sealed class Group4EncoderTests
{
    private const int Pictures = 5;
    private const int Rows = 23;

    // Five pictures of each width, one a strip: libtiff codes each strip by itself, and its 1 as black.
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(217)]
    [InlineData(1_728)]
    [InlineData(2_561)]
    [InlineData(5_200)]
    public void ItGivesLibtiffsBytes(int width)
    {
        int[] samples = [.. Enumerable.Range(0, Pictures).SelectMany(picture => Picture(picture, width))];
        var path = GeneratedFiles.SaveAs([], $"-{width}.tif");
        var image = new RawImage("L", width, Pictures * Rows, [.. samples.Select(sample => (byte)(255 * sample))]);

        Pillow.WriteTiff(image, path, compression: 4, options: 0, Rows);

        var file = File.ReadAllBytes(path);
        var strips = TiffPage.Read(file, TiffPages.Read(file)[0]).Segments;
        Assert.Equal(Pictures, strips.Count);
        foreach (var (picture, (start, length)) in strips.Index())
        {
            var encoded = Group4Encoder.Encode(Packed(samples.AsSpan(picture * width * Rows, width * Rows), width), width, Rows);

            Assert.True(file.AsSpan(start, length).SequenceEqual(encoded), $"Picture {picture}, {width} wide");
        }
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(63, 23)]
    [InlineData(2_561, 23)]
    [InlineData(65_535, 23)]
    [InlineData(9, 65_535)]
    public void ItDecodesToItsPixels(int width, int height)
    {
        var random = new Random(width);
        var rows = new byte[(width + 7) / 8 * height];
        random.NextBytes(rows.AsSpan(rows.Length / 3, rows.Length / 3));
        var last = (byte)(0xFF << ((8 - (width % 8)) % 8));
        for (var i = (width + 7) / 8; i <= rows.Length; i += (width + 7) / 8)
        {
            rows[i - 1] &= last;
        }

        var file = new TestTiffBuilder().Page(width, height, 1, 0).Compression(4)
            .Segments(Group4Encoder.Encode(rows, width, height)).Build();

        Assert.True(rows.AsSpan().SequenceEqual(TiffImage.Read(file).Decode().Colour));
    }

    // White, noise, a few points, black in the middle, and strokes with an edge that moves.
    private static IEnumerable<int> Picture(int number, int width)
    {
        var random = new Random(number);
        for (var y = 0; y < Rows; y++)
        {
            for (var x = 0; x < width; x++)
            {
                yield return number switch
                {
                    0 => 0,
                    1 => random.Next(2),
                    2 => random.Next(30) == 0 ? 1 : 0,
                    3 => y is > 5 and < 15 ? 1 : 0,
                    _ => (x + (y * y / 5)) % 41 < 7 || x == width - 1 ? 1 : 0,
                };
            }
        }
    }

    // As an image's rows are packed, where black is 0.
    private static byte[] Packed(ReadOnlySpan<int> samples, int width)
    {
        var rowBytes = (width + 7) / 8;
        var packed = new byte[samples.Length / width * rowBytes];
        for (var i = 0; i < samples.Length; i++)
        {
            packed[(i / width * rowBytes) + (i % width / 8)] |= (byte)((1 - samples[i]) << (7 - (i % width % 8)));
        }

        return packed;
    }
}
