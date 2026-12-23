using System.Text;
using System.Text.Json;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

/// <summary>
/// The image sampler (spec IM-11): every kind of JPEG and PNG the library reads, drawn as Pillow, an independent decoder,
/// reads it. Page 1 has the eight orientations, and page 2 the colour spaces and the extended and progressive frames,
/// each 48 × 32 pt at 72 dpi, so a render at 72 dpi has one pixel per image pixel. Page 3 has the fits and an image's
/// own size. Pages 4 and 5 are PNG's, 8 to a row: every colour type and bit depth, then the three kinds of tRNS on page
/// 4, and the same interlaced and an image's own size from pHYs on page 5 (P2.12 plan, ruling 8).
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

    private static readonly (int Type, int Depth)[] TypesAndDepths =
        [(0, 1), (0, 2), (0, 4), (0, 8), (0, 16), (2, 8), (2, 16), (3, 1), (3, 2), (3, 4), (3, 8), (4, 8), (4, 16), (6, 8), (6, 16)];

    private static readonly PngKind[] PngPage4 =
    [
        .. TypesAndDepths.Select(kind => new PngKind($"png-{kind.Type}-{kind.Depth}", kind.Type, kind.Depth)),
        new("png-palette-trns", 3, 8, Transparency: "palette"),
        new("png-grey-trns", 0, 8, Transparency: "grey"),
        new("png-rgb-trns", 2, 8, Transparency: "rgb"),
    ];

    private static readonly PngKind[] PngPage5 =
        [.. TypesAndDepths.Select(kind => new PngKind($"png-{kind.Type}-{kind.Depth}-interlaced", kind.Type, kind.Depth, Interlaced: true))];

    private static readonly PngKind PngWithPhysical = new("png-phys", 2, 8, Physical: true);

    private static readonly Dictionary<string, byte[]> PngFiles =
        PngPage4.Concat(PngPage5).Append(PngWithPhysical).ToDictionary(kind => kind.Name, BuildPng);

    [Fact]
    public void ItPassesQpdfAndListsEachImageAsItsJpeg()
    {
        var path = Save(Sampler(withCmyk: true));
        Qpdf.Check(path);

        var images = Poppler.ListImages(path).Where(image => image.Page <= 3).ToList();

        Assert.Equal(5, Poppler.Render(path).Count);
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

        // Its renders against the approved ones (VR-01).
        Renders.Check(path, "image-sampler", Renderer.Poppler, Renderer.Pdfium);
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
    public void ThePngPagesListEachImageAndItsSoftMask()
    {
        var images = Poppler.ListImages(Save(Sampler(withCmyk: true))).Where(image => image.Page >= 4);

        var expected = new List<(int, string, int, int, string, int, string)>();
        foreach (var (kind, page) in PngPage4.Select(kind => (kind, 4)).Concat(PngPage5.Append(PngWithPhysical).Select(kind => (kind, 5))))
        {
            expected.Add((page, "image", 48, 32, kind.Listed.Color, kind.Listed.Components, "image"));
            if (kind.HasSoftMask)
            {
                expected.Add((page, "smask", 48, 32, "gray", 1, "image"));
            }
        }

        Assert.Equal(expected, images.Select(image => (image.Page, image.Type, image.Width, image.Height, image.Color, image.Components, image.Encoding)));
        var bits = PngPage4.Concat(PngPage5).Append(PngWithPhysical)
            .SelectMany(kind => kind.HasSoftMask ? new[] { kind.Depth, kind.Type is 4 or 6 ? kind.Depth : 8 } : [kind.Depth]);
        Assert.Equal(bits, images.Select(image => image.BitsPerComponent));
    }

    [Fact]
    public void APngThatPassesThroughIsItsImageData()
    {
        var path = Save(Sampler(withCmyk: true));
        var page4 = Poppler.ListImages(path).Where(image => image.Page == 4 && image.Type == "image").ToList();

        Assert.Equal(PngPage4.Length, page4.Count);
        var passing = 0;
        for (var i = 0; i < PngPage4.Length; i++)
        {
            if (PngPage4[i].PassesThrough)
            {
                passing++;
                Assert.Equal(JoinedImageData(PngFiles[PngPage4[i].Name]), Qpdf.Stream(path, page4[i].Object).RawData);
            }
        }

        Assert.Equal(11, passing);
    }

    [Fact]
    public void OnlyPagesWithASoftMaskHaveATransparencyGroup()
    {
        var text = Encoding.Latin1.GetString(Sampler(withCmyk: true).ToBytes());

        var pages = System.Text.RegularExpressions.Regex.Matches(text, "/Type /Page /Parent [^\n]*").Select(page => page.Value).ToList();

        Assert.Equal(5, pages.Count);
        Assert.All(pages.Take(3), page => Assert.DoesNotContain("/Group", page, StringComparison.Ordinal));
        Assert.All(pages.Skip(3), page => Assert.Contains("/Group <</Type /Group /S /Transparency /CS /DeviceRGB>>", page, StringComparison.Ordinal));
    }

    [Fact]
    public void EachPngRendersAsPillowReadsIt()
    {
        var pages = Poppler.Render(Save(Sampler(withCmyk: true)));
        var failures = new List<string>();
        foreach (var (kinds, page) in new[] { (PngPage4, pages[3]), (PngPage5, pages[4]) })
        {
            for (var i = 0; i < kinds.Length; i++)
            {
                var (left, top) = (Margin + (56 * (i % 8)), Margin + (40 * (i / 8)));
                var expected = Pillow.Read(GeneratedFiles.SaveAs(PngFiles[kinds[i].Name], ".png", name: kinds[i].Name));
                // IM-11: a PNG within one level per channel, its transparency composited on white as Pillow composites it.
                const int tolerance = 1;
                Assert.Equal((48, 32), (expected.Width, expected.Height));
                foreach (var y in Inner(32))
                {
                    foreach (var x in Inner(48))
                    {
                        var seen = page.GetPixel(left + x, top + y);
                        var want = expected.GetPixel(x, y);
                        if (Math.Abs(seen.R - want.R) > tolerance || Math.Abs(seen.G - want.G) > tolerance || Math.Abs(seen.B - want.B) > tolerance)
                        {
                            failures.Add($"{kinds[i].Name} at ({x}, {y}): {seen}, Pillow reads {want}");
                        }
                    }
                }
            }
        }

        Assert.True(failures.Count == 0, $"{failures.Count} pixels differ. The first: {string.Join(" | ", failures.Take(5))}");
    }

    // pHYs of 5,670 per metre is 144.018 dpi, so the 48 × 32 pixels are 23.997 × 15.998 pt in a Row's Auto item.
    [Fact]
    public void ThePhysOwnSizeDraws()
    {
        var page = Poppler.Render(Save(Sampler(withCmyk: true)))[4];
        var (x, y, width, height) = (36, 116, 24, 16);

        var centres = new[] { (x + 6, y + 4), (x + 18, y + 4), (x + 6, y + 12), (x + 18, y + 12) };
        for (var q = 0; q < 4; q++)
        {
            var seen = page.GetPixel(centres[q].Item1, centres[q].Item2);
            Assert.True(
                Math.Abs(seen.R - Quadrants[q].R) <= 24 && Math.Abs(seen.G - Quadrants[q].G) <= 24 && Math.Abs(seen.B - Quadrants[q].B) <= 24,
                $"the pHYs image has {seen} at {centres[q]}, not {Quadrants[q]}");
        }

        Assert.Equal(((byte)255, (byte)255, (byte)255), page.GetPixel(x + width + 4, y + (height / 2)));
    }

    [Fact]
    public void WithoutItsCmykImagesItPassesVeraPdfAsPdfA2b()
    {
        var path = Save(Sampler(withCmyk: false, PdfConformance.PdfA2b), "-2b.pdf");
        VeraPdf.Check(path, "2b");
        Qpdf.Check(path);
    }

    [Fact]
    public void EachImageWithObjectStreamsRendersAsWithout()
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler(withCmyk: true).ToBytes(), "-without.pdf");
        var packed = Sampler(withCmyk: true, objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium]);
        Assert.Equal(packed, Sampler(withCmyk: true, objectStreams: true).ToBytes());
    }

    [Fact]
    public void ItsPdfA2bCopyWithObjectStreamsPassesVeraPdf()
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler(withCmyk: false, PdfConformance.PdfA2b).ToBytes(), "-without.pdf");
        var packed = Sampler(withCmyk: false, PdfConformance.PdfA2b, objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium], "2b");
        Assert.Equal(packed, Sampler(withCmyk: false, PdfConformance.PdfA2b, objectStreams: true).ToBytes());
    }

    private static Document Sampler(bool withCmyk, PdfConformance conformance = PdfConformance.None, bool objectStreams = false) => Document.Create(document =>
    {
        document.Settings(settings => settings.Conformance(conformance).Deterministic().ObjectStreams(objectStreams));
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

                foreach (var kinds in new[] { PngPage4, PngPage5 })
                {
                    column.Item().PageBreak();
                    foreach (var line in kinds.Chunk(8))
                    {
                        column.Item().Row(row =>
                        {
                            row.Spacing(Spacing);
                            foreach (var kind in line)
                            {
                                row.Fixed(48).Image(PngFiles[kind.Name]);
                            }
                        });
                    }
                }

                column.Item().Row(row =>
                {
                    row.Auto().Image(PngFiles[PngWithPhysical.Name]);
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

    /// <summary>
    /// A PNG of 48 × 32 in quadrants, as the JPEGs: red, green, blue and yellow for RGB and the palette (red and green at 1
    /// bit), greys 0, 85, 170 and 255 scaled to the bit depth (0, 1, 1, 0 at 1 bit), and alpha 255, 170, 85 and 0.
    /// </summary>
    private static byte[] BuildPng(PngKind kind)
    {
        ushort[] greys = [0, 85, 170, 255];
        ushort[] alphas = [255, 170, 85, 0];
        ushort Scale(ushort value8) => kind.Depth == 16 ? (ushort)(value8 * 257) : value8;
        ushort Grey(int q) => kind.Depth switch
        {
            1 => (ushort)(q is 1 or 2 ? 1 : 0),
            2 => (ushort)(greys[q] / 85),
            4 => (ushort)(greys[q] / 17),
            _ => Scale(greys[q]),
        };

        var samples = new List<ushort>();
        for (var y = 0; y < 32; y++)
        {
            for (var x = 0; x < 48; x++)
            {
                var q = (y >= 16 ? 2 : 0) + (x >= 24 ? 1 : 0);
                var (r, g, b) = Quadrants[q];
                switch (kind.Type)
                {
                    case 0:
                        samples.Add(Grey(q));
                        break;
                    case 3:
                        samples.Add((ushort)(kind.Depth == 1 ? (q is 1 or 2 ? 1 : 0) : q));
                        break;
                    case 4:
                        samples.AddRange([Grey(q), Scale(alphas[q])]);
                        break;
                    case 6:
                        samples.AddRange([Scale(r), Scale(g), Scale(b), Scale(alphas[q])]);
                        break;
                    default:
                        samples.AddRange([Scale(r), Scale(g), Scale(b)]);
                        break;
                }
            }
        }

        var builder = new TestPngBuilder(48, 32, kind.Type, kind.Depth, kind.Interlaced).Pixels([.. samples]);
        if (kind.Type == 3)
        {
            builder.Palette(kind.Depth == 1 ? [Quadrants[0], Quadrants[1]] : Quadrants);
        }

        _ = kind.Transparency switch
        {
            "palette" => builder.Transparency(255, 128, 0),
            "grey" => builder.Transparency(85),
            "rgb" => builder.Transparency(0, 255, 0),
            _ => builder,
        };
        return (kind.Physical ? builder.Physical(5670, 5670, 1) : builder).Build();
    }

    /// <summary>A PNG's IDAT chunks' data, joined. The test files are well formed, so this walk needs no checks.</summary>
    private static byte[] JoinedImageData(byte[] png)
    {
        var joined = new List<byte>();
        for (var position = 8; position < png.Length;)
        {
            var length = (png[position] << 24) | (png[position + 1] << 16) | (png[position + 2] << 8) | png[position + 3];
            if (Encoding.ASCII.GetString(png, position + 4, 4) == "IDAT")
            {
                joined.AddRange(png.AsSpan(position + 8, length));
            }

            position += 12 + length;
        }

        return [.. joined];
    }

    /// <summary>The coordinates along a side of <paramref name="length"/> pixels at least 2 from a quadrant's edge.</summary>
    private static IEnumerable<int> Inner(int length) =>
        Enumerable.Range(0, length).Where(i => i % (length / 2) is var j && j >= 2 && j < (length / 2) - 2);

    private static double Distance((byte R, byte G, byte B) a, (byte R, byte G, byte B) b) =>
        Math.Sqrt(Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2));

    /// <summary>A PNG of the sampler: its colour type and bit depth, interlacing, tRNS and pHYs.</summary>
    private sealed record PngKind(string Name, int Type, int Depth, bool Interlaced = false, string? Transparency = null, bool Physical = false)
    {
        public bool HasSoftMask => Type is 4 or 6 || Transparency is not null;

        public bool PassesThrough => Type is 0 or 2 or 3 && !Interlaced && Transparency is null;

        // pdfimages' colour and components: a palette is "index", and alpha isn't counted.
        public (string Color, int Components) Listed => Type switch { 0 or 4 => ("gray", 1), 2 or 6 => ("rgb", 3), _ => ("index", 1) };
    }
}
