using System.Globalization;
using System.Security.Cryptography;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The library's JPEGs as others read them: Pillow and qpdf, both with libjpeg-turbo. Pillow's own encoder, at the same
/// quality and chroma, is what theirs are measured against (P4.7 plan, ruling 12). And the same bytes on every platform.
/// </summary>
public sealed class JpegEncoderReadersTests(ITestOutputHelper output)
{
    private static readonly string[] Kinds = ["grey", "4:4:4", "4:2:2", "4:4:0", "4:2:0", "cmyk"];

    public static TheoryData<string, int> KindsAndQualities => new MatrixTheoryData<string, int>(Kinds, [1, 85, 99, 100]);

    [Theory]
    [MemberData(nameof(KindsAndQualities))]
    public void PillowReadsItAsItReadsItsOwn(string kind, int quality) => AssertIsAsPillowsIs(Texture(kind), kind, quality);

    [Fact]
    public void APhotoIsAsPillowsIs()
    {
        var photo = Decoded("../../../../benchmarks/Maviray.Pdf.Benchmarks/Images/catalogue-01.jpg");

        AssertIsAsPillowsIs(photo, "4:2:0", 85);
    }

    [Fact]
    public void QpdfReadsIt()
    {
        byte[][] files = [.. new[] { "grey", "4:2:0", "cmyk" }.Select(kind => Encode(Texture(kind), kind, 85))];
        var pdf = GeneratedFiles.Save(Document.Create(d =>
        {
            foreach (var file in files)
            {
                d.Page(page => page.Content().Image(file));
            }
        }).ToBytes());

        Qpdf.Check(pdf);

        var images = Qpdf.StreamObjects(pdf).Order().Where(number => IsImage(pdf, number)).ToList();
        Assert.Equal(files.Length, images.Count);
        for (var i = 0; i < files.Length; i++)
        {
            Assert.Equal(files[i], Qpdf.Stream(pdf, images[i]).RawData);
            var expected = Pillow.ReadRaw(GeneratedFiles.SaveAs(files[i], ".jpg", name: string.Create(CultureInfo.InvariantCulture, $"qpdf-{i}"))).Samples;
            var actual = Qpdf.DecodedData(pdf, images[i]);
            Assert.Equal(expected.Length, actual.Length);
            Assert.InRange(expected.Zip(actual, (one, other) => Math.Abs(one - other)).Max(), 0, 1);
        }
    }

    // The samples and all of the encoder's work are in integers.
    [Theory]
    [InlineData("grey", "71f3d87afd7dbb3ecaea25e865052d3ff4ee252acddf74322c2fcb489d1b1a33")]
    [InlineData("4:4:4", "080b5805017027f8a6fa5c1bc0eb6f1d52d3cd7098b9899825dbc5914fe3edcd")]
    [InlineData("4:2:2", "e9b81c2c4f558ade31d917be5b73d8fe958bc221c8ac6a5d79792c806dbcb683")]
    [InlineData("4:4:0", "8d1727f1c7e1f7f0cd105ac769cd19f63826ce1f52f2cffb0f8dc302a068264a")]
    [InlineData("4:2:0", "e124773750a53a6107b9661f3d22091d94fce584b68bada5e7ff8eaa084c6919")]
    [InlineData("cmyk", "3630a1d9519bcad5115bc09ec0aab0f8e39b4453887651864aaa234cc3cdebf8")]
    public void TheBytesAreTheSameEverywhere(string kind, string sha256)
    {
        var channels = Channels(kind);
        var samples = new byte[61 * 47 * channels];
        for (var i = 0; i < samples.Length; i++)
        {
            var (x, y, channel) = (i / channels % 61, i / channels / 61, i % channels);
            samples[i] = (byte)(((7 * x) + (5 * y) + (40 * channel)) ^ ((x * y) >> (channel + 2)));
        }

        var file = Encode(new RawImage("", 61, 47, samples), kind, 85);

        Assert.Equal(sha256, Convert.ToHexStringLower(SHA256.HashData(file)));
    }

    private void AssertIsAsPillowsIs(RawImage image, string kind, int quality)
    {
        var file = Encode(image, kind, quality);
        var path = GeneratedFiles.SaveAs(file, ".jpg", name: string.Create(CultureInfo.InvariantCulture, $"{image.Width}-{kind.Replace(":", "", StringComparison.Ordinal)}-{quality}"));
        var pillows = Path.ChangeExtension(path, ".pillow.jpg");

        // Pillow writes no 4:4:0, so it gets the image with its rows as columns, at 4:2:2.
        var (pillowsImage, subsampling) = kind switch
        {
            "4:4:0" => (Transposed(image), "4:2:2"),
            "4:2:2" or "4:2:0" => (image, kind),
            _ => (image, "4:4:4"),
        };
        Pillow.WriteJpeg(pillowsImage, pillows, quality, subsampling);
        var pillowsFile = File.ReadAllBytes(pillows);

        var (error, pillowsError) = (MeanError(image, path), MeanError(pillowsImage, pillows));
        output.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{file.Length} bytes and a mean error of {error:0.000}; Pillow's, {pillowsFile.Length} and {pillowsError:0.000}"));

        Assert.Equal(Quantizers(pillowsFile), Quantizers(file));
        Assert.InRange(error, 0, pillowsError + 0.05);
        Assert.InRange(file.Length, 0, 1.02 * pillowsFile.Length);
    }

    private static double MeanError(RawImage image, string path)
    {
        var read = Pillow.ReadRaw(path);
        Assert.Equal((image.Mode, image.Width, image.Height, image.Samples.Length), (read.Mode, read.Width, read.Height, read.Samples.Length));
        return image.Samples.Zip(read.Samples, (one, other) => Math.Abs(one - other)).Average();
    }

    private static RawImage Transposed(RawImage image)
    {
        var pixels = image.Samples.Chunk(image.Samples.Length / (image.Width * image.Height)).ToArray();
        return image with
        {
            Width = image.Height,
            Height = image.Width,
            Samples = [.. Enumerable.Range(0, pixels.Length).SelectMany(i => pixels[(i % image.Height * image.Width) + (i / image.Height)])],
        };
    }

    // Each table by its number, in however many segments.
    private static SortedDictionary<byte, byte[]> Quantizers(byte[] file) =>
        new(JpegEncoderTests.Segments(file)
            .Where(segment => segment.Marker == 0xDB)
            .SelectMany(segment => segment.Payload.Chunk(65))
            .ToDictionary(table => table[0], table => table[1..]));

    private static bool IsImage(string pdf, int number) =>
        Qpdf.Stream(pdf, number).Dictionary.TryGetProperty("/Subtype", out var subtype) && subtype.GetString() == "/Image";

    private static byte[] Encode(RawImage image, string kind, int quality)
    {
        var factors = kind switch { "4:2:0" => (2, 2), "4:2:2" => (2, 1), "4:4:0" => (1, 2), _ => (1, 1) };
        return JpegEncoder.Encode(image.Samples, image.Width, image.Height, Channels(kind), factors, quality);
    }

    private static int Channels(string kind) => kind switch { "grey" => 1, "cmyk" => 4, _ => 3 };

    // Grey is the green of the RGB texture.
    private static RawImage Texture(string kind)
    {
        var texture = Decoded(kind == "cmyk" ? "texture-cmyk-progressive.jpg" : "texture-444.jpg");
        return kind == "grey"
            ? texture with { Mode = "L", Samples = [.. texture.Samples.Where((_, i) => i % 3 == 1)] }
            : texture;
    }

    private static RawImage Decoded(string file)
    {
        var samples = JpegDecoderTests.Decoded(TestImages.Bytes(file));
        return new RawImage(samples.Channels == 4 ? "CMYK" : "RGB", samples.Width, samples.Height, JpegDecoderTests.Rows(samples));
    }
}
