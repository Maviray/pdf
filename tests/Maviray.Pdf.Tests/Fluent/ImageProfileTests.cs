using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;

namespace Maviray.Pdf.Tests.Fluent;

// An image's colour profile in the PDF (spec IC-03): one ICCBased stream for each profile, named by its images.
public sealed class ImageProfileTests
{
    [Theory]
    [InlineData(1, "DeviceGray")]
    [InlineData(3, "DeviceRGB")]
    [InlineData(4, "DeviceCMYK")]
    public void AJpegsProfileIsItsColourSpace(int components, string alternate)
    {
        var profile = components switch { 1 => TestProfiles.Grey, 3 => TestProfiles.DisplayP3V4, _ => TestProfiles.Cmyk };

        var pdf = Pdf(ProfiledImages.Jpeg(Jpeg(components), profile));

        var number = ProfileOf(Images(pdf).Single());
        Assert.StartsWith($"{number} 0 obj\n<</N {components} /Alternate /{alternate} /Length {profile.Length}>>\nstream\n", pdf.ObjectText(number), StringComparison.Ordinal);
        Assert.Equal(profile, StreamData(pdf, number));
    }

    [Fact]
    public void ACmykJpegKeepsItsDecodeAndAnRgbJpegItsColorTransform()
    {
        var cmyk = Images(Pdf(ProfiledImages.Jpeg(Jpeg(4), TestProfiles.Cmyk))).Single();
        var rgb = Images(Pdf(ProfiledImages.Jpeg(Jpeg(3, ids: "RGB"u8.ToArray()), TestProfiles.DisplayP3V4))).Single();

        Assert.Contains("/ICCBased", cmyk, StringComparison.Ordinal);
        Assert.Contains("/Decode [1 0 1 0 1 0 1 0]", cmyk, StringComparison.Ordinal);
        Assert.Contains("/ICCBased", rgb, StringComparison.Ordinal);
        Assert.Contains("/DecodeParms <</ColorTransform 0>>", rgb, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public void APngsProfileIsItsColourSpace(int colourType)
    {
        var profile = colourType is 0 or 4 ? TestProfiles.Grey : TestProfiles.DisplayP3V2;

        var pdf = Pdf(ProfiledImages.Png(new TestPngBuilder(4, 4, colourType, 8).Build(), profile));

        var images = Images(pdf);
        var image = images.Single(text => !text.Contains("/ColorSpace /DeviceGray", StringComparison.Ordinal));
        Assert.Equal(profile, StreamData(pdf, ProfileOf(image)));
        if (colourType is 4 or 6)
        {
            var mask = Regex.Match(image, "/SMask (\\d+) 0 R");
            Assert.True(mask.Success, image);
            Assert.Contains("/ColorSpace /DeviceGray", pdf.ObjectText(int.Parse(mask.Groups[1].Value, CultureInfo.InvariantCulture)), StringComparison.Ordinal);
            Assert.Contains("/Group <</Type /Group /S /Transparency /CS /DeviceRGB>>", pdf.Text, StringComparison.Ordinal);
        }
        else
        {
            Assert.Single(images);
        }
    }

    [Fact]
    public void APalettePngIndexesItsProfile()
    {
        var png = new TestPngBuilder(4, 4, 3, 8).Palette((0, 0, 0), (255, 0, 0), (0, 255, 0), (0, 0, 255)).Build();

        var pdf = Pdf(ProfiledImages.Png(png, TestProfiles.DisplayP3V4));

        var space = Regex.Match(Images(pdf).Single(), "/ColorSpace \\[/Indexed \\[/ICCBased (\\d+) 0 R\\] 3 <([0-9A-Fa-f]+)>\\]");
        Assert.True(space.Success, Images(pdf).Single());
        Assert.Equal(TestProfiles.DisplayP3V4, StreamData(pdf, int.Parse(space.Groups[1].Value, CultureInfo.InvariantCulture)));
        Assert.Equal("000000ff000000ff000000ff", space.Groups[2].Value, ignoreCase: true);
    }

    [Fact]
    public void NoIntentIsWritten()
    {
        var pdf = Pdf(
            ProfiledImages.Jpeg(Jpeg(3), TestProfiles.DisplayP3V4),
            ProfiledImages.Png(new TestPngBuilder(4, 4, 2, 8).Build(), TestProfiles.DisplayP3V2));

        Assert.Equal(2, Regex.Matches(pdf.Text, "/ICCBased").Count);
        Assert.DoesNotContain("/Intent", pdf.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ImagesThatShareAProfileShareItsStream()
    {
        var pdf = Pdf(
            ProfiledImages.Jpeg(Jpeg(3, scan: 1), TestProfiles.DisplayP3V4),
            ProfiledImages.Jpeg(Jpeg(3, scan: 2), TestProfiles.DisplayP3V4),
            ProfiledImages.Png(new TestPngBuilder(4, 4, 0, 8).Build(), TestProfiles.Grey));

        var images = Images(pdf);
        Assert.Equal(3, images.Count);
        Assert.Equal(2, Regex.Matches(pdf.Text, "/Alternate").Count);
        Assert.Equal(ProfileOf(images[0]), ProfileOf(images[1]));
        Assert.NotEqual(ProfileOf(images[0]), ProfileOf(images[2]));
    }

    [Fact]
    public void AProfileIsCompressedAtTheDocumentsLevel()
    {
        var pdf = Pdf(compress: true, ProfiledImages.Jpeg(Jpeg(3), TestProfiles.DisplayP3V4));

        var number = ProfileOf(Images(pdf).Single());
        Assert.Contains("/Filter /FlateDecode", pdf.ObjectText(number), StringComparison.Ordinal);
        using var inflater = new ZLibStream(new MemoryStream(StreamData(pdf, number)), CompressionMode.Decompress);
        using var inflated = new MemoryStream();
        inflater.CopyTo(inflated);
        Assert.Equal(TestProfiles.DisplayP3V4, inflated.ToArray());
    }

    [Fact]
    public void AnImageWhoseProfileIsIgnoredIsWrittenAsWithout()
    {
        var damaged = TestProfiles.DisplayP3V2;
        damaged[36] = (byte)'x';
        var jpeg = Jpeg(3);
        var png = new TestPngBuilder(4, 4, 2, 8).Build();

        var with = Pdf(ProfiledImages.Jpeg(jpeg, damaged), ProfiledImages.Png(png, damaged));
        var without = Pdf(jpeg, png);

        Assert.Equal(without.Text, with.Text);
    }

    // A profile without the tags that draw its colours is ignored (spec IC-06), and its image written as in 0.11.0.
    [Fact]
    public void AnImageWhoseProfileLacksATagIsWrittenAsWithout()
    {
        var lacking = TestProfiles.RenameTag(TestProfiles.DisplayP3V2, "bTRC", "bTRX");
        var jpeg = Jpeg(3);
        var png = new TestPngBuilder(4, 4, 2, 8).Build();

        var with = Pdf(ProfiledImages.Jpeg(jpeg, lacking), ProfiledImages.Png(png, lacking));
        var without = Pdf(jpeg, png);

        Assert.Equal(without.Text, with.Text);
    }

    // A PNG with a second iCCP chunk keeps its first profile, and the second is reported (IC-01, IC-05): a profile used
    // and one ignored come together.
    [Fact]
    public void ASecondProfileIsReportedAndTheFirstIsUsed()
    {
        var png = new TestPngBuilder(4, 4, 2, 8).Build();
        var twice = ProfiledImages.Png(ProfiledImages.Png(png, TestProfiles.DisplayP3V4), TestProfiles.DisplayP3V2);
        var diagnostics = new List<Diagnostic>();

        var pdf = PdfFileStructure.Parse(Maviray.Pdf.Document.Create(d =>
        {
            d.Settings(settings => settings.Deterministic().Compression(CompressionLevel.NoCompression).OnDiagnostic(diagnostics.Add));
            d.Page(page => page.Content().Image(twice));
        }).ToBytes());

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticKind.ColorProfileIgnored, diagnostic.Kind);
        Assert.Equal(1, diagnostic.PageNumber);
        Assert.Equal("Page 1 > Content > Image", diagnostic.ElementPath);
        Assert.Equal("The PNG of 4 \u00D7 4 pixels has a colour profile that is ignored: it has a second iCCP chunk.", diagnostic.Message);
        Assert.Equal(TestProfiles.DisplayP3V2, StreamData(pdf, ProfileOf(Images(pdf).Single())));
    }

    [Fact]
    public void PopplerFindsTheProfiles()
    {
        // Large enough that pdfimages gives whole pixels per inch.
        var palette = new TestPngBuilder(100, 100, 3, 8).Palette((0, 0, 0), (255, 255, 255)).Build();
        var path = GeneratedFiles.Save(Document(
            compress: true,
            objectStreams: false,
            ProfiledImages.Jpeg(TestImages.Bytes("rgb.jpg"), TestProfiles.DisplayP3V4),
            ProfiledImages.Png(new TestPngBuilder(100, 100, 2, 8).Build(), TestProfiles.DisplayP3V2),
            ProfiledImages.Png(palette, TestProfiles.DisplayP3V2)).ToBytes());

        Qpdf.Check(path);
        Assert.Equal(["icc", "icc", "index"], Poppler.ListImages(path).Select(image => image.Color));
    }

    [Fact]
    public void ProfilesStayAtTheTopLevelWithObjectStreams()
    {
        var path = GeneratedFiles.Save(Document(
            compress: true,
            objectStreams: true,
            ProfiledImages.Jpeg(TestImages.Bytes("rgb.jpg"), TestProfiles.DisplayP3V4),
            ProfiledImages.Png(new TestPngBuilder(4, 4, 0, 8).Build(), TestProfiles.Grey)).ToBytes());

        Qpdf.Check(path);
        var places = Qpdf.CrossReference(path);
        var profiles = Qpdf.StreamObjects(path).Where(number => Qpdf.Stream(path, number).Dictionary.TryGetProperty("/Alternate", out _)).ToList();
        Assert.Equal(2, profiles.Count);
        Assert.All(profiles, number => Assert.True(places[number] is { Offset: not null, Stream: null }, $"Object {number} is in an object stream."));
    }

    // A JPEG of 16 x 8 pixels with the components given, whose data isn't decoded by these tests.
    private static byte[] Jpeg(int components, byte scan = 1, byte[]? ids = null) =>
        new TestJpegBuilder().Tables().Frame(16, 8, components, ids: ids).Scan(scan, 2, 3).End().Build();

    // A deterministic document with each image on a page of its own, read back.
    private static PdfFileStructure Pdf(params byte[][] images) => Pdf(compress: false, images);

    private static PdfFileStructure Pdf(bool compress, params byte[][] images) =>
        PdfFileStructure.Parse(Document(compress, objectStreams: false, images).ToBytes());

    private static Document Document(bool compress, bool objectStreams, params byte[][] images) =>
        Maviray.Pdf.Document.Create(d =>
        {
            d.Settings(settings =>
            {
                settings.Deterministic().ObjectStreams(objectStreams);
                if (!compress)
                {
                    settings.Compression(CompressionLevel.NoCompression);
                }
            });
            foreach (var image in images)
            {
                d.Page(page => page.Content().Image(image));
            }
        });

    // The texts of the image objects, in object order.
    private static List<string> Images(PdfFileStructure pdf) =>
        [.. Enumerable.Range(1, pdf.Offsets.Count - 1).Select(pdf.ObjectText).Where(text => text.Contains("/Subtype /Image", StringComparison.Ordinal))];

    // The object of the ICCBased stream an image's colour space names.
    private static int ProfileOf(string image)
    {
        var space = Regex.Match(image, "/ICCBased (\\d+) 0 R");
        Assert.True(space.Success, image);
        return int.Parse(space.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    // A stream object's data, as it is stored.
    private static byte[] StreamData(PdfFileStructure pdf, int number)
    {
        var text = pdf.ObjectText(number);
        var start = text.IndexOf(">>\nstream\n", StringComparison.Ordinal) + ">>\nstream\n".Length;
        var end = text.LastIndexOf("\nendstream", StringComparison.Ordinal);
        return Encoding.Latin1.GetBytes(text[start..end]);
    }
}
