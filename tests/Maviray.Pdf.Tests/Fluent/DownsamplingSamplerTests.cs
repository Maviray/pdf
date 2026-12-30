using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The downsampling sampler of RG-02 (P4 image downsampling spec; P4.9 plan, rulings 1 to 4), on two A4 pages with margins
// of 36, written with DownsampleImages(150). Page 1 draws one landscape from fourteen files, nine JPEGs and five PNGs, of
// 480 by 360 pixels or twice that each way, each scaled down. Page 2 draws the rules: one file at two sizes, scaled once
// and kept, one within 1.5 times the resolution, one inside a scale, and one that is smaller as it is. Each scaled image is
// compared with an exact area average of its file, which the gate's own script makes: a reference that doesn't come from
// the library.
public sealed class DownsamplingSamplerTests
{
    private const int Margin = 36;
    private const double Resolution = 150;

    // The landscape at 120 points wide needs 250 by 188 pixels at 150 pixels an inch.
    private const int Longer = 250;
    private const int Shorter = 188;

    // How far poppler's render of the PDF/A-2b version may be from the sampler's: it converts an image with a profile to the
    // file's output intent, which rounds otherwise than its own sRGB does. The image sampler's tolerance.
    private const int RendersDiffer = 3;

    private const string Title = "Downsampling sampler";
    private const string Intro = "One picture in many kinds of file, each scaled down to 150 pixels an inch.";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly Color Ink = Color.FromHex("#1F2937");
    private static readonly Color Tint = Color.FromHex("#FDE68A");

    // Each with the greatest mean difference from the exact average that check 4 allows, and the greatest of a sample.
    private static readonly SampledImage[] Jpegs =
    [
        new("jpeg-420.jpg", "RGB, with chroma at 4:2:0", DownsamplingImages.Jpeg("420"), "rgb", 3, 8, 3.1, 115),
        new("jpeg-444.jpg", "RGB at 4:4:4", DownsamplingImages.Jpeg("444"), "rgb", 3, 8, 2.35, 55),
        new("jpeg-progressive.jpg", "Progressive", DownsamplingImages.Jpeg("progressive"), "rgb", 3, 8, 3.1, 115),
        new("jpeg-extended.jpg", "Extended", DownsamplingImages.ExtendedJpeg(), "rgb", 3, 8, 2.35, 55),
        new("jpeg-restarts.jpg", "4:2:2, with restart intervals", DownsamplingImages.Jpeg("restarts"), "rgb", 3, 8, 2.75, 110),
        new("jpeg-grey.jpg", "Grey", DownsamplingImages.Jpeg("grey"), "gray", 1, 8, 1.55, 25),
        new("jpeg-cmyk.jpg", "CMYK, with a press profile",
            ProfiledImages.Jpeg(DownsamplingImages.Jpeg("cmyk"), TestProfiles.Cmyk), "icc", 4, 8, 1.0, 30),
        new("jpeg-p3.jpg", "In Display P3",
            ProfiledImages.Jpeg(DownsamplingImages.Jpeg("444"), TestProfiles.DisplayP3V4), "icc", 3, 8, 2.35, 55),
        new("jpeg-orientation-6.jpg", "Turned, by orientation 6",
            DownsamplingImages.Jpeg("orientation-6"), "rgb", 3, 8, 3.1, 125, Turned: true),
    ];

    private static readonly SampledImage[] Pngs =
    [
        new("png-rgb.png", "RGB", DownsamplingImages.RgbPng(), "rgb", 3, 8, 0, 0),
        new("png-alpha.png", "RGB with an alpha channel", DownsamplingImages.AlphaPng(), "rgb", 3, 8, 0, 0, Mask: true),
        new("png-palette.png", "A palette with tRNS", DownsamplingImages.PalettePng(), "rgb", 3, 8, 0, 0, Mask: true),
        new("png-grey16.png", "Grey at 16 bits", DownsamplingImages.DeepGreyPng(), "gray", 1, 16, 0, 0),
        new("png-1bit.png", "Grey at 1 bit", DownsamplingImages.BlackAndWhitePng(), "gray", 1, 8, 0, 0),
    ];

    // Page 2's images: the four JPEGs are copies of the 4:2:0 file, each its own file.
    private static readonly SampledImage TwoSizes = new(
        "two-sizes.jpg", "One file at two sizes, written once at the larger", DownsamplingImages.Copy("two sizes"), "rgb", 3, 8, 3.1, 115);

    private static readonly SampledImage OneNear = new(
        "one-near.jpg", "One file at two sizes, kept as it is for the larger", DownsamplingImages.Copy("one near"), "rgb", 3, 8, Kept: true);

    private static readonly SampledImage Near = new(
        "near.jpg", "Within 1.5 times the resolution, kept as it is", DownsamplingImages.Copy("near"), "rgb", 3, 8, Kept: true);

    private static readonly SampledImage Scaled = new(
        "in-a-scale.jpg", "Inside a scale of 0.5", DownsamplingImages.Copy("in a scale"), "rgb", 3, 8, 3.1, 115);

    private static readonly SampledImage Flat = new(
        "flat.png", "Two flat colours, smaller as they are", DownsamplingImages.FlatPng(), "index", 1, 1, Kept: true);

    // Every draw, page by page, in order: a file drawn at two sizes is two.
    private static readonly SampledImage[][] Draws = [[.. Jpegs, .. Pngs], [TwoSizes, TwoSizes, OneNear, OneNear, Near, Scaled, Flat]];

    // Each page's source strings, in order (check 5).
    private static readonly string[][] Strings =
    [
        [
            Title, Intro, "JPEGs", .. Jpegs.Select(image => image.Label), "PNGs", .. Pngs.Select(image => image.Label),
            "Downsampling sampler, page 1",
        ],
        [TwoSizes.Label, OneNear.Label, Near.Label, Scaled.Label, Flat.Label, "Downsampling sampler, page 2"],
    ];

    [Fact]
    public void TheDownsamplingSamplerPassesItsChecks()
    {
        var diagnostics = new List<Diagnostic>();
        var bytes = Sampler(diagnostics.Add).ToBytes();
        var path = GeneratedFiles.Save(bytes);

        // Each page's source strings, one to a line, and a blank line between the pages, for the viewer check's copy test.
        GeneratedFiles.SaveAs(
            Encoding.UTF8.GetBytes(string.Join('\n', Strings.Select(page => string.Concat(page.Select(line => line + "\n"))))),
            ".txt");

        // 1. The file, and the same without the setting, which is larger.
        CheckFile(path, bytes, diagnostics);
        Assert.Equal(bytes, Sampler().ToBytes());
        var without = Sampler(downsample: false).ToBytes();
        Qpdf.Check(GeneratedFiles.SaveAs(without, "-without.pdf"));
        Assert.InRange(bytes.Length, 1, without.Length - 1);

        // 2. The images.
        var images = CheckImageList(path);

        // 3. The profiles, and the CMYK JPEG's /Decode.
        CheckProfiles(path, images);

        // 4. The samples.
        var recorded = new StringBuilder();
        foreach (var (image, report) in images.DistinctBy(pair => pair.Report.Object))
        {
            CheckSamples(path, image, report, recorded);
        }

        GeneratedFiles.SaveAs(Encoding.UTF8.GetBytes(recorded.ToString()), ".differences.txt");

        // 5. The copy-out.
        CheckCopyOut(path);

        // 6. The renders against the approved ones (VR-01).
        Renders.Check(path, "downsampling-sampler", Renderer.Poppler, Renderer.Pdfium);
    }

    // The same document as PDF/A-2b: the same images, byte for byte, and pages that render the same, by PDFium pixel for
    // pixel and by poppler within a rounding. So what the sampler's checks and its approved renders say holds for it too.
    [Fact]
    public void ItsPdfA2bVersionPassesItsChecks()
    {
        var diagnostics = new List<Diagnostic>();
        var bytes = Sampler(diagnostics.Add, PdfConformance.PdfA2b).ToBytes();
        var path = GeneratedFiles.Save(bytes);
        var plain = GeneratedFiles.SaveAs(Sampler().ToBytes(), "-plain.pdf");

        VeraPdf.Check(path, "2b");
        CheckFile(path, bytes, diagnostics);
        Assert.Equal(bytes, Sampler(conformance: PdfConformance.PdfA2b).ToBytes());
        Assert.InRange(bytes.Length, 1, Sampler(conformance: PdfConformance.PdfA2b, downsample: false).ToBytes().Length - 1);

        var images = CheckImageList(path);
        CheckProfiles(path, images);
        foreach (var (image, expected) in Poppler.ListImages(path).Zip(Poppler.ListImages(plain)).DistinctBy(pair => pair.First.Object))
        {
            Assert.Equal(Qpdf.Stream(plain, expected.Object).RawData, Qpdf.Stream(path, image.Object).RawData);
        }

        CheckCopyOut(path);
        for (var page = 1; page <= Draws.Length; page++)
        {
            var poppler = Poppler.RenderPage(path, page, Renders.Resolution);
            Assert.InRange(LargestDifference(poppler, Poppler.RenderPage(plain, page, Renders.Resolution)), 0, RendersDiffer);

            var pdfium = Pdfium.RenderPage(path, page, Renders.Resolution);
            Assert.True(pdfium.IsSameAs(Pdfium.RenderPage(plain, page, Renders.Resolution)), $"PDFium renders page {page} otherwise.");
        }
    }

    [Fact]
    public void TheDownsamplingSamplerWithObjectStreamsPassesItsChecks() => CheckWithObjectStreams(PdfConformance.None, null);

    [Fact]
    public void ItsPdfA2bVersionWithObjectStreamsPassesVeraPdf() => CheckWithObjectStreams(PdfConformance.PdfA2b, "2b");

    private static void CheckWithObjectStreams(
        PdfConformance conformance, string? veraPdfFlavour, [CallerMemberName] string name = "")
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler(conformance: conformance).ToBytes(), "-without.pdf", name: name);
        var packed = Sampler(conformance: conformance, objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium], veraPdfFlavour, name: name);
        Assert.Equal(packed, Sampler(conformance: conformance, objectStreams: true).ToBytes());
    }

    // 1.
    private static void CheckFile(string path, byte[] bytes, List<Diagnostic> diagnostics)
    {
        Qpdf.Check(path);
        Assert.Equal(Draws.Length.ToString(CultureInfo.InvariantCulture), Poppler.Info(path)["Pages"]);
        Assert.Empty(diagnostics);
    }

    // 2. What pdfimages lists for each draw, and each image's soft mask after it. A file drawn twice is one object.
    private static List<(SampledImage Image, PdfImageReport Report)> CheckImageList(string path)
    {
        var reports = Poppler.ListImages(path);
        Assert.Equal(
            Draws.SelectMany((draws, i) => draws.SelectMany(image => image.Listed(i + 1))),
            reports.Select(report => (
                report.Page, report.Type, report.Width, report.Height,
                report.Color, report.Components, report.BitsPerComponent, report.Encoding)));

        var images = Draws.SelectMany(draws => draws).Zip(reports.Where(report => report.Type == "image")).ToList();
        Assert.All(images.GroupBy(pair => pair.First), draws => Assert.Single(draws.Select(pair => pair.Second.Object).Distinct()));
        Assert.Equal(images.Select(pair => pair.First).Distinct().Count(), images.Select(pair => pair.Second.Object).Distinct().Count());
        return images;
    }

    // 3. A scaled image keeps its file's profile, byte for byte, and a CMYK JPEG is still stored inverted.
    private static void CheckProfiles(string path, List<(SampledImage Image, PdfImageReport Report)> images)
    {
        foreach (var (name, profile) in new[] { ("jpeg-cmyk.jpg", TestProfiles.Cmyk), ("jpeg-p3.jpg", TestProfiles.DisplayP3V4) })
        {
            var dictionary = Qpdf.Stream(path, images.Single(pair => pair.Image.Name == name).Report.Object).Dictionary;
            Assert.Equal(profile, Qpdf.DecodedData(path, ObjectOf(dictionary.GetProperty("/ColorSpace")[1].GetString()!)));
            Assert.Equal(name == "jpeg-cmyk.jpg", dictionary.TryGetProperty("/Decode", out var decode));
            if (name == "jpeg-cmyk.jpg")
            {
                Assert.Equal([1, 0, 1, 0, 1, 0, 1, 0], decode.EnumerateArray().Select(value => value.GetInt32()));
            }
        }
    }

    // 4. A kept image holds its file's data. A scaled one is compared with the exact average of its file: a PNG's samples
    // are its very samples, and a JPEG's, as Pillow decodes them, differ by its compression.
    private static void CheckSamples(string path, SampledImage image, PdfImageReport report, StringBuilder recorded)
    {
        var (dictionary, data) = Qpdf.Stream(path, report.Object);
        if (image.Kept)
        {
            var kept = image.IsPng ? data.AsSpan().SequenceEqual(Idat(image.Bytes)) : data.AsSpan().EndsWith(FromTheTables(image.Bytes));
            Assert.True(kept, $"{image.Name} isn't kept as it is.");
            return;
        }

        var file = GeneratedFiles.SaveAs(image.Bytes, "." + image.Name, name: "Sampler");
        var expected = Pillow.AreaAverage(file, report.Width, report.Height);
        byte[] actual;
        if (image.IsPng)
        {
            actual = Qpdf.DecodedData(path, report.Object);
            if (image.Mask)
            {
                var alphas = Qpdf.DecodedData(path, ObjectOf(dictionary.GetProperty("/SMask").GetString()!));
                actual = [.. alphas.SelectMany((alpha, i) => actual[(3 * i)..(3 * (i + 1))].Append(alpha))];

                // Nobody sees the colours under an alpha of 0, which the library fills in (IM-13).
                for (var i = 0; i < actual.Length; i += 4)
                {
                    if (expected.Samples[i + 3] == 0 && actual[i + 3] == 0)
                    {
                        expected.Samples.AsSpan(i, 3).CopyTo(actual.AsSpan(i));
                    }
                }
            }
        }
        else
        {
            var scaled = Pillow.ReadRaw(GeneratedFiles.SaveAs(data, ".scaled-" + image.Name, name: "Sampler"));
            Assert.Equal((expected.Mode, expected.Width, expected.Height), (scaled.Mode, scaled.Width, scaled.Height));
            actual = scaled.Samples;
        }

        Assert.Equal(expected.Samples.Length, actual.Length);
        var differences = expected.Samples.Zip(actual, (one, other) => Math.Abs(one - other)).ToList();
        var (mean, largest) = (differences.Average(), differences.Max());
        var figures = string.Create(CultureInfo.InvariantCulture, $"{image.Name} {largest} {mean:0.000}");
        recorded.Append(figures).Append('\n');
        Assert.True(mean <= image.Mean && largest <= image.Largest, $"The greatest and the mean difference from the exact average: {figures}.");
    }

    // 5. Each page's source strings, joined with spaces, as poppler and PDFium copy the page, white space made one space.
    private static void CheckCopyOut(string path)
    {
        for (var page = 1; page <= Strings.Length; page++)
        {
            var expected = string.Join(' ', Strings[page - 1]);
            Assert.Equal(expected, Normalised(Poppler.ExtractRawText(path, page)));
            Assert.Equal(expected, Normalised(Pdfium.Text(path, page)));
        }
    }

    private static Document Sampler(
        Action<Diagnostic>? diagnostics = null,
        PdfConformance conformance = PdfConformance.None,
        bool objectStreams = false,
        bool downsample = true) =>
        Document.Create(document =>
        {
            document.Settings(settings =>
            {
                settings.Fonts(Fonts).Deterministic().ObjectStreams(objectStreams).Conformance(conformance);
                settings.OnDiagnostic(diagnostics ?? (_ => { }));
                if (downsample)
                {
                    settings.DownsampleImages(Resolution);
                }
            });
            document.Metadata(metadata => metadata.Language("en-GB").Title(Title));
            document.Page(page =>
            {
                page.Size(PageSize.A4).Margin(Margin);
                page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10).LineHeight(1.25).FontColor(Ink));
                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Downsampling sampler, page ");
                    text.PageNumber();
                });
                page.Content().Column(column =>
                {
                    column.Spacing(8);
                    column.Item().Text(Title).FontSize(20).Bold();
                    column.Item().Text(Intro);
                    Grid(column, "JPEGs", Jpegs);
                    Grid(column, "PNGs", Pngs);
                    column.Item().PageBreak();

                    // The larger first, then last: neither the first draw's size alone nor the last's is enough.
                    AtTwoSizes(column, TwoSizes, 120, 60);
                    AtTwoSizes(column, OneNear, 60, 168);
                    Heading(column, Near.Label);
                    column.Item().Width(168).Image(Near.Bytes);
                    Heading(column, Scaled.Label);
                    column.Item().Scale(0.5).Width(240).Image(Scaled.Bytes);
                    Heading(column, Flat.Label);
                    column.Item().Width(72).Image(Flat.Bytes);
                });
            });
        });

    private static void Grid(ColumnBuilder column, string title, SampledImage[] images)
    {
        Heading(column, title);
        foreach (var line in images.Chunk(4))
        {
            column.Item().Row(row =>
            {
                row.Spacing(14);
                foreach (var image in line)
                {
                    row.Fixed(120).Column(cell =>
                    {
                        cell.Item().Background(Tint).Image(image.Bytes);
                        cell.Item().Text(image.Label).FontSize(8);
                    });
                }
            });
        }
    }

    private static void AtTwoSizes(ColumnBuilder column, SampledImage image, double first, double second)
    {
        Heading(column, image.Label);
        column.Item().Row(row =>
        {
            row.Spacing(12);
            row.Fixed(first).Image(image.Bytes);
            row.Fixed(second).Image(image.Bytes);
        });
    }

    private static void Heading(ColumnBuilder column, string title) => column.Item().PaddingTop(4).Text(title).FontSize(12).Bold();

    // A PNG's compressed samples: the data of its IDAT chunks, joined.
    private static byte[] Idat(byte[] png)
    {
        var data = new List<byte>();
        for (var at = 8; at < png.Length;)
        {
            var length = (png[at] << 24) | (png[at + 1] << 16) | (png[at + 2] << 8) | png[at + 3];
            if (png.AsSpan(at + 4, 4).SequenceEqual("IDAT"u8))
            {
                data.AddRange(png.AsSpan(at + 8, length));
            }

            at += 12 + length;
        }

        return [.. data];
    }

    // A JPEG from its first quantizer table on: what is left when a file's comments and metadata are taken out.
    private static ReadOnlySpan<byte> FromTheTables(byte[] jpeg) =>
        jpeg.AsSpan(jpeg.AsSpan().IndexOf((ReadOnlySpan<byte>)[0xFF, 0xDB]));

    private static int LargestDifference(PpmImage one, PpmImage other)
    {
        Assert.Equal((one.Width, one.Height), (other.Width, other.Height));
        var largest = 0;
        for (var y = 0; y < one.Height; y++)
        {
            for (var x = 0; x < one.Width; x++)
            {
                var (a, b) = (one.GetPixel(x, y), other.GetPixel(x, y));
                largest = Math.Max(largest, Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B))));
            }
        }

        return largest;
    }

    private static int ObjectOf(string reference) => int.Parse(reference.Split(' ')[0], CultureInfo.InvariantCulture);

    private static string Normalised(string text) => Regex.Replace(text, "\\s+", " ").Trim();

    // An image of the sampler: its file name, label and bytes; what pdfimages lists for it; the greatest differences from
    // the exact average that check 4 allows; and whether it has a soft mask, is stored turned, or is kept as it is.
    private sealed record SampledImage(
        string Name, string Label, byte[] Bytes, string Color, int Components, int Bits,
        double Mean = 0, int Largest = 0, bool Mask = false, bool Turned = false, bool Kept = false)
    {
        public bool IsPng => Name.EndsWith(".png", StringComparison.Ordinal);

        // What pdfimages lists for one draw on the page given: the image, and its soft mask if it has one.
        public IEnumerable<(int, string, int, int, string, int, int, string)> Listed(int page)
        {
            var (width, height) = this switch
            {
                { Kept: true, IsPng: true } => (240, 160),
                { Kept: true } => (DownsamplingImages.Width, DownsamplingImages.Height),
                { Turned: true } => (Shorter, Longer),
                _ => (Longer, Shorter),
            };
            yield return (page, "image", width, height, Color, Components, Bits, IsPng ? "image" : "jpeg");
            if (Mask)
            {
                yield return (page, "smask", width, height, "gray", 1, 8, "image");
            }
        }
    }
}
