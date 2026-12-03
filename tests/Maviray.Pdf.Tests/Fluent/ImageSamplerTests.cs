using System.Text;
using System.Text.Json;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

/// <summary>
/// The image sampler's JPEG pages (spec IM-11): every kind of JPEG the library reads, drawn as Pillow, an independent
/// decoder, reads it. Page 1 has the eight orientations, and page 2 the colour spaces and the extended and progressive
/// frames, each 48 × 32 pt at 72 dpi, so a render at 72 dpi has one pixel per image pixel. Page 3 has the fits and an
/// image's own size.
/// </summary>
public sealed class ImageSamplerTests
{
    private const int Margin = 36;
    private const int Spacing = 8;

    private static readonly string[] Orientations = [.. Enumerable.Range(1, 8).Select(n => $"orientation-{n}.jpg")];

    private static readonly string[] ColourSpaces =
        ["grey.jpg", "rgb.jpg", "extended.jpg", "rgb-ids.jpg", "cmyk-adobe.jpg", "cmyk-plain.jpg", "progressive.jpg", "metadata.jpg"];

    // The canonical image's quadrants, from the top left in reading order.
    private static readonly (byte R, byte G, byte B)[] Quadrants = [(255, 0, 0), (0, 255, 0), (0, 0, 255), (255, 255, 0)];

    [Fact]
    public void ItPassesQpdfAndListsEachImageAsItsJpeg()
    {
        var path = Save(Sampler(withCmyk: true));
        Qpdf.Check(path);

        var images = Poppler.ListImages(path);

        Assert.Equal(3, Poppler.Render(path).Count);
        Assert.Equal(Orientations.Length + ColourSpaces.Length + 4, images.Count);
        Assert.All(images, image => Assert.Equal(("image", "jpeg", 8), (image.Type, image.Encoding, image.BitsPerComponent)));
        var expected = Orientations.Select((_, i) => (1, i < 4 ? (48, 32) : (32, 48), "rgb", 3))
            .Concat(ColourSpaces.Select(name => (2, (48, 32), Colour(name).Name, Colour(name).Components)))
            .Concat(Enumerable.Repeat((3, (48, 32), "rgb", 3), 4));
        Assert.Equal(expected, images.Select(image => (image.Page, (image.Width, image.Height), image.Color, image.Components)));

        // rgb.jpg is one object wherever it is drawn: once on page 2, three times on page 3.
        var rgb = images[Orientations.Length + Array.IndexOf(ColourSpaces, "rgb.jpg")].Object;
        Assert.Equal([rgb, rgb, rgb], images.Where(image => image.Page == 3).Take(3).Select(image => image.Object));
        Assert.Equal(Orientations.Length + ColourSpaces.Length + 1, images.Select(image => image.Object).Distinct().Count());
    }

    [Fact]
    public void EachStreamIsItsFileWithoutItsMetadata()
    {
        var path = Save(Sampler(withCmyk: true));
        var images = Poppler.ListImages(path);
        string[] names = [.. Orientations, .. ColourSpaces];

        for (var i = 0; i < names.Length; i++)
        {
            var file = TestImages.Bytes(names[i]);
            var (dictionary, data) = Qpdf.Stream(path, images[i].Object);
            var (fileHead, fileScans) = Split(file);
            var (head, scans) = Split(data);

            Assert.Equal(fileScans, scans);
            Assert.Equal(
                fileHead.Where(segment => segment[1] is not (>= 0xE1 and <= 0xED or 0xEF or 0xFE)).SelectMany(segment => segment),
                head.SelectMany(segment => segment));
            Assert.Equal(Colour(names[i]).Components == 4, dictionary.TryGetProperty("/Decode", out var decode));
            if (Colour(names[i]).Components == 4)
            {
                Assert.Equal([1, 0, 1, 0, 1, 0, 1, 0], decode.EnumerateArray().Select(value => value.GetInt32()));
            }

            Assert.Equal(names[i] == "rgb-ids.jpg", dictionary.TryGetProperty("/DecodeParms", out var parameters));
            if (names[i] == "rgb-ids.jpg")
            {
                Assert.Equal(0, parameters.GetProperty("/ColorTransform").GetInt32());
            }

            if (names[i] == "metadata.jpg")
            {
                var text = Encoding.Latin1.GetString(data);
                Assert.DoesNotContain("Exif", text, StringComparison.Ordinal);
                Assert.DoesNotContain("secret-comment", text, StringComparison.Ordinal);
                Assert.Contains("secret-comment", Encoding.Latin1.GetString(file), StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void EachImageRendersAsPillowReadsIt()
    {
        var pages = Poppler.Render(Save(Sampler(withCmyk: true)));
        var failures = new List<string>();
        foreach (var (names, page) in new[] { (Orientations, pages[0]), (ColourSpaces, pages[1]) })
        {
            for (var i = 0; i < names.Length; i++)
            {
                var top = Margin + (i * (32 + Spacing));
                var path = TestImages.FilePath(names[i]);
                var expected = Pillow.Read(path);
                if (Colour(names[i]).Components == 4)
                {
                    // Viewers convert CMYK to RGB by different formulas, so each quadrant's centre is judged by which
                    // reading it is nearer: Pillow's, or that of the inverted values (P2.11 plan, ruling 12).
                    // A quadrant whose two readings are close can't tell them apart: black, all K, inverts to all C, M and
                    // Y, which converts to black too. Each image must be judged on three quadrants at least.
                    var inverted = Pillow.Read(path, inverted: true);
                    var telling = new[] { (12, 8), (36, 8), (12, 24), (36, 24) }
                        .Where(p => Distance(expected.GetPixel(p.Item1, p.Item2), inverted.GetPixel(p.Item1, p.Item2)) > 64)
                        .ToList();
                    Assert.True(telling.Count >= 3, $"{names[i]} has {telling.Count} quadrants that tell the readings apart");
                    foreach (var (x, y) in telling)
                    {
                        var seen = page.GetPixel(Margin + x, top + y);
                        if (Distance(seen, expected.GetPixel(x, y)) >= Distance(seen, inverted.GetPixel(x, y)))
                        {
                            failures.Add($"{names[i]} at ({x}, {y}): {seen} is nearer the inverted {inverted.GetPixel(x, y)} than {expected.GetPixel(x, y)}");
                        }
                    }

                    continue;
                }

                // Poppler's Splash draws a 48-pixel image across 49 device pixels, blending a column and a row where the
                // quadrants meet, so the pixels within 2 of a quadrant's edge aren't compared. The quadrants are flat, so
                // the rest still tell every orientation, colour transform and inversion apart (P2.11 log, Task 5).
                Assert.Equal((48, 32), (expected.Width, expected.Height));
                foreach (var y in Inner(32))
                {
                    foreach (var x in Inner(48))
                    {
                        var seen = page.GetPixel(Margin + x, top + y);
                        var want = expected.GetPixel(x, y);
                        if (Math.Abs(seen.R - want.R) > 3 || Math.Abs(seen.G - want.G) > 3 || Math.Abs(seen.B - want.B) > 3)
                        {
                            failures.Add($"{names[i]} at ({x}, {y}): {seen}, Pillow reads {want}");
                        }
                    }
                }
            }
        }

        Assert.True(failures.Count == 0, $"{failures.Count} pixels differ. The first: {string.Join(" | ", failures.Take(5))}");
    }

    [Fact]
    public void TheFitsAndTheOwnSizeDrawWhereTheLayoutPutsThem()
    {
        var page = Poppler.Render(Save(Sampler(withCmyk: true)))[2];

        foreach (var (x, y, width, height) in new[] { (36, 36, 60, 40), (36, 84, 100, 40), (36, 132, 96, 64), (36, 204, 24, 16) })
        {
            var centres = new[] { (x + (width / 4), y + (height / 4)), (x + (3 * width / 4), y + (height / 4)), (x + (width / 4), y + (3 * height / 4)), (x + (3 * width / 4), y + (3 * height / 4)) };
            for (var q = 0; q < 4; q++)
            {
                var seen = page.GetPixel(centres[q].Item1, centres[q].Item2);
                Assert.True(
                    Math.Abs(seen.R - Quadrants[q].R) <= 24 && Math.Abs(seen.G - Quadrants[q].G) <= 24 && Math.Abs(seen.B - Quadrants[q].B) <= 24,
                    $"the box at ({x}, {y}) of {width} × {height} has {seen} at {centres[q]}, not {Quadrants[q]}");
            }

            foreach (var outside in new[] { (x + width + 4, y + (height / 2)), (x + (width / 2), y + height + 4) })
            {
                Assert.Equal(((byte)255, (byte)255, (byte)255), page.GetPixel(outside.Item1, outside.Item2));
            }
        }
    }

    [Fact]
    public void WithoutItsCmykImagesItPassesVeraPdfAsPdfA2b()
    {
        var path = Save(Sampler(withCmyk: false, PdfConformance.PdfA2b), "-2b.pdf");
        VeraPdf.Check(path, "2b");
        Qpdf.Check(path);
    }

    private static Document Sampler(bool withCmyk, PdfConformance conformance = PdfConformance.None) => Document.Create(document =>
    {
        document.Settings(settings => settings.Conformance(conformance).Deterministic());
        document.Page(page =>
        {
            page.Size(595, 842);
            page.Margin(Margin);
            page.Content().Column(column =>
            {
                column.Spacing(Spacing);
                foreach (var name in Orientations)
                {
                    column.Item().Width(48).Image(TestImages.Bytes(name));
                }

                column.Item().PageBreak();
                foreach (var name in ColourSpaces.Where(name => withCmyk || !name.StartsWith("cmyk", StringComparison.Ordinal)))
                {
                    column.Item().Width(48).Image(TestImages.Bytes(name));
                }

                column.Item().PageBreak();
                var rgb = TestImages.Bytes("rgb.jpg");
                column.Item().Width(100).Height(40).Image(rgb, ImageFit.Contain);
                column.Item().Width(100).Height(40).Image(rgb, ImageFit.Stretch);
                column.Item().Width(96).Image(rgb);
                column.Item().Row(row =>
                {
                    row.Auto().Image(TestImages.Bytes("rgb-144dpi.jpg"));
                    row.Flex();
                });
            });
        });
    });

    private static string Save(Document document, string extension = ".pdf", [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.SaveAs(document.ToBytes(), extension, name: name);

    private static (string Name, int Components) Colour(string name) => name switch
    {
        "grey.jpg" => ("gray", 1),
        "cmyk-adobe.jpg" or "cmyk-plain.jpg" => ("cmyk", 4),
        _ => ("rgb", 3),
    };

    /// <summary>
    /// A JPEG's segments before its first scan, each with its marker, and everything from the first scan on. The test
    /// files are well formed, so this walk needs no checks.
    /// </summary>
    private static (List<byte[]> Head, byte[] Scans) Split(byte[] jpeg)
    {
        var head = new List<byte[]>();
        var position = 2;
        while (jpeg[position + 1] != 0xDA)
        {
            var length = (jpeg[position + 2] << 8) | jpeg[position + 3];
            head.Add(jpeg[position..(position + 2 + length)]);
            position += 2 + length;
        }

        return (head, jpeg[position..]);
    }

    /// <summary>The coordinates along a side of <paramref name="length"/> pixels at least 2 from a quadrant's edge.</summary>
    private static IEnumerable<int> Inner(int length) =>
        Enumerable.Range(0, length).Where(i => i % (length / 2) is var j && j >= 2 && j < (length / 2) - 2);

    private static double Distance((byte R, byte G, byte B) a, (byte R, byte G, byte B) b) =>
        Math.Sqrt(Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2));
}
