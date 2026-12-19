using System.Buffers.Binary;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Documents from faces of collections (spec FC-01; P3.26 plan, Task 3): a face draws, byte for byte, as its own file
// does, alone and beside another face of its collection; a whole face embeds its own file; and qpdf, pdffonts,
// pdftotext, PDFium and veraPDF accept them.
public sealed class CollectionDocumentTests
{
    // Ruling 12's line.
    private const string Line = "Gr\u00FC\u00DFe aus K\u00F6ln: office affluent AVATAR 2026";

    [Theory]
    [InlineData("ttc", 0)]
    [InlineData("ttc", 1)]
    [InlineData("otc", 0)]
    [InlineData("otc", 1)]
    public void AFaceDrawsAsItsOwnFileDoes(string collection, int faceIndex)
    {
        var (path, files) = Collection(collection);
        var weight = faceIndex == 0 ? FontWeight.Normal : FontWeight.Bold;

        var fromFace = Draw(new FontRegistry().Register("F", path, faceIndex), weight);
        var fromFile = Draw(new FontRegistry().Register("F", files[faceIndex]), weight);

        Assert.Equal(fromFile, fromFace);
    }

    // The faces of one collection share tables, as Noto Serif's share GSUB, cmap, maxp and post (P3.26 plan, Review
    // Focus 1).
    [Theory]
    [InlineData("ttc")]
    [InlineData("otc")]
    public void TwoFacesOfOneCollectionDrawAsTheirFilesDo(string collection)
    {
        var (path, files) = Collection(collection);

        var fromFaces = Draw(new FontRegistry().Register("F", path, 0).Register("F", path, 1), FontWeight.Normal, FontWeight.Bold);
        var fromFiles = Draw(new FontRegistry().Register("F", files[0]).Register("F", files[1]), FontWeight.Normal, FontWeight.Bold);

        Assert.Equal(fromFiles, fromFaces);
    }

    // A face whose fsType forbids subsetting embeds whole, as its own file, not the collection (spec F-11, FC-01).
    [Fact]
    public void AWholeFaceEmbedsItsOwnFile()
    {
        var bold = File.ReadAllBytes(TestFonts.DejaVuSansPath("Bold"));
        var os2 = TableDirectory.Read(bold).RangeOf("OS/2").Offset;
        BinaryPrimitives.WriteUInt16BigEndian(bold.AsSpan(os2 + 8), 0x0100);
        var collection = new TestCollectionBuilder().Face(File.ReadAllBytes(TestFonts.DejaVuSansPath("Regular"))).Face(bold).Build();
        var path = GeneratedFiles.Save(Draw(new FontRegistry().Register("F", collection, 1), FontWeight.Bold));

        var file = Assert.Single(Qpdf.FontFiles(path));

        Assert.Equal("FontFile2", file.Key);
        Assert.Equal(FontCollection.FaceFile(collection, 1), file.Data);
        Assert.Equal(TableDirectory.Read(bold).Tags, TableDirectory.Read(file.Data).Tags);
        Assert.Equal(19, TableDirectory.Read(file.Data).Tags.Count);
        var font = Assert.Single(Poppler.ListFonts(path));
        Assert.Equal(("DejaVuSans-Bold", "CID TrueType"), (font.Name, font.Type));
        Assert.True(font.Embedded, "pdffonts reports the face as not embedded.");
        Assert.False(font.Subset, "pdffonts reports the whole face as a subset.");
        Assert.True(font.Unicode, "pdffonts reports the face as not Unicode-mapped.");
        // At 14 points, DejaVu Sans Bold wraps the line before "2026" on an A5 page, so the break copies out as a space.
        Assert.Equal(Line, Poppler.ExtractText(path).ReplaceLineEndings(" "));
        Assert.Contains(Line, Pdfium.Text(path, 1).ReplaceLineEndings(" "), StringComparison.Ordinal);
        VeraPdf.Check(path, "2b");
    }

    [Fact]
    public void FacesFromCollectionsPassVeraPdf()
    {
        var fonts = new FontRegistry()
            .Register("DejaVu", TestFonts.DejaVuSansCollectionPath(), 1)
            .Register("Noto", TestFonts.NotoSerifCollectionPath(), 1);
        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(fonts).Deterministic().Conformance(PdfConformance.PdfA2b));
            document.Page(page =>
            {
                page.Size(PageSize.A5);
                page.Margin(36);
                page.Content().Column(column =>
                {
                    column.Item().Text(Line).FontFamily("DejaVu").FontSize(14).Bold();
                    column.Item().Text(Line).FontFamily("Noto").FontSize(14).Bold();
                });
            });
        }).ToBytes());

        Qpdf.Check(path);
        VeraPdf.Check(path, "2b");
        var reports = Poppler.ListFonts(path);
        Assert.Equal(["CID TrueType", "CID Type 0C"], reports.Select(font => font.Type).Order());
        Assert.All(reports, font =>
        {
            Assert.True(font.Embedded, $"pdffonts reports {font.Name} as not embedded.");
            Assert.True(font.Subset, $"pdffonts reports {font.Name} as not subset.");
            Assert.True(font.Unicode, $"pdffonts reports {font.Name} as not Unicode-mapped.");
        });
    }

    // A collection's path, and its faces' own files, in index order.
    private static (string Path, string[] Files) Collection(string collection) => collection == "ttc"
        ? (TestFonts.DejaVuSansCollectionPath(), [TestFonts.DejaVuSansPath("Regular"), TestFonts.DejaVuSansPath("Bold")])
        : (TestFonts.NotoSerifCollectionPath(), [TestFonts.NotoSerifPath("Regular"), TestFonts.NotoSerifPath("Bold")]);

    // The line in family "F", once in each weight, on a PDF/A-2b A5 page.
    private static byte[] Draw(FontRegistry fonts, params FontWeight[] weights) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(fonts).Deterministic().Conformance(PdfConformance.PdfA2b));
        document.Page(page =>
        {
            page.Size(PageSize.A5);
            page.Margin(36);
            page.Content().Column(column =>
            {
                foreach (var weight in weights)
                {
                    column.Item().Text(Line).FontFamily("F").FontSize(14).Weight(weight);
                }
            });
        });
    }).ToBytes();
}
