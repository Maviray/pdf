using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

// The Info dictionary, the catalog's language and title display (L-12), deterministic mode's hashed ID (L-13), and the
// metadata stream (E-02).
public sealed class MetadataTests
{
    internal static readonly PdfDocumentInfo Full = new(
        "Fatura – Счёт № 42",
        "Ayşe Yılmaz",
        "Rechnung",
        "Rechnung, November",
        "Maviray.Pdf.Tests",
        new DateTimeOffset(2026, 11, 23, 14, 5, 0, TimeSpan.FromHours(1)));

    [Fact]
    public void TheInfoDictionaryHoldsWhatIsSet()
    {
        var path = GeneratedFiles.Save(Write(Full, compression: CompressionLevel.Optimal));

        var info = Poppler.Info(path);

        Assert.Equal(Full.Title, info["Title"]);
        Assert.Equal(Full.Author, info["Author"]);
        Assert.Equal("Rechnung", info["Subject"]);
        Assert.Equal("Rechnung, November", info["Keywords"]);
        Assert.Equal("Maviray.Pdf.Tests", info["Creator"]);
        Qpdf.Check(path);
    }

    [Fact]
    public void ProducerIsAlwaysWritten()
    {
        var path = GeneratedFiles.Save(Write(null));

        Assert.Equal("Maviray.Pdf " + PackageVersion.Value, Poppler.Info(path)["Producer"]);
    }

    [Fact]
    public void TheCreationDateIsWrittenWithItsOffset() =>
        Assert.Contains("/CreationDate (D:20261123140500+01'00')", Text(Write(Full)), StringComparison.Ordinal);

    [Fact]
    public void UnsetValuesArentWritten()
    {
        var text = Text(Write(new PdfDocumentInfo("Only a title", null, null, null, null, null)));

        Assert.Contains("/Title (Only a title)", text, StringComparison.Ordinal);
        foreach (var key in new[] { "/Author", "/Subject", "/Keywords", "/Creator", "/CreationDate" })
        {
            Assert.DoesNotContain(key, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheInfoDictionaryReplacesWhatXmlCantHold()
    {
        var text = Text(Write(new PdfDocumentInfo("a\u0000", "b\u0001", "c\u0002", "d\u0003", "e\u0004", null)));

        foreach (var (key, value) in new[] { ("Title", "a"), ("Author", "b"), ("Subject", "c"), ("Keywords", "d"), ("Creator", "e") })
        {
            Assert.Contains($"/{key} {Serialized.Of(PdfString.FromText(value + "\uFFFD"))}", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void LangAndDisplayDocTitleOnlyWhenSet()
    {
        var with = Text(Write(Full, language: "de-DE"));
        var without = Text(Write(null));

        Assert.Contains("/Lang (de-DE)", with, StringComparison.Ordinal);
        Assert.Contains("/ViewerPreferences <</DisplayDocTitle true>>", with, StringComparison.Ordinal);
        Assert.DoesNotContain("/Lang", without, StringComparison.Ordinal);
        Assert.DoesNotContain("/ViewerPreferences", without, StringComparison.Ordinal);
    }

    [Fact]
    public void DisplayDocTitleFollowsTheTitleAlone()
    {
        var titleOnly = Text(Write(Full));
        var languageOnly = Text(Write(Full with { Title = null }, language: "de-DE"));

        Assert.Contains("/ViewerPreferences <</DisplayDocTitle true>>", titleOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("/Lang", titleOnly, StringComparison.Ordinal);
        Assert.Contains("/Lang (de-DE)", languageOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("/ViewerPreferences", languageOnly, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, 0, "D:20261123140500+01'00'")]
    [InlineData(-5, -30, "D:20261123140500-05'30'")]
    [InlineData(0, 0, "D:20261123140500Z")]
    public void TheDateFormat(int hours, int minutes, string expected) =>
        Assert.Equal(expected, PdfDate.Format(new DateTimeOffset(2026, 11, 23, 14, 5, 0, new TimeSpan(hours, minutes, 0))));

    [Fact]
    public void AHashedIdIsTheSha256OfTheFileBeforeTheTrailer()
    {
        var file = Write(Full, hashed: true);
        var text = Text(file);
        var trailer = text.IndexOf("trailer\n", StringComparison.Ordinal);

        var expected = Convert.ToHexString(SHA256.HashData(file.AsSpan(0, trailer)).AsSpan(0, 16));

        Assert.Contains($"/ID [<{expected}> <{expected}>]", text, StringComparison.Ordinal);
        Assert.Equal(file, Write(Full, hashed: true));
    }

    [Fact]
    public void AHashedIdAndAGivenIdCantBeCombined() =>
        Assert.Throws<ArgumentException>(() => new PdfDocumentWriter(new MemoryStream(), new PdfWriterOptions { HashedFileId = true, FileId = new byte[16] }));

    [Theory]
    [InlineData(CompressionLevel.NoCompression)]
    [InlineData(CompressionLevel.Fastest)]
    [InlineData(CompressionLevel.Optimal)]
    [InlineData(CompressionLevel.SmallestSize)]
    public void ThePacketIsReadableAtEveryCompressionLevel(CompressionLevel level)
    {
        var file = Write(Full, language: "tr-TR", compression: level);

        Assert.Equal(Encoding.UTF8.GetString(XmpPacket.Write(Full, "tr-TR", PdfConformance.None, null)), Packet(file));
    }

    [Fact]
    public void QpdfAndPopplerReadThePacket()
    {
        var path = GeneratedFiles.Save(Write(Full, language: "tr-TR", compression: CompressionLevel.Optimal));
        var packet = Packet(File.ReadAllBytes(path));

        Qpdf.Check(path);
        Assert.Equal(packet, Qpdf.StreamData(path, 3));
        Assert.Equal(packet, Poppler.Metadata(path));
    }

    // Tools find the packet by scanning the file, forwards or backwards, so a text must never look like one (E-02).
    [Fact]
    public void ATextThatIsAPacketIsntFoundAsOne()
    {
        const string Fake = "<?xpacket begin=\"\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\"/><?xpacket end=\"w\"?>";

        var file = Write(new PdfDocumentInfo(Fake, Fake, Fake, Fake, Fake, null));

        Assert.Single(Regex.Matches(Text(file), "<\\?xpacket begin="));
        Assert.Single(Regex.Matches(Text(file), "<\\?xpacket end="));
        Assert.Equal(Fake, XmpPacketTests.Value(Encoding.UTF8.GetBytes(Packet(file)), "title"));
        foreach (var key in new[] { "Title", "Author", "Subject", "Keywords", "Creator" })
        {
            Assert.Contains($"/{key} <{Convert.ToHexString(Encoding.ASCII.GetBytes(Fake))}>", Text(file), StringComparison.Ordinal);
        }
    }

    // The caller's text, in the Info dictionary and in the packet. Control characters and half a pair become U+FFFD in both.
    [Fact]
    public void TheInfoDictionaryAndThePacketSayTheSame()
    {
        (string Text, string Expected)[] texts =
        [
            ("Rechnung", "Rechnung"),
            ("a\r\nb\rc\nd", "a\r\nb\rc\nd"),
            ("<&]]>", "<&]]>"),
            ("", ""),
            ("a\0b", "a\uFFFDb"),
            ("cut " + (char)0xD83D, "cut \uFFFD"),
            ("\U0001F600", "\U0001F600"),
            ("(x\\y)", "(x\\y)"),
        ];
        foreach (var (text, expected) in texts)
        {
            var file = Write(new PdfDocumentInfo(text, text, text, text, text, null));

            foreach (var (key, name) in new[] { ("Title", "title"), ("Author", "creator"), ("Subject", "description"), ("Keywords", "Keywords"), ("Creator", "CreatorTool") })
            {
                Assert.Contains($"/{key} {Serialized.Of(PdfString.FromText(expected))}", Text(file), StringComparison.Ordinal);
                Assert.Equal(expected, XmpPacketTests.Value(Encoding.UTF8.GetBytes(Packet(file)), name));
            }
        }
    }

    /// <summary>The XMP packet as it stands in the file, which its tools find by its first and last line.</summary>
    internal static string Packet(byte[] file)
    {
        var begin = file.AsSpan().IndexOf("<?xpacket begin"u8);
        var end = file.AsSpan().IndexOf("<?xpacket end=\"w\"?>"u8) + "<?xpacket end=\"w\"?>".Length;
        Assert.True(begin >= 0 && end > begin, "The file has no XMP packet.");
        return Encoding.UTF8.GetString(file, begin, end - begin);
    }

    private static byte[] Write(PdfDocumentInfo? info, string? language = null, bool hashed = false, CompressionLevel compression = CompressionLevel.NoCompression)
    {
        var options = new PdfWriterOptions { Info = info, Language = language, HashedFileId = hashed, CompressionLevel = compression, FileId = hashed ? null : new byte[16] };
        using var stream = new MemoryStream();
        using (var document = new PdfDocumentWriter(stream, options))
        {
            var page = document.BeginPage(595.2756, 841.8898);
            document.EndPage(page);
            document.Close();
        }

        return stream.ToArray();
    }

    private static string Text(byte[] file) => Encoding.Latin1.GetString(file);
}
