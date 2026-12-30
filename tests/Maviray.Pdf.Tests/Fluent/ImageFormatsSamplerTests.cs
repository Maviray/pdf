using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The image formats sampler of RG-02 (P4 image formats spec; P4.15 plan, rulings 2 to 5), on two A4 pages with margins of
// 36. Page 1 draws one landscape of 320 by 240 pixels from twenty files, five WebPs, two GIFs, five BMPs and eight TIFFs.
// Page 2 draws a scan of three pages in fax compression. Each image stored without loss is compared with its file, sample
// for sample, as the test script reads it, and each lossy one within a tolerance, so no reference comes from the library.
public sealed class ImageFormatsSamplerTests
{
    private const int Margin = 36;
    private const int Drawn = 96;
    private const double Resolution = 150;

    // How far poppler's render of the PDF/A-2b version may be from the sampler's: it converts an image with a profile to the
    // file's output intent, which rounds otherwise than its own sRGB does. The image sampler's tolerance.
    private const int RendersDiffer = 3;

    private const string Title = "Image formats sampler";
    private const string Intro = "One picture of 320 by 240 pixels in twenty kinds of file, and a scan of three pages.";
    private const string ScanTitle = "A scan of three pages";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly Color Ink = Color.FromHex("#1F2937");
    private static readonly Color Tint = Color.FromHex("#FDE68A");

    // The forms that an image takes: without loss as RGB or as a palette, and as a JPEG with the greatest mean difference from
    // its file that check 4 allows, and the greatest of a sample.
    private static readonly Form Rgb = new("rgb", 3, 8, "image");
    private static readonly Form Palette = new("index", 1, 8, "image");
    private static readonly Form DeepGrey = new("gray", 1, 16, "image");
    private static readonly Form Cmyk = new("icc", 4, 8, "image");
    private static readonly Form Fax = new("gray", 1, 1, "ccitt");

    private static readonly SampledImage[] WebPs =
    [
        new("lossy.webp", "Lossy", Jpeg(1.65, 26), Rgb with { Mean = 0.25, Largest = 2 }, Jpeg(3.1, 82)),
        new("lossy-alpha.webp", "Lossy, with an alpha channel",
            Jpeg(1.85, 32), Rgb with { Mean = 0.25, Largest = 2 }, Jpeg(3.5, 82), Mask: true),
        new("lossy-turned.webp", "In Display P3, turned by orientation 6",
            Jpeg(1.65, 26, "icc"), Rgb with { Color = "icc", Mean = 0.25, Largest = 2 }, Jpeg(3.1, 82, "icc"), IsTurned: true),
        new("lossless-alpha.webp", "Lossless, with an alpha channel", Rgb, Scaled: Rgb, Mask: true),
        new("frames.webp", "An animation, by its first frame", Rgb, Mask: true),
    ];

    private static readonly SampledImage[] Gifs =
    [
        new("interlaced.gif", "Transparent and interlaced", Palette, Scaled: Rgb, Mask: true),
        new("frame.gif", "A first frame smaller than its canvas", Palette, Mask: true),
    ];

    private static readonly SampledImage[] Bmps =
    [
        new("24.bmp", "24 bits", Rgb, Scaled: Rgb),
        new("32.bmp", "32 bits, with an alpha channel", Rgb, Scaled: Rgb, Mask: true),
        new("16.bmp", "16 bits, by masks of 5, 6 and 5", Rgb),
        new("palette.bmp", "A palette of 8 bits", Palette),
        new("rle8.bmp", "Run lengths, RLE8", Palette),
    ];

    private static readonly SampledImage[] Tiffs =
    [
        new("lzw.tif", "RGB in LZW, with the predictor", Rgb, Scaled: Rgb),
        new("grey16.tif", "Grey at 16 bits, in Deflate", DeepGrey, Scaled: DeepGrey),
        new("palette.tif", "A palette, in PackBits", Palette),
        new("alpha.tif", "RGB with an alpha channel, uncompressed", Rgb, Scaled: Rgb, Mask: true),
        new("jpeg.tif", "JPEG in one strip", Jpeg(0, 0), Jpeg(0, 0), Jpeg(2.6, 47)),
        new("jpeg-strips.tif", "JPEG in several strips", Jpeg(0, 0), Jpeg(0, 0), Jpeg(2.6, 47)),
        new("jpeg-tiles.tif", "JPEG in tiles", Jpeg(2.15, 64), Rgb with { Mean = 0.07, Largest = 3 }, Jpeg(3.1, 84)),
        new("cmyk.tif", "CMYK, with a press profile", Cmyk, Scaled: Cmyk),
    ];

    // The scan's pages, each a page of one file.
    private static readonly SampledImage[] Scans =
    [
        new("scan.tif", "Page 1, Group 4 in one strip", Fax, Page: 1),
        new("scan.tif", "Page 2, Group 4 in several strips", Fax, Page: 2),
        new("scan.tif", "Page 3, Group 3", Fax, Scaled: new Form("gray", 1, 8, "image"), Page: 3),
    ];

    private static readonly SampledImage[][] Draws = [[.. WebPs, .. Gifs, .. Bmps, .. Tiffs], Scans];

    // The lossy images, which the ExactPixels document draws: those that would otherwise be a JPEG.
    private static readonly SampledImage[][] Lossy = [[.. Draws[0].Where(image => image.Exact is not null)]];

    // Each page's source strings, in order (check 5).
    private static readonly string[][] Strings =
    [
        [
            Title, Intro, "WebP", .. Labels(WebPs), "GIF", .. Labels(Gifs), "BMP", .. Labels(Bmps), "TIFF", .. Labels(Tiffs),
            "Image formats sampler, page 1",
        ],
        [ScanTitle, .. Labels(Scans), "Image formats sampler, page 2"],
    ];

    [Fact]
    public void TheImageFormatsSamplerPassesItsChecks()
    {
        var diagnostics = new List<Diagnostic>();
        var bytes = Sampler(diagnostics.Add).ToBytes();
        var path = GeneratedFiles.Save(bytes);

        // Each page's source strings, one to a line, and a blank line between the pages, for the viewer check's copy test.
        GeneratedFiles.SaveAs(
            Encoding.UTF8.GetBytes(string.Join('\n', Strings.Select(page => string.Concat(page.Select(line => line + "\n"))))),
            ".txt");

        // 1. The file.
        CheckFile(path, bytes, Draws.Length, diagnostics);
        Assert.Equal(bytes, Sampler().ToBytes());

        // 2. The images, and 3. their profiles.
        var images = CheckImages(path, Draws, image => image.Plain, isScaled: false);
        CheckProfiles(path, images);

        // 4. The samples, and the data that goes in unchanged.
        CheckSamples(path, images, image => Pillow.Samples(image.Saved, image.Page));
        CheckHiddenColours(path, images);
        CheckKeptData(path, images);

        // 5. The copy-out.
        CheckCopyOut(path);

        // 6. The renders against the approved ones (VR-01).
        Renders.Check(path, "image-formats-sampler", Renderer.Poppler, Renderer.Pdfium);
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
        CheckFile(path, bytes, Draws.Length, diagnostics);
        Assert.Equal(bytes, Sampler(conformance: PdfConformance.PdfA2b).ToBytes());

        CheckProfiles(path, CheckImages(path, Draws, image => image.Plain, isScaled: false));
        foreach (var (image, expected) in Poppler.ListImages(path).Zip(Poppler.ListImages(plain)))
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

    // The lossy images with ExactPixels: nearer to their files, and the TIFFs' JPEG data still unchanged where it was.
    [Fact]
    public void ItsLossyImagesAreExactWithExactPixels()
    {
        Document Exact(Action<Diagnostic>? handler = null) =>
            Sampler(handler, configure: settings => settings.ExactPixels(), lossyOnly: true);

        var diagnostics = new List<Diagnostic>();
        var bytes = Exact(diagnostics.Add).ToBytes();
        var path = GeneratedFiles.Save(bytes);

        CheckFile(path, bytes, Lossy.Length, diagnostics);
        Assert.Equal(bytes, Exact().ToBytes());
        var images = CheckImages(path, Lossy, image => image.Exact!, isScaled: false);
        CheckSamples(path, images, image => Pillow.Samples(image.Saved, image.Page));
        CheckHiddenColours(path, images);
        CheckKeptData(path, images);
    }

    // The sampler's images scaled down: compared with the exact average, or kept where they are smaller as they are.
    [Fact]
    public void ItsImagesAreScaledDownWithDownsampleImages()
    {
        Document Downsampled(Action<Diagnostic>? handler = null) =>
            Sampler(handler, configure: settings => settings.DownsampleImages(Resolution));

        var diagnostics = new List<Diagnostic>();
        var bytes = Downsampled(diagnostics.Add).ToBytes();
        var path = GeneratedFiles.Save(bytes);
        var plain = GeneratedFiles.SaveAs(Sampler().ToBytes(), "-plain.pdf");

        CheckFile(path, bytes, Draws.Length, diagnostics);
        Assert.Equal(bytes, Downsampled().ToBytes());
        Assert.InRange(bytes.Length, 1, new FileInfo(plain).Length - 1);

        var images = CheckImages(path, Draws, image => image.Scaled ?? image.Plain, isScaled: true);
        CheckSamples(path, images.Where(pair => pair.Image.Scaled is not null), image =>
            Pillow.AreaAverage(image.Saved, image.Size(isScaled: true).Width, image.Size(isScaled: true).Height, image.Page));
        var kept = images.Zip(CheckImages(plain, Draws, image => image.Plain, isScaled: false))
            .Where(pair => pair.First.Image.Scaled is null).ToList();
        Assert.Equal(8, kept.Count);
        Assert.All(kept, pair => Assert.Equal(
            Qpdf.Stream(plain, pair.Second.Report.Object).RawData, Qpdf.Stream(path, pair.First.Report.Object).RawData));
    }

    [Fact]
    public void TheImageFormatsSamplerWithObjectStreamsPassesItsChecks() => CheckWithObjectStreams(PdfConformance.None, null);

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
    private static void CheckFile(string path, byte[] bytes, int pages, List<Diagnostic> diagnostics)
    {
        Qpdf.Check(path);
        Assert.Equal(pages.ToString(CultureInfo.InvariantCulture), Poppler.Info(path)["Pages"]);
        Assert.Empty(diagnostics);
    }

    // 2. What pdfimages lists for each draw, and each image's soft mask after it. Each image is an object of its own.
    private static List<Drawing> CheckImages(string path, SampledImage[][] draws, Func<SampledImage, Form> form, bool isScaled)
    {
        var reports = Poppler.ListImages(path);
        Assert.Equal(
            draws.SelectMany((images, i) => images.SelectMany(image => image.Listed(i + 1, form(image), isScaled))),
            reports.Select(report => (
                report.Page, report.Type, report.Width, report.Height,
                report.Color, report.Components, report.BitsPerComponent, report.Encoding)));

        var images = draws.SelectMany(images => images).Zip(
            reports.Where(report => report.Type == "image"), (image, report) => new Drawing(image, form(image), report)).ToList();
        Assert.Equal(images.Count, images.Select(drawing => drawing.Report.Object).Distinct().Count());
        return images;
    }

    // 3. The files' profiles, byte for byte. A TIFF's CMYK isn't stored inverted, as a JPEG file's is.
    private static void CheckProfiles(string path, List<Drawing> images)
    {
        foreach (var (name, profile) in new[] { ("cmyk.tif", TestProfiles.Cmyk), ("lossy-turned.webp", TestProfiles.DisplayP3V4) })
        {
            var dictionary = Qpdf.Stream(path, images.Single(pair => pair.Image.Name == name).Report.Object).Dictionary;
            Assert.Equal(profile, Qpdf.DecodedData(path, ObjectOf(dictionary.GetProperty("/ColorSpace")[1].GetString()!)));
            Assert.False(dictionary.TryGetProperty("/Decode", out _));
        }
    }

    // 4. Each image's samples as the PDF holds them, against its file's. Those of an image stored without loss are the very
    // ones, and a JPEG's differ by its compression. Where an image has a soft mask, the alphas are always the file's.
    private static void CheckSamples(
        string path, IEnumerable<Drawing> images, Func<SampledImage, RawImage> reference, [CallerMemberName] string name = "")
    {
        var saved = images.Any(pair => pair.Form.Encoding == "ccitt") ? Poppler.SaveImages(path) : [];
        var recorded = new StringBuilder();
        var failed = new List<string>();
        foreach (var (image, form, report) in images)
        {
            var expected = reference(image);
            var actual = form.Encoding == "ccitt"
                ? Pillow.ReadPage(saved[^(Scans.Length - image.Page + 1)], 1).Samples
                : Samples(path, report);
            Assert.Equal((report.Width, report.Height), (expected.Width, expected.Height));
            Assert.Equal(expected.Samples.Length, actual.Length);

            // A pixel's colours, and its alpha last. Nobody sees the colours under an alpha of 0, which the library fills in.
            var channels = expected.Samples.Length / (expected.Width * expected.Height);
            var colours = image.Mask ? channels - 1 : channels;
            var (sum, count, largest, alphas) = (0L, 0L, 0, 0);
            for (var i = 0; i < actual.Length; i++)
            {
                var difference = Math.Abs(expected.Samples[i] - actual[i]);
                if (i % channels >= colours)
                {
                    alphas = Math.Max(alphas, difference);
                }
                else if (!image.Mask || expected.Samples[i - (i % channels) + colours] > 0)
                {
                    (sum, count, largest) = (sum + difference, count + 1, Math.Max(largest, difference));
                }
            }

            var mean = (double)sum / count;
            var figures = string.Create(
                CultureInfo.InvariantCulture, $"{image.Name} {image.Page}: {largest}, {mean:0.000}, alpha {alphas}");
            recorded.Append(figures).Append('\n');
            if (alphas > 0 || mean > form.Mean || largest > form.Largest)
            {
                failed.Add(figures);
            }
        }

        GeneratedFiles.SaveAs(Encoding.UTF8.GetBytes(recorded.ToString()), ".differences.txt", name: name);
        Assert.True(failed.Count == 0, $"The greatest and the mean difference, and the alphas': {string.Join("; ", failed)}.");
    }

    // 4. Beside a visible pixel, a hidden one has the colour of a visible neighbour, so that no viewer mixes another into the
    // edge as it scales the image.
    private static void CheckHiddenColours(string path, List<Drawing> images)
    {
        foreach (var (image, _, report) in images.Where(drawing => drawing.Image.Mask && drawing.Form.Encoding == "image"))
        {
            var pixels = Samples(path, report).Chunk(4).ToList();
            var edge = 0;
            for (var i = 0; i < pixels.Count; i++)
            {
                var (x, y) = (i % report.Width, i / report.Width);
                var visible = pixels[i][3] > 0
                    ? []
                    : (from row in Enumerable.Range(Math.Max(y - 1, 0), Math.Min(y + 1, report.Height - 1) - Math.Max(y - 1, 0) + 1)
                       from column in Enumerable.Range(Math.Max(x - 1, 0), Math.Min(x + 1, report.Width - 1) - Math.Max(x - 1, 0) + 1)
                       let neighbour = pixels[(row * report.Width) + column]
                       where neighbour[3] > 0
                       select neighbour[..3]).ToList();
                if (visible.Count > 0)
                {
                    edge++;
                    Assert.True(visible.Any(pixels[i][..3].SequenceEqual), $"{image.Name} has another colour at ({x}, {y}).");
                }
            }

            Assert.InRange(edge, 500, 2_000);
        }
    }

    // 4. The scans of a TIFF's JPEG data, joined where it has several strips, and a fax page's data in one strip, are the file's.
    private static void CheckKeptData(string path, List<Drawing> images)
    {
        foreach (var (image, form, report) in images)
        {
            if (form is { Encoding: "jpeg", Largest: 0 })
            {
                var strips = ScansOf(image.Bytes);
                byte[] joined = [.. strips[0].Header, .. strips[0].Data,
                    .. strips.Skip(1).SelectMany((strip, i) => (byte[])[0xFF, (byte)(0xD0 + (i % 8)), .. strip.Data])];
                var (header, data) = Assert.Single(ScansOf(Qpdf.Stream(path, report.Object).RawData));
                Assert.Equal(joined, (byte[])[.. header, .. data]);
                Assert.Equal(image.Name == "jpeg.tif" ? 1 : 5, strips.Count);
            }
            else if (form.Encoding == "ccitt")
            {
                Assert.Equal(image.Page != 2, image.Bytes.AsSpan().IndexOf(Qpdf.Stream(path, report.Object).RawData) > 0);
            }
        }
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

    // An image's samples as the PDF holds them, a palette as its colours, with its soft mask's after each pixel's. A JPEG is
    // decoded by Pillow.
    private static byte[] Samples(string path, PdfImageReport report)
    {
        var (dictionary, data) = Qpdf.Stream(path, report.Object);
        byte[] samples;
        if (report.Encoding == "jpeg")
        {
            var file = Path.Combine(Path.GetTempPath(), $"maviray-pdf-{Guid.NewGuid():N}.jpg");
            try
            {
                File.WriteAllBytes(file, data);
                samples = Pillow.ReadRaw(file).Samples;
            }
            finally
            {
                File.Delete(file);
            }
        }
        else
        {
            samples = Qpdf.DecodedData(path, report.Object);
        }

        if (report.Color == "index")
        {
            var lookup = dictionary.GetProperty("/ColorSpace")[3].GetString()!;
            Assert.StartsWith("b:", lookup, StringComparison.Ordinal);
            var palette = Convert.FromHexString(lookup[2..]);
            samples = [.. samples.SelectMany(index => palette[(3 * index)..(3 * (index + 1))])];
        }

        if (!dictionary.TryGetProperty("/SMask", out var mask))
        {
            return samples;
        }

        var alphas = Qpdf.DecodedData(path, ObjectOf(mask.GetString()!));
        var channels = samples.Length / alphas.Length;
        return [.. alphas.SelectMany((alpha, i) => samples[(channels * i)..(channels * (i + 1))].Append(alpha))];
    }

    // The scans of JPEG data, or of a TIFF that holds some: each one's header, and its data up to the marker that ends it.
    private static List<(byte[] Header, byte[] Data)> ScansOf(byte[] bytes)
    {
        var scans = new List<(byte[], byte[])>();
        for (var at = 0; bytes.AsSpan(at).IndexOf((ReadOnlySpan<byte>)[0xFF, 0xDA]) is var found and >= 0;)
        {
            var start = at + found;
            var data = start + 2 + (bytes[start + 2] << 8) + bytes[start + 3];
            at = data + bytes.AsSpan(data).IndexOf((ReadOnlySpan<byte>)[0xFF, 0xD9]);
            scans.Add((bytes[start..data], bytes[data..at]));
        }

        return scans;
    }

    private static Document Sampler(
        Action<Diagnostic>? diagnostics = null,
        PdfConformance conformance = PdfConformance.None,
        bool objectStreams = false,
        Action<SettingsBuilder>? configure = null,
        bool lossyOnly = false) =>
        Document.Create(document =>
        {
            document.Settings(settings =>
            {
                settings.Fonts(Fonts).Deterministic().ObjectStreams(objectStreams).Conformance(conformance);
                settings.OnDiagnostic(diagnostics ?? (_ => { }));
                configure?.Invoke(settings);
            });
            document.Metadata(metadata => metadata.Language("en-GB").Title(Title));
            document.Page(page =>
            {
                page.Size(PageSize.A4).Margin(Margin);
                page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10).LineHeight(1.25).FontColor(Ink));
                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Image formats sampler, page ");
                    text.PageNumber();
                });
                page.Content().Column(column =>
                {
                    column.Spacing(8);
                    column.Item().Text(Title).FontSize(20).Bold();
                    column.Item().Text(Intro);
                    if (lossyOnly)
                    {
                        Grid(column, "Lossy", Lossy[0]);
                        return;
                    }

                    Grid(column, "WebP", WebPs);
                    Grid(column, "GIF", Gifs);
                    Grid(column, "BMP", Bmps);
                    Grid(column, "TIFF", Tiffs);
                    column.Item().PageBreak();
                    Heading(column, ScanTitle);
                    column.Item().Row(row =>
                    {
                        row.Spacing(14);
                        foreach (var scan in Scans)
                        {
                            row.Fixed(165).Column(cell =>
                            {
                                cell.Item().Border(0.5, Ink).Tiff(scan.Bytes, scan.Page);
                                cell.Item().Text(scan.Label).FontSize(8);
                            });
                        }
                    });
                });
            });
        });

    private static void Grid(ColumnBuilder column, string title, SampledImage[] images)
    {
        Heading(column, title);
        foreach (var line in images.Chunk(5))
        {
            column.Item().Row(row =>
            {
                row.Spacing(10);
                foreach (var image in line)
                {
                    row.Fixed(Drawn).Column(cell =>
                    {
                        cell.Item().Background(Tint).Image(image.Bytes);
                        cell.Item().Text(image.Label).FontSize(8);
                    });
                }
            });
        }
    }

    private static void Heading(ColumnBuilder column, string title) => column.Item().PaddingTop(4).Text(title).FontSize(12).Bold();

    private static IEnumerable<string> Labels(SampledImage[] images) => images.Select(image => image.Label);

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

    private static Form Jpeg(double mean, int largest, string color = "rgb") => new(color, 3, 8, "jpeg", mean, largest);

    // How a PDF holds an image, as pdfimages lists it, and the greatest differences from its file that check 4 allows.
    private sealed record Form(string Color, int Components, int Bits, string Encoding, double Mean = 0, int Largest = 0);

    // An image of a document: how it should be held, and what pdfimages lists for it.
    private sealed record Drawing(SampledImage Image, Form Form, PdfImageReport Report);

    // An image of the sampler: its file's name and label; how it is held in the sampler, with ExactPixels where that covers it,
    // and scaled down, or null where it is kept; and whether it has a soft mask, or is stored turned.
    private sealed record SampledImage(
        string Name, string Label, Form Plain, Form? Exact = null, Form? Scaled = null,
        bool Mask = false, bool IsTurned = false, int Page = 1)
    {
        public byte[] Bytes { get; } = FormatImages.Of(Name);

        // The file, saved for Pillow, and for the viewer check to compare with.
        public string Saved => GeneratedFiles.SaveAs(Bytes, "." + Name, name: "Sampler");

        public (int Width, int Height) Size(bool isScaled) => (isScaled && Scaled is not null, Plain.Encoding, IsTurned) switch
        {
            (true, "ccitt", _) => (342, 484),
            (false, "ccitt", _) => (1240, 1754),
            (true, _, true) => (150, 200),
            (true, _, false) => (200, 150),
            (_, _, true) => (FormatImages.Height, FormatImages.Width),
            _ => (FormatImages.Width, FormatImages.Height),
        };

        // What pdfimages lists for a draw on the page given: the image, and its soft mask if it has one.
        public IEnumerable<(int, string, int, int, string, int, int, string)> Listed(int page, Form form, bool isScaled)
        {
            var (width, height) = Size(isScaled);
            yield return (page, "image", width, height, form.Color, form.Components, form.Bits, form.Encoding);
            if (Mask)
            {
                yield return (page, "smask", width, height, "gray", 1, 8, "image");
            }
        }
    }
}
