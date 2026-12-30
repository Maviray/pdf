using System.IO.Compression;
using System.Text;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;

namespace Maviray.Pdf.Tests.Fluent;

/// <summary>The setting that writes a lossy WebP, and a TIFF's JPEG page that has to be decoded, without loss (P4 image formats
/// spec, NA-01 and IF-04).</summary>
public sealed class ExactPixelsTests
{
    // 61 by 47 pixels, with transparency, a colour profile and quality 80.
    private static readonly byte[] Lossy = WithProfile(TestImages.Bytes("texture-lossy-alpha.webp"));

    [Fact]
    public void ALossyWebPIsWrittenWithoutLoss()
    {
        var (colour, mask) = WebPImage.Read(Lossy).Decode();

        var images = Images(Drawn(settings => settings.ExactPixels(), Lossy));

        Assert.Equal([(61, 47), (61, 47)], images.Select(image => (image.Width, image.Height)));
        Assert.Matches(" /ColorSpace \\[/ICCBased \\d+ 0 R\\] /BitsPerComponent 8 .*/Filter /FlateDecode", images[0].Text);
        Assert.Matches(" /ColorSpace /DeviceGray /BitsPerComponent 8 .*/Filter /FlateDecode", images[1].Text);
        Assert.Equal(colour, Samples(images[0].Text));
        Assert.Equal(mask, Samples(images[1].Text));

        var usual = Drawn(_ => { }, Lossy);
        Assert.Contains("/Filter /DCTDecode", Images(usual)[0].Text, StringComparison.Ordinal);
        Assert.Equal(usual, Drawn(settings => settings.ExactPixels().ExactPixels(false), Lossy));
    }

    [Fact]
    public void AJpegPageInTilesIsWrittenWithoutLoss()
    {
        var file = TestTiffJpegs.InParts(61, 47, 6, 3, 32, 32, (x, y, channel) => 60 + x + y + (20 * channel), (2, 2)).Build();

        var images = Images(Drawn(settings => settings.ExactPixels(), file));

        Assert.Equal([(61, 47)], images.Select(image => (image.Width, image.Height)));
        Assert.Contains("/Filter /FlateDecode", images[0].Text, StringComparison.Ordinal);
        Assert.Equal(TiffImage.Read(file).Decode().Colour, Samples(images[0].Text));
        var usual = Drawn(_ => { }, file);
        Assert.Contains("/Filter /DCTDecode", Images(usual)[0].Text, StringComparison.Ordinal);
        Assert.Equal(usual, Drawn(settings => settings.ExactPixels().ExactPixels(false), file));
    }

    [Fact]
    public void ItIsScaledWithoutLoss()
    {
        static void Configure(SettingsBuilder settings) => settings.ExactPixels().DownsampleImages(150, quality: 40);
        var file = TestImages.Bytes("texture-lossy-alpha.webp");
        var image = WebPImage.Read(file);
        var png = new TestPngBuilder(61, 47, 6, 8).Pixels([.. DecodedPixels.Rgba(image).Select(sample => (ushort)sample)]).Build();

        var images = Images(Drawn(Configure, file));

        Assert.Equal([(21, 17), (21, 17)], images.Select(one => (one.Width, one.Height)));
        Assert.Equal(Images(Drawn(Configure, png)).Select(one => one.Text), images.Select(one => one.Text));
    }

    [Fact]
    public void NothingElseChanges()
    {
        byte[][] files =
        [
            TestImages.Bytes("texture-420.jpg"),
            new TestPngBuilder(61, 47, 6, 8).Build(),
            TestImages.Bytes("texture-transparent.gif"),
            TestImages.Bytes("texture-rgb.bmp"),
            TestImages.Bytes("texture-lossless-alpha.webp"),
        ];

        Assert.Equal(Drawn(_ => { }, files), Drawn(settings => settings.ExactPixels(), files));
        Assert.Equal(
            Drawn(settings => settings.DownsampleImages(150), files),
            Drawn(settings => settings.DownsampleImages(150).ExactPixels(), files));
    }

    [Fact]
    public void TheSettingIsTheDocuments()
    {
        var before = Drawn(_ => { }, Lossy);
        var exact = Drawn(settings => settings.ExactPixels(), Lossy);

        Assert.NotEqual(before, exact);
        Assert.Equal(before, Drawn(_ => { }, Lossy));
        Assert.Equal(exact, Drawn(settings => settings.ExactPixels(), Lossy));
    }

    [Fact]
    public void ItNeedsSettings()
    {
        var settings = new SettingsBuilder();

        Assert.Same(settings, settings.ExactPixels());
        Assert.Throws<ArgumentNullException>("settings", () => ImageFormats.ExactPixels(null!));
    }

    [Theory]
    [InlineData(false, "jpeg")]
    [InlineData(true, "image")]
    public void ItIsAllowedInPdfA(bool exact, string encoding)
    {
        var path = GeneratedFiles.SaveAs(
            Drawn(settings => settings.Conformance(PdfConformance.PdfA2b).ExactPixels(exact), Lossy), $"-{encoding}.pdf");

        Qpdf.Check(path);
        VeraPdf.Check(path, "2b");
        Assert.Equal(
            [("image", 61, 47, 3, encoding), ("smask", 61, 47, 1, "image")],
            Poppler.ListImages(path).Select(image => (image.Type, image.Width, image.Height, image.Components, image.Encoding)));
    }

    // Each 10 points wide: 21 pixels at 150 pixels per inch.
    private static byte[] Drawn(Action<SettingsBuilder> configure, params byte[][] files) => Document.Create(document =>
    {
        document.Settings(settings => configure(settings.Deterministic()));
        document.Page(page => page.Content().Column(column =>
        {
            foreach (var file in files)
            {
                column.Item().Width(10).Image(file);
            }
        }));
    }).ToBytes();

    private static List<(int Number, int Width, int Height, string Text)> Images(byte[] file) => DownsampledImagesTests.Images(file);

    private static byte[] Samples(string text)
    {
        var start = text.IndexOf("stream\n", StringComparison.Ordinal) + "stream\n".Length;
        var data = Encoding.Latin1.GetBytes(text[start..text.LastIndexOf("\nendstream", StringComparison.Ordinal)]);
        using var inflater = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
        using var samples = new MemoryStream();
        inflater.CopyTo(samples);
        return samples.ToArray();
    }

    // The file's chunks after its first, VP8X, behind a profile.
    private static byte[] WithProfile(byte[] file)
    {
        const int AfterCanvas = 30;
        return TestWebP.File(file[12..AfterCanvas], TestWebP.Chunk("ICCP", TestProfiles.DisplayP3V2), file[AfterCanvas..]);
    }
}
