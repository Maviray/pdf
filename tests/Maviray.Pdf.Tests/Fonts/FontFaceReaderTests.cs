using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Maviray.Pdf.Fonts;

namespace Maviray.Pdf.Tests.Fonts;

// Listing a file's faces from only the parts that describe them (spec FC-02; P3.26 plan, rulings 6 and 7).
public sealed class FontFaceReaderTests
{
    // Each field is the font's own: what it loads with, and what the registry gives the face when it isn't told.
    [Theory]
    [InlineData("os2", 300, true, 5)]
    [InlineData("weight 0", 400, false, 5)]
    [InlineData("weight 1001", 400, false, 5)]
    [InlineData("no os2", 700, true, 5)]
    [InlineData("width 3", 400, false, 3)]
    [InlineData("width 0", 400, false, 5)]
    [InlineData("width 10", 400, false, 5)]
    [InlineData("no names", 400, false, 5)]
    public void EachFieldIsTheFontsOwn(string variant, int weight, bool italic, int widthClass)
    {
        var file = variant switch
        {
            "os2" => new TestFontBuilder().Os2(4, 300, 0x01).Build(),
            "weight 0" => new TestFontBuilder().Os2(4, 0, 0x40).Build(),
            "weight 1001" => new TestFontBuilder().Os2(4, 1001, 0x40).Build(),
            "no os2" => new TestFontBuilder().Without("OS/2").MacStyle(0x0003).Build(),
            "width 3" => new TestFontBuilder().WidthClass(3).Build(),
            "width 0" => new TestFontBuilder().WidthClass(0).Build(),
            "width 10" => new TestFontBuilder().WidthClass(10).Build(),
            _ => new TestFontBuilder().Names(null, null, null).Build(),
        };
        var font = TrueTypeFont.Load(file);

        var face = Assert.Single(FontFaceReader.Read(new MemoryStream(file)));

        var match = new FontRegistry().Register("F", file).Match("F", (int)face.Weight, face.Italic)!;
        Assert.Equal((0, weight, italic, widthClass, (string?)null), (face.Index, (int)face.Weight, face.Italic, face.WidthClass, face.NotSupportedReason));
        Assert.Equal((font.FamilyName, font.PostScriptName, font.IsItalic), (face.Family, face.PostScriptName, face.Italic));
        Assert.False(match.Substituted);
        if (variant == "no names")
        {
            Assert.Equal(((string?)null, (string?)null), (face.Family, face.PostScriptName));
        }
    }

    // Each reason is the message Register throws, in its order, and a collection's face gives the same (ruling 6). The
    // two share their code, so each message is checked to name its reason too.
    [Theory]
    [InlineData("fvar", "a variable font")]
    [InlineData("COLR", "a colour font (it has a 'COLR' table)")]
    [InlineData("CBDT", "a colour font (it has a 'CBDT' table)")]
    [InlineData("sbix", "a colour font (it has a 'sbix' table)")]
    [InlineData("SVG ", "a colour font (it has a 'SVG ' table)")]
    [InlineData("fvar COLR", "a variable font")]
    [InlineData("CFF2", "CFF2 outlines")]
    [InlineData("cmap", "no Unicode 'cmap' subtable")]
    [InlineData("cmap 3 1 format 6", "no Unicode 'cmap' subtable")]
    [InlineData("fsType 0200", "Bitmap embedding only")]
    [InlineData("fsType 0002", "Restricted License embedding")]
    public void EachReasonIsTheMessageRegisterThrows(string variant, string reason)
    {
        var file = variant switch
        {
            "fvar COLR" => new TestFontBuilder().Table("fvar", new byte[16]).Table("COLR", new byte[16]).Build(),
            "CFF2" => new TestFontBuilder().SfntVersion(0x4F54544F).Table("CFF2", new byte[16]).Without("glyf").Without("loca").Build(),
            "cmap" => new TestFontBuilder().Cmap(TestCmap.Table((1, 0, TestCmap.Format(6)))).Build(),
            "cmap 3 1 format 6" => new TestFontBuilder().Cmap(TestCmap.Table((3, 1, TestCmap.Format(6)))).Build(),
            "fsType 0200" => new TestFontBuilder().FsType(0x0200).Build(),
            "fsType 0002" => new TestFontBuilder().FsType(0x0002).Build(),
            _ => new TestFontBuilder().Table(variant, new byte[16]).Build(),
        };
        var refusal = Assert.Throws<NotSupportedException>(() => new FontRegistry().Register("F", file));
        var collection = new TestCollectionBuilder().Face(new TestFontBuilder().Build()).Face(file).Build();

        var alone = Assert.Single(FontFaceReader.Read(new MemoryStream(file)));
        var faces = FontFaceReader.Read(new MemoryStream(collection));

        Assert.Contains(reason, refusal.Message, StringComparison.Ordinal);
        Assert.Equal(refusal.Message, alone.NotSupportedReason);
        Assert.Equal([null, refusal.Message], faces.Select(face => face.NotSupportedReason));
    }

    // Only the parts ruling 6 names are read, less than a twentieth of the file, and the path gives the same faces.
    [Theory]
    [InlineData("ttc")]
    [InlineData("otc")]
    public void ReadFacesReadsOnlyItsParts(string collection)
    {
        var path = collection == "ttc" ? TestFonts.DejaVuSansCollectionPath() : TestFonts.NotoSerifCollectionPath();
        var file = File.ReadAllBytes(path);
        var stream = new RecordingStream(file);

        var faces = FontFaceReader.Read(stream);

        var parts = Parts(file);
        Assert.All(stream.Reads, read => Assert.Contains(parts, part => read.Offset >= part.Start && read.Offset + read.Count <= part.End));
        var read = stream.Reads.Sum(read => (long)read.Count);
        Assert.True(read < file.Length / 20, $"Listing read {read} bytes of {file.Length}.");
        Assert.Equal(faces.Select(Fields), FontRegistry.ReadFaces(path).Select(Fields));
    }

    [Fact]
    public void AFileOfMoreThanTwoGigabytesIsRefused()
    {
        var stream = new RecordingStream(File.ReadAllBytes(TestFonts.NotoSerifCollectionPath())[..12], length: 2_147_483_648);

        var error = Assert.Throws<InvalidDataException>(() => FontFaceReader.Read(stream));

        Assert.Equal("The file has 2,147,483,648 bytes, more than the 2,147,483,647 a font file can have.", error.Message);
        Assert.Empty(stream.Reads);
    }

    // A collection that lists one face many times reads its parts again for each, until the budget runs out (ruling 7):
    // here a 'name' table of 60 KB, read for each of ten faces, which cost 10,240 bytes of the budget besides.
    [Fact]
    public void RepeatedFacesRunOutOfTheBudget()
    {
        var font = new TestFontBuilder().Names("TestFont-Regular", "TestFont", new string('a', 30_000)).Build();
        var file = new TestCollectionBuilder().Face(font, times: 10).Build();
        var stream = new RecordingStream(file);

        var error = Assert.Throws<InvalidDataException>(() => FontFaceReader.Read(stream));

        Assert.Equal(Exhausted(file.Length), error.Message);
        Assert.True(stream.Reads.Count > 2, "The budget ran out before a face was read.");
    }

    // Each face costs the budget 1,024 bytes besides its reads, before its offset is read, so a file lists no more
    // faces than its size allows: here 262,000 faces, each at one empty directory, in 1 MB (the review's finding).
    [Fact]
    public void AFileOfMoreFacesThanItsSizeAllowsIsRefusedFirst()
    {
        const int count = 262_000;
        var file = new byte[24 + (4 * count)];
        BinaryPrimitives.WriteUInt32BigEndian(file, 0x74746366);
        BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(4), 0x00010000);
        BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(8), count);
        for (var i = 0; i < count; i++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(12 + (4 * i)), 12 + (4 * count));
        }

        BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(12 + (4 * count)), 0x00010000);
        var stream = new RecordingStream(file);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var error = Assert.Throws<InvalidDataException>(() => FontFaceReader.Read(stream));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(Exhausted(1_048_024), error.Message);
        Assert.Equal([(0L, 4), (0L, 12)], stream.Reads);
        Assert.True(allocated < 65_536, $"Listing allocated {allocated} bytes.");
    }

    // A face damaged in a part the listing reads, or missing a table every font needs, is listed with the message
    // Register throws, and a collection's other faces as usual (the review's minor 1). Of damage and a refusal, a face
    // gets the one Register meets first, in its order: name; the directory's refusals, then its missing tables; head;
    // cmap; OS/2; embedding.
    [Theory]
    [InlineData("name", "damage")]
    [InlineData("name fvar", "damage")]
    [InlineData("fvar no maxp", "refusal")]
    [InlineData("no maxp", "damage")]
    [InlineData("fvar head", "refusal")]
    [InlineData("head", "damage")]
    [InlineData("head cmap", "damage")]
    [InlineData("cmap records", "damage")]
    [InlineData("cmap OS/2", "refusal")]
    [InlineData("OS/2", "damage")]
    public void EachFaceGetsWhatRegisterMeetsFirst(string variant, string verdict)
    {
        var name = new byte[3];
        var head = new byte[20];
        var os2 = new byte[80];
        os2[1] = 4;
        var noUnicode = TestCmap.Table((1, 0, TestCmap.Format(6)));
        byte[] missingRecords = [0, 0, 0, 50, 0, 9, 0, 9, 0, 0, 0, 0];
        var file = variant switch
        {
            "name" => new TestFontBuilder().Table("name", name).Build(),
            "name fvar" => new TestFontBuilder().Table("name", name).Table("fvar", new byte[16]).Build(),
            "fvar no maxp" => new TestFontBuilder().Table("fvar", new byte[16]).Without("maxp").Build(),
            "no maxp" => new TestFontBuilder().Without("maxp").Build(),
            "fvar head" => new TestFontBuilder().Table("fvar", new byte[16]).Table("head", head).Build(),
            "head" => new TestFontBuilder().Table("head", head).Build(),
            "head cmap" => new TestFontBuilder().Table("head", head).Cmap(noUnicode).Build(),
            "cmap records" => new TestFontBuilder().Cmap(missingRecords).Build(),
            "cmap OS/2" => new TestFontBuilder().Cmap(noUnicode).Table("OS/2", os2).Build(),
            _ => new TestFontBuilder().Table("OS/2", os2).Build(),
        };
        var thrown = Record.Exception(() => new FontRegistry().Register("F", file));
        var collection = new TestCollectionBuilder().Face(new TestFontBuilder().Build()).Face(file).Build();

        var alone = Assert.Single(FontFaceReader.Read(new MemoryStream(file)));
        var faces = FontFaceReader.Read(new MemoryStream(collection));

        Assert.NotNull(thrown);
        Assert.IsType(verdict == "damage" ? typeof(InvalidDataException) : typeof(NotSupportedException), thrown);
        (string?, string?) expected = verdict == "damage" ? (null, thrown.Message) : (thrown.Message, null);
        Assert.Equal(expected, (alone.NotSupportedReason, alone.DamageReason));
        Assert.Equal(new (string?, string?)[] { (null, null), expected }, faces.Select(face => (face.NotSupportedReason, face.DamageReason)));
    }

    // Ruling 7's message, for a file of `length` bytes.
    private static string Exhausted(long length) => string.Create(
        CultureInfo.InvariantCulture,
        $"Listing the faces reads more than {(4 * length) + 65_536:N0} bytes from a file of {length:N0}, counting 1,024 for each face, so the file lists more faces, or repeats more parts, than its size holds.");

    private static (int, string?, FontWeight, bool, int, string?, string?, string?) Fields(FontFaceInfo face) =>
        (face.Index, face.Family, face.Weight, face.Italic, face.WidthClass, face.PostScriptName, face.NotSupportedReason, face.DamageReason);

    // The parts ruling 6 names, as ranges of a collection: the header, each face's directory, its whole 'name', the
    // first 100 bytes of 'OS/2', the first 54 of 'head', the first 4 + 8n of 'cmap', and each 'cmap' subtable's format.
    private static List<(long Start, long End)> Parts(byte[] file)
    {
        var count = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(8));
        var parts = new List<(long Start, long End)> { (0, 12 + (4 * count)) };
        for (var i = 0; i < count; i++)
        {
            var at = (int)BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(12 + (4 * i)));
            var tables = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(at + 4));
            parts.Add((at, at + 12 + (16 * tables)));
            for (var t = 0; t < tables; t++)
            {
                var record = file.AsSpan(at + 12 + (16 * t), 16);
                var offset = BinaryPrimitives.ReadUInt32BigEndian(record[8..]);
                var length = BinaryPrimitives.ReadUInt32BigEndian(record[12..]);
                switch (Encoding.ASCII.GetString(record[..4]))
                {
                    case "name":
                        parts.Add((offset, offset + length));
                        break;
                    case "OS/2":
                        parts.Add((offset, offset + Math.Min(100, length)));
                        break;
                    case "head":
                        parts.Add((offset, offset + Math.Min(54, length)));
                        break;
                    case "cmap":
                        var subtables = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan((int)offset + 2));
                        parts.Add((offset, offset + 4 + (8 * subtables)));
                        for (var s = 0; s < subtables; s++)
                        {
                            var subtable = offset + BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan((int)offset + 4 + (8 * s) + 4));
                            parts.Add((subtable, subtable + 2));
                        }

                        break;
                }
            }
        }

        return parts;
    }
}
