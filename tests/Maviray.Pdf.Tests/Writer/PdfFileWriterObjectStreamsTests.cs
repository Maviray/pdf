using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

/// <summary>The file writer with object streams on (spec OS-01, OS-02).</summary>
public sealed class PdfFileWriterObjectStreamsTests
{
    private const int HeaderLength = 15;

    private const string FixedIdHex = "000102030405060708090A0B0C0D0E0F";

    private static readonly byte[] ZeroId = new byte[16];

    private static readonly byte[] FixedId = [.. Enumerable.Range(0, 16).Select(i => (byte)i)];

    private static readonly Regex IdPattern = new(@"/ID \[<([0-9A-F]{32})> <([0-9A-F]{32})>\]", RegexOptions.CultureInvariant);

    private static readonly PdfName K = new("K");

    [Fact]
    public void ObjectStreamsAreOffByDefault()
    {
        var text = Encoding.Latin1.GetString(PdfFileWriterTests.WriteFile(writer => writer.Write(new PdfDictionary()), ZeroId));

        Assert.False(new PdfWriterOptions().ObjectStreams);
        Assert.Contains("\nxref\n", text, StringComparison.Ordinal);
        Assert.Contains("\ntrailer\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/ObjStm", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/XRef", text, StringComparison.Ordinal);
    }

    // Plan ruling 1: the root goes into object stream 2, written at close, and the cross-reference stream is object 3.
    [Fact]
    public void AOneObjectFileIsLaidOutAsOs01Says()
    {
        var file = WriteFile(writer => writer.Write(new PdfDictionary()));

        var objectStream = Latin1("2 0 obj\n<</Type /ObjStm /N 1 /First 4 /Length 9>>\nstream\n1 0\n<<>>\n\nendstream\nendobj\n");
        var crossReference = HeaderLength + objectStream.Length;
        Assert.InRange(crossReference, 0, 255);
        var zeros = new string('0', 32);
        var expected = new MemoryStream();
        expected.Write("%PDF-1.7\n%"u8);
        expected.Write([0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n']);
        expected.Write(objectStream);
        expected.Write(Latin1($"3 0 obj\n<</Type /XRef /Size 4 /W [1 1 2] /Root 1 0 R /ID [<{zeros}> <{zeros}>] /Length 16>>\nstream\n"));
        expected.Write([0x00, 0x00, 0xFF, 0xFF, 0x02, 0x02, 0x00, 0x00, 0x01, HeaderLength, 0x00, 0x00, 0x01, (byte)crossReference, 0x00, 0x00]);
        expected.Write(Latin1($"\nendstream\nendobj\nstartxref\n{crossReference}\n%%EOF\n"));

        Assert.Equal(expected.ToArray(), file);
    }

    [Fact]
    public void AnObjectStreamHoldsAtMost100Objects()
    {
        var file = ObjectStreamFile.Parse(WriteFile(writer =>
        {
            for (var i = 1; i <= 250; i++)
            {
                writer.Write(Keyed(i));
            }

            return writer.Write(new PdfDictionary());
        }));

        var streams = Enumerable.Range(0, file.Entries.Count)
            .Where(number => file.Entries[number].Type == 2)
            .GroupBy(number => file.Entries[number].Field2)
            .OrderBy(group => group.Key)
            .ToList();
        Assert.Equal(new[] { 100, 100, 51 }, streams.Select(group => group.Count()));
        foreach (var group in streams)
        {
            var (dictionary, _, pairs) = file.ObjectStream(checked((int)group.Key));
            Assert.Contains($"/N {group.Count()} ", dictionary, StringComparison.Ordinal);
            Assert.Equal(group, pairs.Select(pair => pair.Number));
            Assert.Equal(Enumerable.Range(0, group.Count()), group.Select(number => file.Entries[number].Field3));
        }
    }

    [Fact]
    public void AnObjectStreamIsWrittenWhenItFills()
    {
        using var writer = new PdfFileWriter(new MemoryStream(), Options());
        for (var i = 0; i < 99; i++)
        {
            writer.Write(new PdfDictionary());
        }

        Assert.Equal(HeaderLength, writer.Position);

        writer.Write(new PdfDictionary());

        Assert.True(writer.Position > HeaderLength, "The full object stream wasn't written when its 100th object was.");
    }

    [Fact]
    public void TheLastObjectStreamIsWrittenAtClose()
    {
        var file = ObjectStreamFile.Parse(WriteFile(writer =>
        {
            for (var i = 0; i < 5; i++)
            {
                writer.Write(new PdfDictionary());
            }

            return writer.Write(new PdfDictionary());
        }));

        Assert.Equal(9, file.Entries.Count);
        for (var number = 1; number <= 6; number++)
        {
            Assert.Equal(new CrossReferenceStreamEntry(2, 7, number - 1), file.Entries[number]);
        }

        Assert.Equal(1, file.Entries[7].Type);
        Assert.True(file.Entries[7].Field2 < file.StartXref, "The object stream doesn't come before the cross-reference stream.");
        Assert.Equal(new CrossReferenceStreamEntry(1, file.StartXref, 0), file.Entries[8]);
    }

    [Fact]
    public void NoEmptyObjectStreamIsWritten()
    {
        var file = ObjectStreamFile.Parse(WriteFile(writer =>
        {
            for (var i = 0; i < 99; i++)
            {
                writer.Write(new PdfDictionary());
            }

            return writer.Write(new PdfDictionary());
        }));

        var objectStreams = Enumerable.Range(1, file.Entries.Count - 1)
            .Where(number => file.Entries[number].Type == 1 && file.ObjectText(number).Contains("/Type /ObjStm", StringComparison.Ordinal));
        Assert.Equal(101, Assert.Single(objectStreams));
        Assert.Equal(103, file.Entries.Count);
    }

    [Fact]
    public void StreamsStayAtTheTopLevel()
    {
        var file = ObjectStreamFile.Parse(WriteFile(writer =>
        {
            writer.Write(new PdfStream(new PdfDictionary(), "0 0 m\n"u8.ToArray()));
            return writer.Write(new PdfDictionary());
        }));

        Assert.Equal(new CrossReferenceStreamEntry(1, HeaderLength, 0), file.Entries[1]);
        Assert.StartsWith("1 0 obj\n<</Length 6>>\nstream\n", file.ObjectText(1), StringComparison.Ordinal);
        Assert.DoesNotContain(file.ObjectStream(3).Pairs, pair => pair.Number == 1);
    }

    [Fact]
    public void AStreamWrittenWhileAnObjectStreamFillsKeepsItsOffset()
    {
        var file = ObjectStreamFile.Parse(WriteFile(writer =>
        {
            for (var i = 1; i <= 3; i++)
            {
                writer.Write(Keyed(i));
            }

            writer.Write(new PdfStream(new PdfDictionary(), "0 0 m\n"u8.ToArray()));
            for (var i = 5; i <= 7; i++)
            {
                writer.Write(Keyed(i));
            }

            return writer.Write(new PdfDictionary());
        }));

        Assert.Equal(new CrossReferenceStreamEntry(1, HeaderLength, 0), file.Entries[4]);
        Assert.StartsWith("4 0 obj\n", file.ObjectText(4), StringComparison.Ordinal);
        Assert.True(file.Entries[9].Field2 > file.Entries[4].Field2, "The object stream doesn't come after the stream.");
        Assert.Equal(new[] { 1, 2, 3, 5, 6, 7, 8 }, file.ObjectStream(9).Pairs.Select(pair => pair.Number));
    }

    [Fact]
    public void ObjectsWrittenOutOfNumberOrderAreFound()
    {
        var file = ObjectStreamFile.Parse(WriteFile(writer =>
        {
            var first = writer.Reserve();
            var second = writer.Reserve();
            var third = writer.Reserve();
            writer.Write(third, Keyed(3));
            writer.Write(first, Keyed(1));
            writer.Write(second, Keyed(2));
            return first;
        }));

        Assert.Equal(1, file.Entries[1].Field3);
        Assert.Equal(2, file.Entries[2].Field3);
        Assert.Equal(0, file.Entries[3].Field3);
        for (var number = 1; number <= 3; number++)
        {
            Assert.Equal($"<</K {number}>>\n", file.ObjectText(number));
        }
    }

    [Fact]
    public void TheCrossReferenceStreamListsEveryObject()
    {
        var file = ObjectStreamFile.Parse(WriteFile(writer =>
        {
            writer.Write(new PdfStream(new PdfDictionary(), "0 0 m\n"u8.ToArray()));
            writer.Write(Keyed(2));
            writer.Write(Keyed(3));
            return writer.Write(new PdfDictionary());
        }));

        Assert.Contains($"/Size {file.Entries.Count} ", file.Dictionary, StringComparison.Ordinal);
        Assert.Equal(new CrossReferenceStreamEntry(0, 0, 65535), file.Entries[0]);
        Assert.Equal(new CrossReferenceStreamEntry(1, file.StartXref, 0), file.Entries[^1]);
        Assert.DoesNotContain("/Index", file.Dictionary, StringComparison.Ordinal);
        Assert.DoesNotContain("trailer", file.Text, StringComparison.Ordinal);
        Assert.EndsWith($"startxref\n{file.StartXref}\n%%EOF\n", file.Text, StringComparison.Ordinal);
        for (var number = 1; number < file.Entries.Count; number++)
        {
            var entry = file.Entries[number];
            if (entry.Type == 1)
            {
                Assert.Equal(0, entry.Field3);
                Assert.StartsWith($"{number} 0 obj\n", file.Text[checked((int)entry.Field2)..], StringComparison.Ordinal);
            }
            else
            {
                Assert.Equal(2, entry.Type);
                Assert.Equal(number, file.ObjectStream(checked((int)entry.Field2)).Pairs[entry.Field3].Number);
            }
        }
    }

    [Fact]
    public void TheOffsetFieldIsAsNarrowAsItCanBe()
    {
        var small = ObjectStreamFile.Parse(WriteFile(writer => writer.Write(new PdfDictionary())));
        var large = ObjectStreamFile.Parse(WriteFile(writer =>
        {
            writer.Write(new PdfStream(new PdfDictionary(), new byte[70_000]));
            return writer.Write(new PdfDictionary());
        }));

        Assert.Equal(new[] { 1, 1, 2 }, small.Widths);
        Assert.Equal(new[] { 1, 3, 2 }, large.Widths);
    }

    [Fact]
    public void TheCrossReferenceStreamNamesRootInfoAndId()
    {
        var options = new PdfWriterOptions { ObjectStreams = true, CompressionLevel = CompressionLevel.NoCompression, FileId = FixedId };
        var destination = new MemoryStream();
        using (var writer = new PdfFileWriter(destination, options))
        {
            var info = writer.Write(new PdfDictionary());
            var root = writer.Write(new PdfDictionary());
            writer.Close(root, info);
        }

        var withInfo = ObjectStreamFile.Parse(destination.ToArray());
        var withoutInfo = ObjectStreamFile.Parse(WriteFile(writer => writer.Write(new PdfDictionary()), options));

        Assert.StartsWith(
            $"<</Type /XRef /Size 5 /W [1 1 2] /Root 2 0 R /Info 1 0 R /ID [<{FixedIdHex}> <{FixedIdHex}>] /Length ",
            withInfo.Dictionary,
            StringComparison.Ordinal);
        Assert.StartsWith(
            $"<</Type /XRef /Size 4 /W [1 1 2] /Root 1 0 R /ID [<{FixedIdHex}> <{FixedIdHex}>] /Length ",
            withoutInfo.Dictionary,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ObjectStreamsAreCompressedAtTheDocumentsLevel()
    {
        static PdfReference Body(PdfFileWriter writer)
        {
            writer.Write(Keyed(1));
            writer.Write(Keyed(2));
            return writer.Write(Keyed(3));
        }

        var plain = ObjectStreamFile.Parse(WriteFile(Body));
        var compressed = ObjectStreamFile.Parse(WriteFile(Body, Options(CompressionLevel.Optimal)));

        Assert.Contains("/Filter /FlateDecode", compressed.Dictionary, StringComparison.Ordinal);
        Assert.Contains("/Filter /FlateDecode", compressed.ObjectStream(4).Dictionary, StringComparison.Ordinal);
        Assert.DoesNotContain("/Filter", plain.Dictionary, StringComparison.Ordinal);
        Assert.DoesNotContain("/Filter", plain.ObjectStream(4).Dictionary, StringComparison.Ordinal);
        Assert.Equal(plain.ObjectStream(4).Data, compressed.ObjectStream(4).Data);
        Assert.Equal(plain.Entries.Select(entry => entry.Type), compressed.Entries.Select(entry => entry.Type));
        Assert.Equal(plain.Entries.Where(entry => entry.Type == 2), compressed.Entries.Where(entry => entry.Type == 2));
    }

    [Fact]
    public void TheHashedIdCoversTheBytesBeforeAndTheEntries()
    {
        var options = new PdfWriterOptions { ObjectStreams = true, CompressionLevel = CompressionLevel.NoCompression, HashedFileId = true };
        var bytes = WriteFile(writer => writer.Write(new PdfDictionary()), options);
        var file = ObjectStreamFile.Parse(bytes);

        byte[] hashed = [.. bytes.AsSpan(0, checked((int)file.StartXref)), .. file.RawEntries];
        var id = Convert.ToHexString(SHA256.HashData(hashed), 0, 16);

        Assert.Contains($"/ID [<{id}> <{id}>]", file.Dictionary, StringComparison.Ordinal);
        Assert.Equal(bytes, WriteFile(writer => writer.Write(new PdfDictionary()), options));
    }

    [Fact]
    public void RandomIdsStillDiffer()
    {
        var options = new PdfWriterOptions { ObjectStreams = true };

        var first = Id(ObjectStreamFile.Parse(WriteFile(writer => writer.Write(new PdfDictionary()), options)));
        var second = Id(ObjectStreamFile.Parse(WriteFile(writer => writer.Write(new PdfDictionary()), options)));

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void ClosingWithAnUnwrittenObjectStillNamesIt()
    {
        using var writer = new PdfFileWriter(new MemoryStream(), Options());
        var root = writer.Write(new PdfDictionary());
        _ = writer.Reserve();

        var error = Assert.Throws<InvalidOperationException>(() => writer.Close(root));

        Assert.Equal("Objects 2 were reserved but never written.", error.Message);
    }

    // 600 objects written fill six object streams, whose numbers count too: 8,388,600 + 6 + 1 is the limit (spec E-04).
    [Fact]
    public void ObjectStreamsCountTowardsTheObjectLimit()
    {
        var options = new PdfWriterOptions
        {
            ObjectStreams = true,
            CompressionLevel = CompressionLevel.NoCompression,
            Conformance = PdfConformance.PdfA2b,
        };
        using var writer = new PdfFileWriter(new MemoryStream(), options);
        var written = new PdfReference[600];
        for (var i = 0; i < written.Length; i++)
        {
            written[i] = writer.Reserve();
        }

        for (var i = written.Length; i < 8_388_600; i++)
        {
            _ = writer.Reserve();
        }

        foreach (var reference in written)
        {
            writer.Write(reference, new PdfDictionary());
        }

        _ = writer.Reserve();
        var error = Assert.Throws<InvalidOperationException>(() => writer.Reserve());

        Assert.Equal("A PDF/A file holds at most 8,388,607 objects, and this document needs more.", error.Message);
    }

    // Every number is reserved, so the object stream that the 100th object fills has none left: the write throws, and the
    // writer refuses what follows (spec E-04, OS-01).
    [Fact]
    public void AWriteThatFillsAnObjectStreamPastTheObjectLimitThrows()
    {
        var options = new PdfWriterOptions
        {
            ObjectStreams = true,
            CompressionLevel = CompressionLevel.NoCompression,
            Conformance = PdfConformance.PdfA2b,
        };
        using var writer = new PdfFileWriter(new MemoryStream(), options);
        var written = new PdfReference[100];
        for (var i = 0; i < written.Length; i++)
        {
            written[i] = writer.Reserve();
        }

        for (var i = written.Length; i < PdfFileWriter.MaxConformingObjects; i++)
        {
            _ = writer.Reserve();
        }

        for (var i = 0; i < written.Length - 1; i++)
        {
            writer.Write(written[i], new PdfDictionary());
        }

        var error = Assert.Throws<InvalidOperationException>(() => writer.Write(written[^1], new PdfDictionary()));

        Assert.Equal("A PDF/A file holds at most 8,388,607 objects, and this document needs more.", error.Message);
        var next = Assert.Throws<InvalidOperationException>(() => writer.Close(written[0]));
        Assert.Contains("incomplete", next.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFailedWriteIntoAnObjectStreamFaultsTheWriter()
    {
        using var writer = new PdfFileWriter(new MemoryStream(), Options());
        var root = writer.Write(new PdfDictionary());
        var streamDictionary = new PdfDictionary();
        var stream = new PdfStream(streamDictionary, "data"u8.ToArray());
        streamDictionary.Set(PdfName.Length, new PdfInteger(4)); // the stream now refuses to be written
        var holder = new PdfDictionary().Set(new PdfName("S"), stream); // a dictionary, so it goes into the object stream
        Assert.Throws<InvalidOperationException>(() => writer.Write(holder));

        var error = Assert.Throws<InvalidOperationException>(() => writer.Write(new PdfDictionary()));

        Assert.Contains("incomplete", error.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => writer.Close(root));
    }

    [Fact]
    public void TheEntriesAreRightWithANonSeekableDestination()
    {
        var destination = new NonSeekableStream();
        using (var writer = new PdfFileWriter(destination, Options()))
        {
            writer.Write(new PdfStream(new PdfDictionary(), "0 0 m\n"u8.ToArray()));
            for (var i = 0; i < 3; i++)
            {
                writer.Write(new PdfDictionary());
            }

            writer.Close(writer.Write(new PdfDictionary()));
        }

        var file = ObjectStreamFile.Parse(destination.Inner.ToArray());

        var topLevel = Enumerable.Range(1, file.Entries.Count - 1).Where(number => file.Entries[number].Type == 1).ToList();
        Assert.Equal(new[] { 1, 6, 7 }, topLevel);
        foreach (var number in topLevel)
        {
            Assert.StartsWith($"{number} 0 obj\n", file.Text[checked((int)file.Entries[number].Field2)..], StringComparison.Ordinal);
        }
    }

    [Fact]
    public void QpdfReadsAFileWithObjectStreams()
    {
        var keyed = new List<(int Number, int Value)>();
        var path = GeneratedFiles.Save(WriteFile(
            writer =>
            {
                var pages = writer.Reserve();
                for (var i = 1; i <= 60; i++)
                {
                    keyed.Add((writer.Write(Keyed(i)).ObjectNumber, i));
                }

                var contents = writer.Write(new PdfStream(new PdfDictionary(), "0 0 m 100 100 l S\n"u8.ToArray()));
                for (var i = 61; i <= 120; i++)
                {
                    keyed.Add((writer.Write(Keyed(i)).ObjectNumber, i));
                }

                writer.Write(new PdfStream(new PdfDictionary(), "some data"u8.ToArray()));
                var page = writer.Write(new PdfDictionary()
                    .Set(PdfName.Type, PdfName.Page)
                    .Set(PdfName.Parent, pages)
                    .Set(PdfName.MediaBox, new PdfArray(new PdfInteger(0), new PdfInteger(0), new PdfInteger(200), new PdfInteger(200)))
                    .Set(PdfName.Resources, new PdfDictionary())
                    .Set(PdfName.Contents, contents));
                writer.Write(pages, new PdfDictionary()
                    .Set(PdfName.Type, PdfName.Pages)
                    .Set(PdfName.Kids, new PdfArray(page))
                    .Set(PdfName.Count, new PdfInteger(1)));
                return writer.Write(new PdfDictionary().Set(PdfName.Type, PdfName.Catalog).Set(PdfName.Pages, pages));
            },
            Options(CompressionLevel.Optimal)));

        Qpdf.Check(path);
        var result = ExternalTool.Run("qpdf", "--json=2", "--json-key=qpdf", "--json-stream-data=none", "--decode-level=none", path);
        Assert.Equal(0, result.ExitCode);
        using var json = JsonDocument.Parse(result.StandardOutput);
        var objects = json.RootElement.GetProperty("qpdf")[1];
        foreach (var (number, value) in keyed)
        {
            Assert.Equal(value, objects.GetProperty($"obj:{number} 0 R").GetProperty("value").GetProperty("/K").GetInt32());
        }
    }

    private static PdfWriterOptions Options(CompressionLevel level = CompressionLevel.NoCompression) =>
        new() { ObjectStreams = true, CompressionLevel = level, FileId = ZeroId };

    private static byte[] WriteFile(Func<PdfFileWriter, PdfReference> body, PdfWriterOptions? options = null) =>
        PdfFileWriterTests.WriteFile(body, options: options ?? Options());

    private static PdfDictionary Keyed(int value) => new PdfDictionary().Set(K, new PdfInteger(value));

    private static byte[] Latin1(string text) => Encoding.Latin1.GetBytes(text);

    private static string Id(ObjectStreamFile file)
    {
        var match = IdPattern.Match(file.Dictionary);
        Assert.True(match.Success, "The cross-reference stream has no /ID of two 16-byte hex strings.");
        Assert.Equal(match.Groups[1].Value, match.Groups[2].Value);
        return match.Groups[1].Value;
    }
}
