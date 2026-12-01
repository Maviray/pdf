using System.IO.Compression;
using System.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

// What a conformance adds to a file (E-02, E-03): the PDF/A identification, and the output intent with the sRGB profile.
public sealed class PdfConformanceTests
{
    [Theory]
    [InlineData(PdfConformance.PdfA2b)]
    [InlineData(PdfConformance.PdfA3b)]
    public void TheOutputIntentFollowsTheMetadata(PdfConformance conformance)
    {
        var file = PdfFileStructure.Parse(Write(conformance));

        Assert.StartsWith("3 0 obj\n<</Type /Metadata /Subtype /XML /Length ", file.ObjectText(3), StringComparison.Ordinal);
        Assert.StartsWith("4 0 obj\n<</N 3 /Length 2524>>\nstream\n", file.ObjectText(4), StringComparison.Ordinal);
        Assert.Equal(
            "5 0 obj\n<</Type /OutputIntent /S /GTS_PDFA1 /OutputConditionIdentifier (sRGB IEC61966-2.1) "
            + "/Info (sRGB IEC61966-2.1) /DestOutputProfile 4 0 R>>\nendobj\n",
            file.ObjectText(5));
        Assert.Equal(
            "6 0 obj\n<</Type /Catalog /Pages 1 0 R /Metadata 3 0 R /OutputIntents [5 0 R]>>\nendobj\n",
            file.ObjectText(6));
        Assert.Contains("/Root 6 0 R", file.Trailer, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2")]
    [InlineData(PdfConformance.PdfA3b, "3")]
    public void ThePacketIdentifiesThePart(PdfConformance conformance, string part)
    {
        var packet = Encoding.UTF8.GetBytes(MetadataTests.Packet(Write(conformance)));

        Assert.Equal(part, XmpPacketTests.Value(packet, "part"));
        Assert.Equal("B", XmpPacketTests.Value(packet, "conformance"));
    }

    [Theory]
    [InlineData(CompressionLevel.NoCompression)]
    [InlineData(CompressionLevel.Optimal)]
    public void TheProfileIsWrittenUnchanged(CompressionLevel level)
    {
        var bytes = Write(PdfConformance.PdfA2b, level);
        var file = PdfFileStructure.Parse(bytes);

        // Sliced out of the bytes by the object's own frame: the profile may hold any byte.
        var start = checked((int)file.Offsets[4]);
        var end = checked((int)file.Offsets[5]);
        var text = file.Text[start..end];
        var dataStart = start + text.IndexOf("stream\n", StringComparison.Ordinal) + "stream\n".Length;
        var dataEnd = start + text.LastIndexOf("\nendstream\nendobj\n", StringComparison.Ordinal);
        var data = bytes[dataStart..dataEnd];
        if (level != CompressionLevel.NoCompression)
        {
            using var inflater = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
            using var inflated = new MemoryStream();
            inflater.CopyTo(inflated);
            data = inflated.ToArray();
        }

        Assert.Equal(File.ReadAllBytes(Maviray.Pdf.Tests.Text.RepositoryFiles.PathOf("src/Maviray.Pdf/Writer/sRGB.icc")), data);
    }

    [Fact]
    public void WithoutAConformanceNothingIsWritten()
    {
        var text = Encoding.Latin1.GetString(Write(PdfConformance.None));

        Assert.DoesNotContain("/OutputIntent", text, StringComparison.Ordinal);
        Assert.DoesNotContain("pdfaid", text, StringComparison.Ordinal);
        Assert.DoesNotContain("acsp", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void AnUndefinedConformanceThrows(int conformance) => Assert.Throws<ArgumentOutOfRangeException>(() =>
        new PdfFileWriter(new MemoryStream(), new PdfWriterOptions { Conformance = (PdfConformance)conformance }));

    private static byte[] Write(PdfConformance conformance, CompressionLevel level = CompressionLevel.NoCompression)
    {
        using var stream = new MemoryStream();
        var options = new PdfWriterOptions { FileId = new byte[16], CompressionLevel = level, Conformance = conformance };
        using (var document = new PdfDocumentWriter(stream, options))
        {
            document.EndPage(document.BeginPage(595.2756, 841.8898));
            document.Close();
        }

        return stream.ToArray();
    }
}
