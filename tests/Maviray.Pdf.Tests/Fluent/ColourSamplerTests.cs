using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The colour sampler of RG-02 (P4 object streams, colour profiles and CMYK spec; P4.4 plan, rulings 1 to 4), on two A5
// pages with margins of 36. Page 1 paints CMYK colours: swatches, text, a span's background, an underline, a border,
// lines, a canvas's fills and stroke, and a blurred shadow. Page 2 has seven images: a JPEG in Display P3 beside the same
// JPEG without a profile, a CMYK JPEG with a press profile in three parts, grey, RGB and palette PNGs with profiles, and
// a PNG whose damaged profile is ignored. Its PDF/A-2b version is page 2 alone. Each image must be drawn as Pillow reads
// its file through the file's own profile, into sRGB: a reference that doesn't come from the writer.
public sealed class ColourSamplerTests
{
    private const int Margin = 36;

    // An image row's 32 points and the column's spacing of 8.
    private const int RowStep = 40;

    // Check 5's tolerance, the image sampler's, for the readers' rounding, and the least difference between the twins.
    private const int Tolerance = 3;
    private const int TwinsDiffer = 20;

    private const string Title = "Colour sampler";
    private const string Intro = "CMYK colours, given in percent, and on the next page images with ICC profiles.";
    private const string InkColour = "0.1216 0.1608 0.2157 rg";
    private const string Ignored =
        "The PNG of 48 \u00D7 32 pixels has a colour profile that is ignored: the profile is damaged: it has no 'acsp' signature.";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    private static readonly Color Ink = Color.FromHex("#1F2937");
    private static readonly Color Cyan = Color.FromCmyk(100, 0, 0, 0);
    private static readonly Color Magenta = Color.FromCmyk(0, 100, 0, 0);
    private static readonly Color Yellow = Color.FromCmyk(0, 0, 100, 0);
    private static readonly Color Black = Color.FromCmyk(0, 0, 0, 100);
    private static readonly Color RichBlack = Color.FromCmyk(60, 40, 40, 100);
    private static readonly Color Navy = Color.FromCmyk(100, 60, 0, 30);
    private static readonly Color Tint = Color.FromCmyk(8, 0, 30, 0);
    private static readonly Color Coral = Color.FromCmyk(0, 60, 50, 0);

    private static readonly (Color Colour, string Label)[] Swatches =
        [(Cyan, "C 100"), (Magenta, "M 100"), (Yellow, "Y 100"), (Black, "K 100"), (RichBlack, "Rich black")];

    // Ruling 1's images, in their order, each with what pdfimages lists and whether Pillow reads it through its profile.
    private static readonly SampledImage[] Images =
    [
        new("p3-jpeg.jpg", "A JPEG in Display P3, its profile of version 2",
            ProfiledImages.Jpeg(TestImages.Bytes("tones.jpg"), TestProfiles.DisplayP3V2), "icc", 3, "jpeg", true),
        new("plain-jpeg.jpg", "The same JPEG without a profile", TestImages.Bytes("tones.jpg"), "rgb", 3, "jpeg", false),
        new("cmyk-jpeg.jpg", "A CMYK JPEG with a press profile in three parts",
            ProfiledImages.Jpeg(TestImages.Bytes("cmyk-adobe.jpg"), TestProfiles.Cmyk, chunkSize: 4096), "icc", 4, "jpeg", true),
        new("grey-png.png", "A grey PNG with a linear profile, of version 4",
            ProfiledImages.Png(ColourImages.GreyPng(), TestProfiles.LinearGrey), "icc", 1, "image", true),
        new("p3-png.png", "An RGB PNG in Display P3, of version 4",
            ProfiledImages.Png(ColourImages.TonesPng(), TestProfiles.DisplayP3V4), "icc", 3, "image", true),
        new("palette-png.png", "A palette PNG sharing the first JPEG's profile",
            ProfiledImages.Png(ColourImages.PalettePng(), TestProfiles.DisplayP3V2), "index", 1, "image", true),
        new("damaged-png.png", "An RGB PNG whose damaged profile is ignored",
            ProfiledImages.Png(ColourImages.TonesPng(), Damaged()), "rgb", 3, "image", false),
    ];

    // Each page's source strings, in order (check 6).
    private static readonly string[] FirstPage =
    [
        Title, Intro, "Process colours", .. Swatches.Select(swatch => swatch.Label), "Text, lines and borders",
        "Navy text, a span on a tint, and a magenta underline.", "A navy border around a tint.",
        "A cyan line beside this text, and a coral one above.", "Canvas and shadow", "A blurred CMYK shadow.",
        "Colour sampler, page 1",
    ];

    private static readonly string[] ImagesPage = [.. Images.Select(image => image.Label)];

    // Page 1's colours, each with its operands (check 4): the ink and the card's white in RGB, and every CMYK colour.
    private static readonly string[] FirstPageColours =
    [
        InkColour, "1 1 1 rg", "1 0 0 0 k", "0 1 0 0 k", "0 0 1 0 k", "0 0 0 1 k", "0.6 0.4 0.4 1 k", "0.08 0 0.3 0 k",
        "1 0.6 0 0.3 k", "0 0.6 0.5 0 k", "1 0.6 0 0.3 K",
    ];

    private static readonly HashSet<string> ColourOperators = new(StringComparer.Ordinal)
    {
        "g", "G", "rg", "RG", "k", "K", "cs", "CS", "sc", "SC", "scn", "SCN",
    };

    [Fact]
    public void TheColourSamplerPassesItsChecks()
    {
        var diagnostics = new List<Diagnostic>();
        var bytes = Sampler(diagnostics, withCmyk: true).ToBytes();
        var path = GeneratedFiles.Save(bytes);
        var images = SaveImages(nameof(TheColourSamplerPassesItsChecks));
        string[][] strings = [FirstPage, [.. ImagesPage, "Colour sampler, page 2"]];

        // Each page's source strings, one to a line, and a blank line between the pages, for the viewer check's copy test.
        GeneratedFiles.SaveAs(
            Encoding.UTF8.GetBytes(string.Join('\n', strings.Select(page => string.Concat(page.Select(line => line + "\n"))))),
            ".txt");

        // 1. The file.
        Qpdf.Check(path);
        Assert.Equal("2", Poppler.Info(path)["Pages"]);
        CheckDiagnostic(diagnostics, page: 2, item: 19);
        Assert.Equal(bytes, Sampler([], withCmyk: true).ToBytes());

        // 2. The images: the shadow and its soft mask on page 1, and the seven on page 2.
        var listed = Poppler.ListImages(path);
        var shadow = listed.Where(image => image.Page == 1).ToList();
        Assert.Equal([("image", "index", 1, 1), ("smask", "gray")], shadow.Select(image => image.Type == "image"
            ? (object)(image.Type, image.Color, image.Components, image.BitsPerComponent)
            : (image.Type, image.Color)));
        var sampled = CheckImageList(listed.Where(image => image.Page == 2).ToList());

        // 3. The profiles, and the shadow's colour space.
        CheckProfiles(path, sampled, outputIntents: 0);
        Assert.Equal("[/Indexed /DeviceCMYK 0 <996666ff>]", Pdf(Qpdf.Stream(path, shadow[0].Object).Dictionary.GetProperty("/ColorSpace")));

        // 4. The colours painted.
        Assert.Equal(FirstPageColours.Order(StringComparer.Ordinal), ColoursPainted(PdfContent.Page(path, 1)));
        Assert.Equal([InkColour], ColoursPainted(PdfContent.Page(path, 2)));

        // 5. The pixels.
        CheckPixels(path, 2, images, nameof(TheColourSamplerPassesItsChecks));

        // 6. The copy-out.
        CheckCopyOut(path, strings);

        // 7. The renders against the approved ones (VR-01).
        Renders.Check(path, "colour-sampler", Renderer.Poppler, Renderer.Pdfium);
    }

    // The images' page alone, without CMYK colours, which PDF/A refuses (CM-03). Its renders are the sampler's page 2.
    [Fact]
    public void ItsPdfA2bVersionPassesItsChecks()
    {
        var diagnostics = new List<Diagnostic>();
        var bytes = Sampler(diagnostics, withCmyk: false, PdfConformance.PdfA2b).ToBytes();
        var path = GeneratedFiles.Save(bytes);
        var images = SaveImages(nameof(ItsPdfA2bVersionPassesItsChecks));

        VeraPdf.Check(path, "2b");

        // 1. The file.
        Qpdf.Check(path);
        Assert.Equal("1", Poppler.Info(path)["Pages"]);
        CheckDiagnostic(diagnostics, page: 1, item: 7);
        Assert.Equal(bytes, Sampler([], withCmyk: false, PdfConformance.PdfA2b).ToBytes());

        // 2. The images: the seven and no others.
        var listed = Poppler.ListImages(path);
        Assert.All(listed, image => Assert.Equal(1, image.Page));
        var sampled = CheckImageList([.. listed]);

        // 3. The profiles, and the output intent's sRGB profile, which has no /Alternate.
        CheckProfiles(path, sampled, outputIntents: 1);

        // 4. The colours painted: the ink alone.
        Assert.Equal([InkColour], ColoursPainted(PdfContent.Page(path, 1)));

        // 5. The pixels.
        CheckPixels(path, 1, images, nameof(ItsPdfA2bVersionPassesItsChecks));

        // 6. The copy-out.
        CheckCopyOut(path, [[.. ImagesPage, "Colour sampler, page 1"]]);
    }

    [Fact]
    public void TheColourSamplerWithObjectStreamsPassesItsChecks()
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler([], withCmyk: true).ToBytes(), "-without.pdf");
        var packed = Sampler([], withCmyk: true, objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium]);
        Assert.Equal(packed, Sampler([], withCmyk: true, objectStreams: true).ToBytes());
    }

    [Fact]
    public void ItsPdfA2bVersionWithObjectStreamsPassesVeraPdf()
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler([], withCmyk: false, PdfConformance.PdfA2b).ToBytes(), "-without.pdf");
        var packed = Sampler([], withCmyk: false, PdfConformance.PdfA2b, objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium], "2b");
        Assert.Equal(packed, Sampler([], withCmyk: false, PdfConformance.PdfA2b, objectStreams: true).ToBytes());
    }

    // 1. One diagnostic, the damaged profile's.
    private static void CheckDiagnostic(List<Diagnostic> diagnostics, int page, int item)
    {
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticKind.ColorProfileIgnored, diagnostic.Kind);
        Assert.Equal(page, diagnostic.PageNumber);
        Assert.Equal($"Page {page} > Content > Column > Item {item} > Row > Fixed 1 > Image", diagnostic.ElementPath);
        Assert.Equal(Ignored, diagnostic.Message);
    }

    // 2. The seven images in ruling 1's order, each 48 x 32 at 8 bits, of its colour, components and encoding.
    private static List<PdfImageReport> CheckImageList(List<PdfImageReport> reports)
    {
        Assert.Equal(
            Images.Select(image => ("image", 48, 32, image.Listed, image.Components, 8, image.Encoding)),
            reports.Select(report => (report.Type, report.Width, report.Height, report.Color, report.Components, report.BitsPerComponent, report.Encoding)));
        return reports;
    }

    // 3. Four profiles, A to D, each written once, byte for byte, and named by the images that carry it: the palette PNG
    // shares the P3 JPEG's. The streams with /Alternate are those four, and a PDF/A file has its output intent's besides.
    private static void CheckProfiles(string path, List<PdfImageReport> sampled, int outputIntents)
    {
        var dictionaries = sampled.Select(image => Qpdf.Stream(path, image.Object).Dictionary).ToList();
        var spaces = dictionaries.Select(dictionary => Pdf(dictionary.GetProperty("/ColorSpace"))).ToList();
        int[] profiles = [.. new[] { 0, 2, 3, 4 }.Select(i => ProfileOf(spaces[i]))];
        Assert.Equal(
            [
                $"[/ICCBased {profiles[0]} 0 R]", "/DeviceRGB", $"[/ICCBased {profiles[1]} 0 R]", $"[/ICCBased {profiles[2]} 0 R]",
                $"[/ICCBased {profiles[3]} 0 R]", $"[/Indexed [/ICCBased {profiles[0]} 0 R] 3 <c8503c50a05a4664b4d2be50>]", "/DeviceRGB",
            ],
            spaces);
        Assert.Equal(4, profiles.Distinct().Count());
        Assert.True(dictionaries[2].TryGetProperty("/Decode", out var decode), "The CMYK JPEG has no /Decode.");
        Assert.Equal("[1 0 1 0 1 0 1 0]", Pdf(decode));

        (byte[] Data, int Components, string Alternate)[] expected =
        [
            (TestProfiles.DisplayP3V2, 3, "/DeviceRGB"), (TestProfiles.Cmyk, 4, "/DeviceCMYK"), (TestProfiles.LinearGrey, 1, "/DeviceGray"),
            (TestProfiles.DisplayP3V4, 3, "/DeviceRGB"),
        ];
        for (var i = 0; i < profiles.Length; i++)
        {
            var (dictionary, raw) = Qpdf.Stream(path, profiles[i]);
            Assert.Equal(expected[i].Components, dictionary.GetProperty("/N").GetInt32());
            Assert.Equal(expected[i].Alternate, dictionary.GetProperty("/Alternate").GetString());
            Assert.Equal("/FlateDecode", dictionary.GetProperty("/Filter").GetString());
            Assert.Equal(expected[i].Data, Inflate(raw));
        }

        var streams = Qpdf.StreamObjects(path).ToDictionary(number => number, number => Qpdf.Stream(path, number).Dictionary);
        Assert.Equal(
            profiles.Order(),
            streams.Where(stream => stream.Value.TryGetProperty("/Alternate", out _)).Select(stream => stream.Key).Order());
        var intents = streams.Values.Where(dictionary => dictionary.TryGetProperty("/N", out _) && !dictionary.TryGetProperty("/Alternate", out _)).ToList();
        Assert.Equal(outputIntents, intents.Count);
        Assert.All(intents, dictionary => Assert.Equal(3, dictionary.GetProperty("/N").GetInt32()));
    }

    // 4. Every colour operator of a page's content with its operands, as a set. The writer puts each operator at the end
    // of its line, and one standing inside a line fails, so that a colour written another way isn't left out.
    private static SortedSet<string> ColoursPainted(string content)
    {
        var painted = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var line in content.Split('\n'))
        {
            var tokens = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var at = Array.FindIndex(tokens, ColourOperators.Contains);
            if (at >= 0)
            {
                Assert.True(at == tokens.Length - 1, $"A colour operator stands inside the line '{line}'.");
                painted.Add(string.Join(' ', tokens));
            }
        }

        return painted;
    }

    // 5. poppler's render of each image within the tolerance of Pillow's reading of its file, at the pixels 2 or more
    // from a quadrant's edge. PDFium's largest differences are recorded, not failed (RG-02). The twins must differ.
    private static void CheckPixels(string path, int page, IReadOnlyList<string> images, string name)
    {
        var poppler = Poppler.RenderPage(path, page, 72);
        var pdfium = Pdfium.RenderPage(path, page, 72);
        var failures = new List<string>();
        var recorded = new StringBuilder();
        for (var i = 0; i < Images.Length; i++)
        {
            var reference = Images[i].ThroughProfile ? Pillow.ReadInSrgb(images[i]) : Pillow.Read(images[i]);
            Assert.Equal((48, 32), (reference.Width, reference.Height));
            var top = Margin + (i * RowStep);
            var largest = 0;
            foreach (var y in Inner(32))
            {
                foreach (var x in Inner(48))
                {
                    var want = reference.GetPixel(x, y);
                    var seen = poppler.GetPixel(Margin + x, top + y);
                    if (Difference(seen, want) > Tolerance)
                    {
                        failures.Add($"{Images[i].Name} at ({x}, {y}): {seen}, Pillow reads {want}");
                    }

                    largest = Math.Max(largest, Difference(pdfium.GetPixel(Margin + x, top + y), want));
                }
            }

            recorded.Append(CultureInfo.InvariantCulture, $"{Images[i].Name} {largest}\n");
        }

        GeneratedFiles.SaveAs(Encoding.UTF8.GetBytes(recorded.ToString()), ".pdfium.txt", name: name);

        // A Pillow that ignored profiles and a writer that dropped them would agree with each other; the twins catch both.
        var twins = Difference(poppler.GetPixel(Margin + 36, Margin + 8), poppler.GetPixel(Margin + 36, Margin + RowStep + 8));
        Assert.True(twins >= TwinsDiffer, $"The P3 JPEG and its twin without a profile differ by {twins} at (36, 8).");
        Assert.True(failures.Count == 0, $"{failures.Count} pixels differ. The first: {string.Join(" | ", failures.Take(5))}");
    }

    // 6. Each page's source strings, joined with spaces, as poppler and PDFium copy the page, white space made one space.
    private static void CheckCopyOut(string path, string[][] pages)
    {
        for (var page = 1; page <= pages.Length; page++)
        {
            var expected = Normalised(string.Join(' ', pages[page - 1]));
            Assert.Equal(expected, Normalised(Poppler.ExtractRawText(path, page)));
            Assert.Equal(expected, Normalised(Pdfium.Text(path, page)));
        }
    }

    private static Document Sampler(
        List<Diagnostic> diagnostics, bool withCmyk, PdfConformance conformance = PdfConformance.None, bool objectStreams = false) =>
        Document.Create(document =>
        {
            document.Settings(settings => settings
                .Fonts(Fonts).Deterministic().ObjectStreams(objectStreams).Conformance(conformance).OnDiagnostic(diagnostics.Add));
            document.Metadata(metadata => metadata.Language("en-GB").Title(Title));
            document.Page(page =>
            {
                page.Size(PageSize.A5).Margin(Margin);
                page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10).LineHeight(1.25).FontColor(Ink));
                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Colour sampler, page ");
                    text.PageNumber();
                });
                page.Content().Column(column =>
                {
                    column.Spacing(8);
                    if (withCmyk)
                    {
                        CmykPage(column);
                        column.Item().PageBreak();
                    }

                    foreach (var image in Images)
                    {
                        column.Item().Row(row =>
                        {
                            row.Spacing(12);
                            row.Fixed(48).Image(image.Bytes);
                            row.Flex().AlignMiddle().Text(image.Label);
                        });
                    }
                });
            });
        });

    private static void CmykPage(ColumnBuilder column)
    {
        column.Item().Text(Title).FontSize(20).Bold();
        column.Item().Text(Intro);

        Heading(column, "Process colours");
        column.Item().Row(row =>
        {
            row.Spacing(8);
            foreach (var (colour, label) in Swatches)
            {
                row.Fixed(56).Column(swatch =>
                {
                    swatch.Item().Height(32).Background(colour);
                    swatch.Item().Text(label).FontSize(8);
                });
            }
        });

        Heading(column, "Text, lines and borders");
        column.Item().Text(text =>
        {
            text.Span("Navy text, ").FontColor(Navy);
            text.Span("a span on a tint").BackgroundColor(Tint);
            text.Span(", and a magenta underline.").Underline(TextLineStyle.Solid, Magenta);
        });
        column.Item().Border(2, Navy).Background(Tint).Padding(8).Text("A navy border around a tint.");
        column.Item().HorizontalLine(2, Coral);
        column.Item().Row(row =>
        {
            row.Spacing(8);
            row.Auto().VerticalLine(2, Cyan);
            row.Flex().AlignMiddle().Text("A cyan line beside this text, and a coral one above.");
        });

        Heading(column, "Canvas and shadow");
        column.Item().Row(row =>
        {
            row.Spacing(24);
            row.Fixed(120).Canvas(120, 60, canvas =>
            {
                canvas.Rectangle(0, 0, 80, 50).Fill(Cyan, 0.6);
                canvas.Ellipse(39, 9, 80, 50).Fill(Magenta, 0.6).Stroke(Navy, 2, 0.8);
            });
            row.Fixed(160).Padding(6).Shadow(RichBlack, 6, 3, 3, opacity: 0.5).Background(Color.White).Border(1, Black).Padding(8)
                .Text("A blurred CMYK shadow.");
        });
    }

    private static void Heading(ColumnBuilder column, string title) => column.Item().PaddingTop(4).Text(title).FontSize(12).Bold();

    // Each image saved beside the PDF, as <test>.<name>, for Pillow and the viewer check.
    private static List<string> SaveImages(string test) =>
        [.. Images.Select(image => GeneratedFiles.SaveAs(image.Bytes, "." + image.Name, name: test))];

    // Display P3, of version 2, without its 'acsp' signature.
    private static byte[] Damaged()
    {
        var profile = TestProfiles.DisplayP3V2;
        profile[36] = (byte)'x';
        return profile;
    }

    // The object of the ICCBased stream a colour space names.
    private static int ProfileOf(string space)
    {
        var match = Regex.Match(space, "^\\[/ICCBased (\\d+) 0 R\\]$");
        Assert.True(match.Success, $"{space} isn't an ICCBased colour space.");
        return int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    // A value of qpdf's JSON, version 2, written as PDF: a name, a reference and a number as they are, an array in brackets,
    // and a binary string in hex.
    private static string Pdf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Array => $"[{string.Join(' ', value.EnumerateArray().Select(Pdf))}]",
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.String when value.GetString()! is var text && text.StartsWith("b:", StringComparison.Ordinal) => $"<{text[2..]}>",
        JsonValueKind.String => value.GetString()!,
        _ => throw new InvalidOperationException($"qpdf's JSON has a {value.ValueKind} here, which this check doesn't read."),
    };

    private static byte[] Inflate(byte[] data)
    {
        using var inflater = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
        using var inflated = new MemoryStream();
        inflater.CopyTo(inflated);
        return inflated.ToArray();
    }

    private static string Normalised(string text) => Regex.Replace(text, "\\s+", " ").Trim();

    // The coordinates along a side of length pixels at least 2 from a quadrant's edge, as the image sampler picks them.
    private static IEnumerable<int> Inner(int length) =>
        Enumerable.Range(0, length).Where(i => i % (length / 2) is var j && j >= 2 && j < (length / 2) - 2);

    private static int Difference((byte R, byte G, byte B) a, (byte R, byte G, byte B) b) =>
        Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));

    // An image of the sampler: its file name, label and bytes, pdfimages' colour, components and encoding for it, and
    // whether Pillow reads it through its profile.
    private sealed record SampledImage(
        string Name, string Label, byte[] Bytes, string Listed, int Components, string Encoding, bool ThroughProfile);
}
