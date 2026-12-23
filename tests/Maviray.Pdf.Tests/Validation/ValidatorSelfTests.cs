using System.IO.Compression;
using System.Text;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fluent;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Writer;
using Xunit.Sdk;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Proves that each validator helper can fail. Each test locates its tool first, so a missing tool skips the test
/// instead of letting the skip satisfy the assertion.
/// </summary>
public sealed class ValidatorSelfTests
{
    [Fact]
    public void FontToolsRejectsAFileThatIsNotAFont()
    {
        FontTools.Python();
        var path = GeneratedFiles.SaveAs(new byte[100], ".ttf");

        Assert.ThrowsAny<XunitException>(() => FontTools.Dump(path));
    }

    [Fact]
    public void FontToolsRejectsASubsetWithTheWrongGlyphs()
    {
        FontTools.Python();
        var font = new TestFontBuilder().Build();
        var original = GeneratedFiles.SaveAs(font, "-original.ttf");
        var subset = GeneratedFiles.SaveAs(FontSubsetter.Build(TrueTypeFont.Load(font), [0, 2, 3]).Data.ToArray(), "-subset.ttf");

        Assert.ThrowsAny<XunitException>(() => FontTools.CheckSubset(original, subset, [0, 3, 2]));
    }

    [Fact]
    public void FontToolsRejectsASubsetWithABadChecksum()
    {
        FontTools.Python();
        var font = new TestFontBuilder().Build();
        var bytes = FontSubsetter.Build(TrueTypeFont.Load(font), [0, 2, 3]).Data.ToArray();
        // The stored checksum of 'glyf', not its data: only checksum checking can notice this file is wrong.
        var record = 12 + (16 * new TestFontFile(bytes).Tags.ToList().IndexOf("glyf"));
        bytes[record + 4] ^= 0xFF;
        var original = GeneratedFiles.SaveAs(font, "-original.ttf");
        var subset = GeneratedFiles.SaveAs(bytes, "-subset.ttf");

        Assert.ThrowsAny<XunitException>(() => FontTools.CheckSubset(original, subset, [0, 2, 3]));
    }

    [Fact]
    public void PdffontsReportsHelveticaAsNotEmbedded()
    {
        ExternalTool.Locate("pdffonts");
        var path = GeneratedFiles.Save(PdfDocumentWriterTests.Write(document =>
        {
            var page = document.BeginPage(200, 200);
            page.Content.BeginText().SetFont(StandardFont.Helvetica, 12).ShowText("Hello").EndText();
            document.EndPage(page);
        }));

        var font = Assert.Single(Poppler.ListFonts(path));

        Assert.Equal("Helvetica", font.Name);
        Assert.False(font.Embedded);
    }

    [Fact]
    public void QpdfRejectsAFileWithAWrongStartxref()
    {
        ExternalTool.Locate("qpdf");
        var text = Encoding.Latin1.GetString(BlankPage());
        var keyword = text.LastIndexOf("startxref\n", StringComparison.Ordinal) + "startxref\n".Length;
        var path = GeneratedFiles.Save(Encoding.Latin1.GetBytes(text[..keyword] + "0\n%%EOF\n"));

        Assert.ThrowsAny<XunitException>(() => Qpdf.Check(path));
    }

    // A JPEG whose scan isn't real: Check decodes it and warns, and CheckStructure, which decodes nothing, accepts the file
    // (P2.11 review).
    [Fact]
    public void QpdfCheckStructureAcceptsAFileWhoseJpegIsntReal()
    {
        var path = GeneratedFiles.Save(WithMadeUpJpeg());

        Assert.ThrowsAny<XunitException>(() => Qpdf.Check(path));
        Qpdf.CheckStructure(path);
    }

    [Fact]
    public void QpdfCheckStructureRejectsAStreamWithAWrongLength()
    {
        var file = WithMadeUpJpeg();
        var text = Encoding.Latin1.GetString(file);
        var length = System.Text.RegularExpressions.Regex.Match(text, "/Subtype /Image [^>]*/Length (\\d+)");
        Assert.True(length.Success);
        var wrong = text[..length.Groups[1].Index] + (int.Parse(length.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) + 3)
            + text[(length.Groups[1].Index + length.Groups[1].Length)..];
        var path = GeneratedFiles.Save(Encoding.Latin1.GetBytes(wrong));

        Assert.ThrowsAny<XunitException>(() => Qpdf.CheckStructure(path));
    }

    // A content stream with an unknown operator: poppler renders the page and exits with 0, but reports a syntax error on
    // stderr. Only the stderr check can fail this file, so "exited with 0" in the message proves that check caught it.
    // (A wrong startxref doesn't work here: poppler 26.01 repairs it without a word.)
    [Fact]
    public void PopplerRejectsAFileItCanRenderButComplainsAbout()
    {
        ExternalTool.Locate("pdftoppm");
        var path = GeneratedFiles.Save(PageWithContent("xyz\n"u8.ToArray()));

        var error = Assert.ThrowsAny<XunitException>(() => Poppler.Render(path));

        Assert.Contains("exited with 0", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PopplerRejectsAFileThatIsNotAPdf()
    {
        ExternalTool.Locate("pdftoppm");
        var path = GeneratedFiles.Save("not a pdf"u8.ToArray());

        Assert.ThrowsAny<XunitException>(() => Poppler.Render(path));
    }

    [Fact]
    public void ExtractTextReadsNothingFromABlankPage()
    {
        var path = GeneratedFiles.Save(BlankPage());

        Assert.Equal("", Poppler.ExtractText(path));
    }

    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void VeraPdfAcceptsAConformingPage(PdfConformance conformance, string flavour)
    {
        VeraPdf.Locate();

        VeraPdf.Check(GeneratedFiles.Save(ConformingPage(conformance)), flavour);
    }

    [Fact]
    public void VeraPdfRejectsAFileWithoutMetadata()
    {
        VeraPdf.Locate();
        var path = GeneratedFiles.Save(Replaced(ConformingPage(PdfConformance.PdfA2b), "0 R /Metadata ", "0 R /Metadatx "));

        Assert.False(VeraPdf.Validate(path, "2b").Compliant);
        Assert.ThrowsAny<XunitException>(() => VeraPdf.Check(path, "2b"));
    }

    [Fact]
    public void VeraPdfRejectsAFileWithoutAnOutputIntent()
    {
        VeraPdf.Locate();
        var path = GeneratedFiles.Save(Replaced(ConformingPage(PdfConformance.PdfA2b), "/OutputIntents ", "/OutputIntentx "));

        Assert.Equal(["6.2.4.3-2"], VeraPdf.Validate(path, "2b").FailedRules);
        Assert.ThrowsAny<XunitException>(() => VeraPdf.Check(path, "2b"));
    }

    // What makes an attachment valid in PDF/A-3: its relationship, its link from the document, and its MIME type.
    [Theory]
    [InlineData("/AFRelationship ", "/AFRelationshix ", "6.8-3")]
    [InlineData("/AF [", "/AX [", "6.8-4")]
    [InlineData("/Subtype /text#2Fxml", "/Subtypx /text#2Fxml", "6.8-1")]
    public void VeraPdfRejectsAnIncompleteAttachment(string old, string changed, string rule)
    {
        VeraPdf.Locate();
        var attachment = new PdfAttachment("a.xml", "<a/>"u8.ToArray(), "text/xml", null, AttachmentRelationship.Data, null);
        var path = GeneratedFiles.Save(Replaced(ConformingPage(PdfConformance.PdfA3b, attachment), old, changed));

        Assert.Equal([rule], VeraPdf.Validate(path, "3b").FailedRules);
        Assert.ThrowsAny<XunitException>(() => VeraPdf.Check(path, "3b"));
    }

    [Fact]
    public void VeraPdfRejectsTheOtherPart()
    {
        VeraPdf.Locate();
        var path = GeneratedFiles.Save(ConformingPage(PdfConformance.PdfA2b));

        Assert.ThrowsAny<XunitException>(() => VeraPdf.Check(path, "3b"));
    }

    [Fact]
    public void VeraPdfRejectsAFileThatIsNotAPdf()
    {
        VeraPdf.Locate();
        var path = GeneratedFiles.Save("not a pdf"u8.ToArray());

        Assert.ThrowsAny<XunitException>(() => VeraPdf.Check(path, "2b"));
    }

    // A line of Noto Sans in a colour, uncompressed, so its dictionaries can be changed as text.
    private static byte[] ConformingPage(PdfConformance conformance, params PdfAttachment[] attachments)
    {
        var destination = new MemoryStream();
        var options = new PdfWriterOptions
        {
            CompressionLevel = CompressionLevel.NoCompression,
            Conformance = conformance,
            Attachments = attachments,
        };
        using (var document = new PdfDocumentWriter(destination, options))
        {
            var font = document.EmbedFont(TestFonts.NotoSans("Regular"));
            var page = document.BeginPage(595, 842);
            var cids = "Rechnung".Select(letter => font.Encode(font.Font.GetGlyphId(letter), letter)).ToArray();
            page.Content.SetFillColor(new RgbColor(0.2, 0.4, 0.6)).BeginText().SetFont(font, 12)
                .SetTextMatrix(1, 0, 0, 1, 72, 700).ShowGlyphs(cids).EndText();
            document.EndPage(page);
            document.Close();
        }

        return destination.ToArray();
    }

    // As many bytes as before, so every offset still holds. The text must be in the file exactly once.
    private static byte[] Replaced(byte[] file, string old, string changed)
    {
        Assert.Equal(old.Length, changed.Length);
        var text = Encoding.Latin1.GetString(file);
        Assert.Equal(text.IndexOf(old, StringComparison.Ordinal), text.LastIndexOf(old, StringComparison.Ordinal));
        Assert.Contains(old, text, StringComparison.Ordinal);
        return Encoding.Latin1.GetBytes(text.Replace(old, changed, StringComparison.Ordinal));
    }

    // Built with the file writer directly, because the document writer gets content streams only in P0.3.
    private static byte[] PageWithContent(byte[] content)
    {
        var destination = new MemoryStream();
        var options = new PdfWriterOptions { CompressionLevel = CompressionLevel.NoCompression };
        using (var file = new PdfFileWriter(destination, options))
        {
            var pages = file.Reserve();
            var contents = file.Write(new PdfStream(new PdfDictionary(), content));
            var page = file.Write(new PdfDictionary()
                .Set(PdfName.Type, PdfName.Page)
                .Set(PdfName.Parent, pages)
                .Set(PdfName.MediaBox, new PdfArray(new PdfInteger(0), new PdfInteger(0), new PdfInteger(100), new PdfInteger(100)))
                .Set(PdfName.Resources, new PdfDictionary())
                .Set(new PdfName("Contents"), contents));
            file.Write(pages, new PdfDictionary()
                .Set(PdfName.Type, PdfName.Pages)
                .Set(PdfName.Kids, new PdfArray(page))
                .Set(PdfName.Count, new PdfInteger(1)));
            file.Close(file.Write(new PdfDictionary().Set(PdfName.Type, PdfName.Catalog).Set(PdfName.Pages, pages)));
        }

        return destination.ToArray();
    }

    private static byte[] WithMadeUpJpeg() => Document.Create(document => document.Page(page => page.Content()
        .Image(new Imaging.TestJpegBuilder().Tables().Frame(48, 32).Scan(1, 2, 3).End().Build()))).ToBytes();

    [Fact]
    public void TheObjectStreamsCheckPassesAFileWithObjectStreams()
    {
        var plainPath = GeneratedFiles.SaveAs(ObjectStreamsSettingTests.Sample(_ => { }).ToBytes(), "-without.pdf");

        ObjectStreamsCheck.Check(plainPath, ObjectStreamsSettingTests.Sample(settings => settings.ObjectStreams()).ToBytes(), [Renderer.Poppler, Renderer.Pdfium]);
    }

    [Fact]
    public void TheObjectStreamsCheckFailsAPlainFile()
    {
        ExternalTool.Locate("qpdf");
        var plain = ObjectStreamsSettingTests.Sample(_ => { }).ToBytes();
        var plainPath = GeneratedFiles.SaveAs(plain, "-without.pdf");

        var error = Assert.ThrowsAny<XunitException>(() => ObjectStreamsCheck.Check(plainPath, plain, [Renderer.Poppler]));

        Assert.Matches(@"Object \d+ of .* isn't a stream, and isn't in an object stream\.", error.Message);
    }

    [Fact]
    public void TheObjectStreamsCheckFailsADifferentPage()
    {
        ExternalTool.Locate("qpdf");
        ExternalTool.Locate("pdftoppm");
        Pdfium.Versions();
        var plainPath = GeneratedFiles.SaveAs(ObjectStreamsSettingTests.Sample(_ => { }).ToBytes(), "-without.pdf");
        var other = ObjectStreamsSettingTests.Sample(
            settings => settings.ObjectStreams(),
            ObjectStreamsSettingTests.Paragraph.Replace("indexes", "lists", StringComparison.Ordinal)).ToBytes();

        var error = Assert.ThrowsAny<XunitException>(() => ObjectStreamsCheck.Check(plainPath, other, [Renderer.Poppler, Renderer.Pdfium]));

        Assert.Contains("page 1, Poppler; page 1, Pdfium", error.Message, StringComparison.Ordinal);
    }

    private static byte[] BlankPage() =>
        PdfDocumentWriterTests.Write(document => document.EndPage(document.BeginPage(595.2756, 841.8898)), CompressionLevel.Optimal);
}
