using System.Security.Cryptography;
using System.Text;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;

namespace Maviray.Pdf.Tests.Fluent;

/// <summary>The setting that scales images down to a resolution (P4 image downsampling spec, NA-01 and DS-01 to DS-05).</summary>
public sealed class DownsampleImagesTests
{
    // JPEGs of 61 by 47 pixels: baseline, with restarts, progressive, and in CMYK, whose profile PDF/A needs.
    private static readonly byte[][] Jpegs =
    [
        TestImages.Bytes("texture-420.jpg"),
        TestImages.Bytes("texture-422-restarts.jpg"),
        TestImages.Bytes("texture-progressive.jpg"),
        ProfiledImages.Jpeg(TestImages.Bytes("texture-444.jpg"), TestProfiles.DisplayP3V4),
        ProfiledImages.Jpeg(TestImages.Bytes("texture-cmyk-progressive.jpg"), TestProfiles.Cmyk),
    ];

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void TheResolutionIsAFiniteNumberAboveZero(double resolution) =>
        Assert.Throws<ArgumentOutOfRangeException>("resolution", () => new SettingsBuilder().DownsampleImages(resolution));

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void TheQualityRunsFromOneToAHundred(int quality)
    {
        var settings = new SettingsBuilder();

        Assert.Throws<ArgumentOutOfRangeException>("quality", () => settings.DownsampleImages(150, quality));
        Assert.Same(settings, settings.DownsampleImages(150, 1));
        Assert.Same(settings, settings.DownsampleImages(double.Epsilon, 100));
    }

    [Fact]
    public void TheLastCallCounts()
    {
        var photo = Photo(90);
        byte[] Written(Action<SettingsBuilder> configure) => Column(configure, column => column.Item().Width(72).Image(photo));

        var image = Assert.Single(DownsampledImagesTests.Images(Written(settings => settings.DownsampleImages(150).DownsampleImages(75, 30))));

        Assert.Equal((75, 57), (image.Width, image.Height));
        Assert.Equal(Quantizers(30), DownsampledJpegTests.Segment(Encoding.Latin1.GetBytes(image.Text), 0xDB));
        var byDefault = Assert.Single(DownsampledImagesTests.Images(Written(settings => settings.DownsampleImages(75))));
        Assert.Equal(Quantizers(85), DownsampledJpegTests.Segment(Encoding.Latin1.GetBytes(byDefault.Text), 0xDB));

        static byte[] Quantizers(int quality) => DownsampledJpegTests.Segment(JpegEncoder.Encode(new byte[192], 8, 8, 3, (1, 1), quality), 0xDB);
    }

    // The hash is of the file that the library wrote before it had the setting, at 443d31a, in a development build (issue
    // #147), but for the transparent PNG's hidden colours, which are filled in since 0.15.0 (IM-13).
    [Fact]
    public void WithoutItNothingChanges()
    {
        var bytes = EveryKind(_ => { });

        var structure = PdfFileStructure.Parse(bytes);
        var lastPage = structure.Text.LastIndexOf("/Type /Page /Parent ", StringComparison.Ordinal);
        Assert.All(DownsampledImagesTests.Images(bytes), image => Assert.True(structure.Offsets[image.Number] < lastPage, $"Image {image.Number} is written after the last page."));
        DevelopmentBuild.SkipUnless();
        Assert.Equal("bbb0284f6913e630a6f7049cce27e093414cb8fcc5f16f608f982600af72abd6", Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    // At 144 pixels per inch, 2 for each point.
    [Fact]
    public void ItScalesInADocument()
    {
        var bytes = Document.Create(document =>
        {
            document.Settings(settings => settings.Deterministic().DownsampleImages(144));
            document.Page(page =>
            {
                page.Size(300, 400);
                page.Margin(50);
                page.Header().Width(50).Image(Photo(90));
                page.Content().Column(column =>
                {
                    column.Item().Image(Photo(91));
                    column.Item().PageBreak();
                    column.Item().Scale(0.5).Width(200).Image(Photo(92));
                    column.Item().PageBreak();
                    column.Item().Table(table =>
                    {
                        table.Columns(columns => columns.Fixed(75));
                        table.Cell().Image(Photo(93));
                    });
                });
            });
        }).ToBytes();

        Assert.Equal(3, PdfFileStructure.Parse(bytes).Text.Split("/Type /Page /Parent ").Length - 1);
        Assert.Equal([(100, 75), (400, 300), (200, 150), (150, 113)], DownsampledImagesTests.Images(bytes).Select(image => (image.Width, image.Height)));
    }

    // The hash is a development build's (issue #147).
    [Fact]
    public void TheBytesAreTheSameOnEveryPlatform()
    {
        var bytes = Scaled(_ => { });

        Assert.Equal(
            [(21, 17), (21, 17), (30, 20), (30, 20), (30, 20), (30, 20)],
            DownsampledImagesTests.Images(bytes).Select(image => (image.Width, image.Height)));
        DevelopmentBuild.SkipUnless();
        Assert.Equal("3e7d4bab6b8b9e189092adbb4b1cd04ceccfda1c6ed28e9b1a5f2f41667082d8", Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    [Fact]
    public void ObjectStreamsHoldNoImage()
    {
        var bytes = Scaled(settings => settings.ObjectStreams());

        Qpdf.Check(GeneratedFiles.Save(bytes));
        var file = ObjectStreamFile.Parse(bytes);
        var topLevel = Enumerable.Range(1, file.Entries.Count - 1).Where(number => file.Entries[number].Type == 1);
        Assert.Equal(
            Texts(DownsampledImagesTests.Images(Scaled(_ => { }))),
            Texts(DownsampledImagesTests.Images(topLevel.Select(number => (number, file.ObjectText(number))))));

        static IEnumerable<string> Texts(List<(int Number, int Width, int Height, string Text)> images)
        {
            Assert.Equal(6, images.Count);
            return images.Select(image => image.Text).Order(StringComparer.Ordinal);
        }
    }

    // Each image is drawn at more than twice the setting, and pdfimages lists a soft mask after its image.
    [Fact]
    public void PdfAAcceptsWhatItAccepted()
    {
        var bytes = EveryKind(settings => settings.Conformance(PdfConformance.PdfA2b).DownsampleImages(150));

        var path = GeneratedFiles.SaveAs(bytes, "-2b.pdf");
        Qpdf.Check(path);
        VeraPdf.Check(path, "2b");
        var expected = new List<(string, int, int, int, int, string)>();
        foreach (var components in new[] { 3, 3, 3, 3, 4 })
        {
            expected.Add(("image", 21, 17, components, 8, "jpeg"));
        }

        foreach (var row in PngSamplesTests.Kinds())
        {
            var (type, depth, _, transparency) = row.Data;
            expected.Add(("image", 30, 20, type is 0 or 4 ? 1 : 3, Math.Max(depth, 8), "image"));
            if (type >= 4 || transparency)
            {
                expected.Add(("smask", 30, 20, 1, type >= 4 ? depth : 8, "image"));
            }
        }

        Assert.Equal(expected, Poppler.ListImages(path).Select(image => (image.Type, image.Width, image.Height, image.Components, image.BitsPerComponent, image.Encoding)));
    }

    [Fact]
    public void PdfARefusesWhatItRefused()
    {
        var cmyk = TestImages.Bytes("texture-cmyk-progressive.jpg");
        InvalidOperationException Refused(Action<SettingsBuilder> configure) => Assert.Throws<InvalidOperationException>(() => Column(
            settings => configure(settings.Conformance(PdfConformance.PdfA2b)),
            column => column.Item().Width(10).Image(cmyk)));

        Assert.Equal(Refused(_ => { }).Message, Refused(settings => settings.DownsampleImages(150)).Message);
    }

    // The five JPEGs, 10 points wide, and a PNG of 120 by 80 pixels of each colour type and depth, interlaced and
    // transparent ones too, 14.4 points wide: 20.8 and 30 pixels at 150 pixels per inch.
    private static byte[] EveryKind(Action<SettingsBuilder> configure) => Column(configure, column =>
    {
        foreach (var jpeg in Jpegs)
        {
            column.Item().Width(10).Image(jpeg);
        }

        foreach (var row in PngSamplesTests.Kinds())
        {
            var (type, depth, interlaced, transparency) = row.Data;
            column.Item().Width(14.4).Image(PngSamplesTests.Builder(type, depth, interlaced, transparency, 120, 80).Build());
        }
    });

    // A JPEG, a CMYK JPEG, an RGBA PNG and a transparent palette PNG, each drawn at more than twice the setting.
    private static byte[] Scaled(Action<SettingsBuilder> configure) => Column(
        settings => configure(settings.DownsampleImages(150)),
        column =>
        {
            column.Item().Width(10).Image(Jpegs[0]);
            column.Item().Width(10).Image(Jpegs[4]);
            column.Item().Width(14.4).Image(PngSamplesTests.Builder(6, 8, false, false, 120, 80).Build());
            column.Item().Width(14.4).Image(PngSamplesTests.Builder(3, 8, false, true, 120, 80).Build());
        });

    private static byte[] Column(Action<SettingsBuilder> configure, Action<ColumnBuilder> compose) => Document.Create(document =>
    {
        document.Settings(settings => configure(settings.Deterministic()));
        document.Page(page => page.Content().Column(compose));
    }).ToBytes();

    // 800 by 600 pixels in RGB, another file for each quality.
    private static byte[] Photo(int quality) => JpegEncoder.Encode(DownsampledJpegTests.Smooth(800, 600, 3), 800, 600, 3, (2, 2), quality);
}
