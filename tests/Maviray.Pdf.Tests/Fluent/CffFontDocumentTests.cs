using System.Security.Cryptography;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Fonts.Cff;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;

namespace Maviray.Pdf.Tests.Fluent;

// Documents in OpenType CFF fonts (spec NA-01, CF-03, CF-04, RG-01; P3.25 plan, Task 3): Noto Serif Regular and Bold,
// and the cut Noto Sans CJK, registered from their files. A PDF/A-2b page passes veraPDF, copies out, and has the same
// bytes on every platform and every thread; the glyphs draw at their size in poppler and PDFium, in a font of another
// em too, which also passes veraPDF; and a glyph that can't be built fails the document.
public sealed class CffFontDocumentTests
{
    private const string Serif = "Noto Serif";
    private const string Cjk = "Noto Sans CJK SC";

    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register(Serif, TestFonts.NotoSerifPath("Regular"))
        .Register(Serif, TestFonts.NotoSerifPath("Bold"))
        .Register(Cjk, TestFonts.NotoSansCjkCutPath());

    [Fact]
    public void APdfADocumentInCffFontsPassesVeraPdf()
    {
        var path = GeneratedFiles.Save(Lines().ToBytes());

        Qpdf.Check(path);
        VeraPdf.Check(path, "2b");
        var fonts = Poppler.ListFonts(path);
        Assert.Equal(3, fonts.Count);
        Assert.All(fonts, font =>
        {
            Assert.Equal("CID Type 0C", font.Type);
            Assert.True(font.Embedded, $"pdffonts reports {font.Name} as not embedded.");
            Assert.True(font.Subset, $"pdffonts reports {font.Name} as not subset.");
            Assert.True(font.Unicode, $"pdffonts reports {font.Name} as not Unicode-mapped.");
        });
    }

    [Fact]
    public void TheTextCopiesOut()
    {
        var path = GeneratedFiles.Save(Lines().ToBytes());

        foreach (var (tool, copied) in new[] { ("pdftotext", Poppler.ExtractText(path)), ("PDFium", Pdfium.Text(path, 1)) })
        {
            Assert.True(
                copied.Contains(EmbeddedCffFontValidationTests.SerifLine, StringComparison.Ordinal)
                && copied.Contains(EmbeddedCffFontValidationTests.CjkLine, StringComparison.Ordinal),
                $"{tool} copies out:\n{copied}");
        }
    }

    // Noto Serif's "H" is 714 units high, and the ideograph U+4E2D runs from -79 to 840: 71.4 and 91.9 points at 100
    // points, and as many pixels at 72 dpi. A matrix applied twice, or not at all, draws nothing a pixel high or a glyph
    // a thousand times too large.
    [Fact]
    public void TheGlyphsDrawAtTheirSize()
    {
        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic());
            document.Page(page =>
            {
                page.Size(PageSize.A4);
                page.Margin(72);
                page.Content().Text("H").FontFamily(Serif).FontSize(100);
            });
            document.Page(page =>
            {
                page.Size(PageSize.A4);
                page.Margin(72);
                page.Content().Text("\u4E2D").FontFamily(Cjk).FontSize(100);
            });
        }).ToBytes());

        foreach (var (page, height) in new[] { (1, 71.4), (2, 91.9) })
        {
            AssertInkHeight("poppler", Poppler.RenderPage(path, page, 72), page, height);
            AssertInkHeight("PDFium", Pdfium.RenderPage(path, page, 72), page, height);
        }
    }

    // "A" in the default CFF test font is 700 units high. In a font of 2,048 or 1,200 units to the em, without a matrix,
    // it is 34.2 or 58.3 points high at 100 points, as FreeType draws the source.
    [Theory]
    [InlineData(2048, 34.2)]
    [InlineData(1200, 58.3)]
    public void AFontOfAnotherEmDrawsAtItsSize(ushort unitsPerEm, double height)
    {
        var path = GeneratedFiles.Save(AtAnotherEm(unitsPerEm).ToBytes(), name: $"{nameof(AFontOfAnotherEmDrawsAtItsSize)}{unitsPerEm}");

        AssertInkHeight("poppler", Poppler.RenderPage(path, 1, 72), 1, height);
        AssertInkHeight("PDFium", Pdfium.RenderPage(path, 1, 72), 1, height);
    }

    // veraPDF reads the glyphs' widths through the program's matrix, and compares them with /W (ISO 19005-2, 6.2.11.5).
    [Theory]
    [InlineData(2048)]
    [InlineData(1200)]
    public void APdfAPageInAFontOfAnotherEmPassesVeraPdf(ushort unitsPerEm)
    {
        var path = GeneratedFiles.Save(AtAnotherEm(unitsPerEm).ToBytes(), name: $"{nameof(APdfAPageInAFontOfAnotherEmPassesVeraPdf)}{unitsPerEm}");

        VeraPdf.Check(path, "2b");
    }

    [Fact]
    public void TheBytesArePinned()
    {
        var bytes = Lines().ToBytes();

        Assert.Equal(bytes, Lines().ToBytes());
        DevelopmentBuild.SkipUnless();
        Assert.Equal("331a1350a3490f143280dffd92cc7fd0319b02cd907bd147afd65ff60790cdda", Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    // Eight documents written at once share the registry's fonts, and each is the document written alone.
    [Fact]
    public void DocumentsWrittenInParallelAreTheSame()
    {
        var alone = Lines().ToBytes();
        var documents = new byte[8][];

        Parallel.For(0, documents.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => documents[i] = Lines().ToBytes());

        Assert.All(documents, bytes => Assert.Equal(alone, bytes));
    }

    [Theory]
    [InlineData(PdfConformance.None)]
    [InlineData(PdfConformance.PdfA2b)]
    public void AGlyphThatCannotBeBuiltFailsTheDocument(PdfConformance conformance)
    {
        var damaged = Assert.Throws<InvalidDataException>(() => DrawA("10 20 rmoveto", conformance).ToBytes());
        var computes = Assert.Throws<NotSupportedException>(() => DrawA("1 2 add 0 rmoveto endchar", conformance).ToBytes());

        Assert.Equal("TestFont-Regular: The 'CFF ' table has glyph 2, whose program ends without endchar.", damaged.Message);
        Assert.StartsWith("TestFont-Regular: ", computes.Message, StringComparison.Ordinal);
        Assert.Contains("uses 'add' (12 10)", computes.Message, StringComparison.Ordinal);
    }

    // An A4 page in PDF/A-2b: the Noto Serif line, the same line in bold, and the CJK line.
    private static Document Lines() => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic().Conformance(PdfConformance.PdfA2b));
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(2, Unit.Centimetre);
            page.Content().Column(column =>
            {
                column.Item().Text(EmbeddedCffFontValidationTests.SerifLine).FontFamily(Serif);
                column.Item().Text(EmbeddedCffFontValidationTests.SerifLine).FontFamily(Serif).Bold();
                column.Item().Text(EmbeddedCffFontValidationTests.CjkLine).FontFamily(Cjk);
            });
        });
    });

    // "A" in the default CFF test font, its glyph replaced by the program given.
    private static Document DrawA(string program, PdfConformance conformance)
    {
        var cff = new TestCffBuilder().ClearGlyphs()
            .Glyph(TestCharString.Of("endchar"), 0)
            .Glyph(TestCharString.Of("endchar"), 1)
            .Glyph(TestCharString.Of(program), 34)
            .Glyph(TestCharString.Of("endchar"), 35);
        var fonts = new FontRegistry().Register("Test", new TestFontBuilder().CffOutlines(cff.Build().Data).Build());
        return Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(fonts).Deterministic().Conformance(conformance));
            document.Page(page => page.Content().Text("A").FontFamily("Test"));
        });
    }

    // "A" at 100 points on a PDF/A-2b page, in the default CFF test font with the em given and no matrix.
    private static Document AtAnotherEm(ushort unitsPerEm)
    {
        var bytes = new TestFontBuilder().UnitsPerEm(unitsPerEm).CffOutlines(new TestCffBuilder().Build().Data).Build();
        var fonts = new FontRegistry().Register("Test", bytes);
        return Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(fonts).Deterministic().Conformance(PdfConformance.PdfA2b));
            document.Page(page =>
            {
                page.Size(PageSize.A4);
                page.Margin(72);
                page.Content().Text("A").FontFamily("Test").FontSize(100);
            });
        });
    }

    // The rows from the first to the last with a pixel darker than mid-grey.
    private static void AssertInkHeight(string renderer, PpmImage render, int page, double expected)
    {
        int? top = null;
        var bottom = -1;
        for (var y = 0; y < render.Height; y++)
        {
            for (var x = 0; x < render.Width; x++)
            {
                var (r, g, b) = render.GetPixel(x, y);
                if (Math.Min(r, Math.Min(g, b)) < 128)
                {
                    top ??= y;
                    bottom = y;
                    break;
                }
            }
        }

        Assert.True(top is not null, $"{renderer} draws no ink on page {page}.");
        var height = bottom - top!.Value + 1;
        Assert.True(Math.Abs(height - expected) <= 1.5, $"{renderer}'s ink on page {page} is {height} pixels high, not {expected}.");
    }
}
