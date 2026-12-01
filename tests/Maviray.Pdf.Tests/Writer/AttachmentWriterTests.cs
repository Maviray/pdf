using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

// The objects of attachments (E-05): the file stream, the file specification, the name tree and /AF.
public sealed class AttachmentWriterTests
{
    private static readonly DateTimeOffset Date = new(2026, 11, 24, 9, 0, 0, TimeSpan.FromHours(1));

    [Fact]
    public void OneAttachment()
    {
        var file = PdfFileStructure.Parse(Write(new PdfAttachment(
            "a.txt", "hello"u8.ToArray(), "text/plain", "Ein Text", AttachmentRelationship.Supplement, Date)));

        Assert.Equal(
            "4 0 obj\n<</Type /EmbeddedFile /Subtype /text#2Fplain /Params <</Size 5 /ModDate (D:20261124090000+01'00')>> /Length 5>>\n"
            + "stream\nhello\nendstream\nendobj\n",
            file.ObjectText(4));
        Assert.Equal(
            "5 0 obj\n<</Type /Filespec /F (a.txt) /UF (a.txt) /Desc (Ein Text) /AFRelationship /Supplement /EF <</F 4 0 R /UF 4 0 R>>>>\nendobj\n",
            file.ObjectText(5));
        Assert.Equal(
            "6 0 obj\n<</Type /Catalog /Pages 1 0 R /Metadata 3 0 R /Names <</EmbeddedFiles <</Names [(a.txt) 5 0 R]>>>> /AF [5 0 R]>>\nendobj\n",
            file.ObjectText(6));
    }

    [Fact]
    public void WithoutAttachmentsNothingIsWritten()
    {
        var text = Latin1(Write());

        Assert.DoesNotContain("/Names", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/AF", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/EmbeddedFile", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(AttachmentRelationship.Unspecified, "Unspecified")]
    [InlineData(AttachmentRelationship.Source, "Source")]
    [InlineData(AttachmentRelationship.Data, "Data")]
    [InlineData(AttachmentRelationship.Alternative, "Alternative")]
    [InlineData(AttachmentRelationship.Supplement, "Supplement")]
    public void EachRelationshipHasItsName(AttachmentRelationship relationship, string name) => Assert.Contains(
        $"/AFRelationship /{name} /EF",
        Latin1(Write(Text("a.txt") with { Relationship = relationship })),
        StringComparison.Ordinal);

    [Theory]
    [InlineData(null, "/UF (a.txt) /AFRelationship")]
    [InlineData("", "/UF (a.txt) /Desc () /AFRelationship")]
    [InlineData("(1)", "/UF (a.txt) /Desc (\\(1\\)) /AFRelationship")]
    [InlineData("é", "/UF (a.txt) /Desc <FEFF00E9> /AFRelationship")]
    [InlineData("<?xpacket", "/UF (a.txt) /Desc <3C3F787061636B6574> /AFRelationship")]
    public void ADescriptionIsWrittenWhenItIsSet(string? description, string expected) =>
        Assert.Contains(expected, Latin1(Write(Text("a.txt") with { Description = description })), StringComparison.Ordinal);

    [Fact]
    public void TheDateIsItsOwnOrTheDocumentsOrNone()
    {
        var documents = new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);

        Assert.Contains("/Params <</Size 5 /ModDate (D:20261124090000+01'00')>>", Latin1(Write([Text("a.txt") with { ModificationDate = Date }], documents)), StringComparison.Ordinal);
        Assert.Contains("/Params <</Size 5 /ModDate (D:20250102030405Z)>>", Latin1(Write([Text("a.txt")], documents)), StringComparison.Ordinal);
        Assert.Contains("/Params <</Size 5>>", Latin1(Write([Text("a.txt")], null)), StringComparison.Ordinal);
    }

    [Fact]
    public void AfLinksThemInTheOrderOfTheCallsAndTheTreeIsSorted() => Assert.Contains(
        "/Names <</EmbeddedFiles <</Names [(a.txt) 7 0 R (z.txt) 5 0 R]>>>> /AF [5 0 R 7 0 R]",
        Latin1(Write(Text("z.txt"), Text("a.txt"))),
        StringComparison.Ordinal);

    // ISO 32000 sorts by the bytes of the keys, and qpdf by the text they stand for. In ASCII both are the same.
    [Theory]
    [InlineData("a.txt", "a.txt")]
    [InlineData("a.txt|B.txt", "B.txt|a.txt")]
    [InlineData("ä.txt", "_.txt")]
    [InlineData("ä.txt|ö.txt", "_.txt|_.txt-2")]
    [InlineData("ä.txt|_.txt", "_.txt|_.txt-2")]
    [InlineData("_.txt-2|ä.txt|_.txt", "_.txt|_.txt-2|_.txt-3")]
    [InlineData("ä|ö|ü|ß", "_|_-2|_-3|_-4")]
    [InlineData("ä.txt|factur-x.xml|ö.txt", "_.txt|_.txt-2|factur-x.xml")]
    [InlineData("a b.txt|a(b).txt", "a b.txt|a\\(b\\).txt")]
    public void KeysAreAscii(string names, string keys)
    {
        var file = Latin1(Write([.. names.Split('|').Select(Text)]));

        Assert.Equal(keys, string.Join('|', Keys(file)));
    }

    [Fact]
    public void AnAsciiNameKeepsItsKeyWhateverTheOrder()
    {
        var first = Latin1(Write(Text("_.txt"), Text("ä.txt")));
        var second = Latin1(Write(Text("ä.txt"), Text("_.txt")));

        Assert.Contains("(_.txt) 5 0 R (_.txt-2) 7 0 R", first, StringComparison.Ordinal);
        Assert.Contains("(_.txt) 7 0 R (_.txt-2) 5 0 R", second, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmojiIsOneCharacter()
    {
        var name = char.ConvertFromUtf32(0x1F600) + ".txt";

        var file = Latin1(Write(Text(name)));

        Assert.Contains($"/F (_.txt) /UF {Serialized.Of(PdfString.FromText(name))} ", file, StringComparison.Ordinal);
        Assert.Equal(["_.txt"], Keys(file));
    }

    [Theory]
    [InlineData("~ !.txt", "~ !.txt")] // the last and the first printable ASCII characters
    [InlineData("Ağrı – Счёт.pdf", "A_r_ _ ____.pdf")]
    [InlineData(" a (1) [b] {c} #%.txt ", " a (1) [b] {c} #%.txt ")]
    public void NamesAreWrittenExactly(string name, string plain) => Assert.Contains(
        $"/F {Serialized.Of(PdfString.FromText(plain))} /UF {Serialized.Of(PdfString.FromText(name))} ",
        Latin1(Write(Text(name))),
        StringComparison.Ordinal);

    // An attached PDF has a packet of its own. A tool that scans the file from its start must find the document's first.
    [Theory]
    [InlineData(PdfConformance.None)]
    [InlineData(PdfConformance.PdfA3b)]
    public void TheMetadataComesBeforeThem(PdfConformance conformance)
    {
        var info = PdfDocumentInfo.None with { Title = "Innen" };
        var inner = Write([], null, info: info);

        var outer = Write([Text("inner.pdf") with { Content = inner }], null, conformance, PdfDocumentInfo.None with { Title = "Aussen" });

        Assert.Equal("Aussen", XmpPacketTests.Value(Encoding.UTF8.GetBytes(MetadataTests.Packet(outer)), "title"));
        Assert.Contains(">Innen<", Latin1(outer), StringComparison.Ordinal);
    }

    // The order of a conforming file: metadata, profile, output intent, then the attachments, then the catalog.
    [Fact]
    public void TheyComeAfterTheOutputIntent()
    {
        var file = PdfFileStructure.Parse(Write([Text("a.txt")], Date, PdfConformance.PdfA3b));

        Assert.Contains("/Type /Metadata", file.ObjectText(3), StringComparison.Ordinal);
        Assert.Contains("/Type /OutputIntent", file.ObjectText(5), StringComparison.Ordinal);
        Assert.Contains("/Type /EmbeddedFile", file.ObjectText(6), StringComparison.Ordinal);
        Assert.Contains("/Type /Filespec", file.ObjectText(7), StringComparison.Ordinal);
        Assert.EndsWith(
            "/OutputIntents [5 0 R] /Names <</EmbeddedFiles <</Names [(a.txt) 7 0 R]>>>> /AF [7 0 R]>>\nendobj\n",
            file.ObjectText(8),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(CompressionLevel.NoCompression)]
    [InlineData(CompressionLevel.Fastest)]
    [InlineData(CompressionLevel.Optimal)]
    [InlineData(CompressionLevel.SmallestSize)]
    public void PopplerAndQpdfReadThem(CompressionLevel level)
    {
        byte[] everyByte = [.. Enumerable.Range(0, 256).Select(value => (byte)value), .. "\r\nendstream\nendobj\n%%EOF\r"u8];
        PdfAttachment[] attachments =
        [
            Text("factur-x.xml") with { Content = "<a>\r\n</a>"u8.ToArray(), MimeType = "text/xml" },
            Text("Ağrı – Счёт.pdf"),
            Text(char.ConvertFromUtf32(0x1F600) + ".txt"),
            Text("leer.bin") with { Content = ReadOnlyMemory<byte>.Empty },
            Text("alle.bin") with { Content = everyByte },
            Text("innen.pdf") with { Content = Write(), MimeType = "application/pdf" },
        ];

        var path = GeneratedFiles.SaveAs(Write(attachments, Date, level: level), $"-{level}.pdf");

        Qpdf.Check(path);
        var files = EmbeddedFile.ReadAll(path).ToDictionary(file => file.Name, file => file.Content, StringComparer.Ordinal);
        Assert.Equal(attachments.Select(attachment => attachment.FileName).Order(StringComparer.Ordinal), files.Keys.Order(StringComparer.Ordinal));
        Assert.All(attachments, attachment => Assert.Equal(attachment.Content.ToArray(), files[attachment.FileName]));
    }

    private static PdfAttachment Text(string name) =>
        new(name, "hello"u8.ToArray(), "text/plain", null, AttachmentRelationship.Unspecified, null);

    private static IEnumerable<string> Keys(string file)
    {
        var tree = Regex.Match(file, @"/EmbeddedFiles <</Names \[(.*?)\]>>>> /AF", RegexOptions.Singleline).Groups[1].Value;
        return Regex.Matches(tree, @"\(((?:[^()\\]|\\.)*)\) \d+ 0 R").Select(match => match.Groups[1].Value);
    }

    private static byte[] Write(params PdfAttachment[] attachments) => Write(attachments, null);

    private static byte[] Write(
        PdfAttachment[] attachments,
        DateTimeOffset? creationDate,
        PdfConformance conformance = PdfConformance.None,
        PdfDocumentInfo? info = null,
        CompressionLevel level = CompressionLevel.NoCompression)
    {
        using var stream = new MemoryStream();
        var options = new PdfWriterOptions
        {
            FileId = new byte[16],
            CompressionLevel = level,
            Conformance = conformance,
            Info = (info ?? PdfDocumentInfo.None) with { CreationDate = creationDate },
            Attachments = attachments,
        };
        using (var document = new PdfDocumentWriter(stream, options))
        {
            document.EndPage(document.BeginPage(595.2756, 841.8898));
            document.Close();
        }

        return stream.ToArray();
    }

    private static string Latin1(byte[] file) => Encoding.Latin1.GetString(file);
}
