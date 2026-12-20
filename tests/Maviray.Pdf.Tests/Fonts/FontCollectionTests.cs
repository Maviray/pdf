using System.Buffers.Binary;
using System.Text;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fonts.Cff;

namespace Maviray.Pdf.Tests.Fonts;

public sealed class FontCollectionTests
{
    private static readonly byte[] FaceA = new TestFontBuilder().Names("Face-A", "Face A", "Regular").Build();

    private static readonly byte[] FaceB =
        new TestFontBuilder().Names("Face-B", "Face B", "Regular").CffOutlines(new TestCffBuilder().Build().Data).Build();

    [Fact]
    public void ASingleFontIsItsOwnOnlyFace()
    {
        var bytes = File.ReadAllBytes(TestFonts.NotoSansPath("Regular"));

        Assert.Equal([0L], FontCollection.FaceOffsets(Reader(bytes)));
        Assert.Same(bytes, FontCollection.FaceFile(bytes, 0));
    }

    [Fact]
    public void TheTwoFacesShareTheirEqualTables()
    {
        var collection = Collection();

        Assert.Equal(Offset(collection, 0, "post"), Offset(collection, 1, "post"));
        Assert.Equal(Offset(collection, 0, "hhea"), Offset(collection, 1, "hhea"));
    }

    [Fact]
    public void EachFaceIsCutIntoAFileOfItsOwn()
    {
        var face = FontCollection.FaceFile(Collection(), 1);

        Assert.Equal(0x4F54544Fu, BinaryPrimitives.ReadUInt32BigEndian(face));
        var own = TableDirectory.Read(FaceB);
        var cut = TableDirectory.Read(face);
        Assert.Equal(own.Tags, cut.Tags);
        foreach (var tag in own.Tags)
        {
            Assert.True(own.GetTable(FaceB, tag).SequenceEqual(cut.GetTable(face, tag)), $"The '{tag}' table differs.");
            Assert.Equal(own.ChecksumOf(tag), cut.ChecksumOf(tag));
        }

        var count = own.Tags.Count;
        var power = 1 << (int)Math.Log2(count);
        Assert.Equal(count, BinaryPrimitives.ReadUInt16BigEndian(face.AsSpan(4)));
        Assert.Equal(16 * power, BinaryPrimitives.ReadUInt16BigEndian(face.AsSpan(6)));
        Assert.Equal((int)Math.Log2(power), BinaryPrimitives.ReadUInt16BigEndian(face.AsSpan(8)));
        Assert.Equal((16 * count) - (16 * power), BinaryPrimitives.ReadUInt16BigEndian(face.AsSpan(10)));
        var expected = 12 + (16 * count);
        for (var i = 0; i < count; i++)
        {
            var record = face.AsSpan(12 + (16 * i));
            var offset = (int)BinaryPrimitives.ReadUInt32BigEndian(record[8..]);
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(record[12..]);
            Assert.Equal(expected, offset);
            Assert.True(face.AsSpan((offset + length)..((offset + length + 3) & ~3)).IndexOfAnyExcept((byte)0) < 0);
            expected = (offset + length + 3) & ~3;
        }

        Assert.Equal(expected, face.Length);
    }

    [Theory]
    [InlineData("DejaVu", 0, "Regular")]
    [InlineData("DejaVu", 1, "Bold")]
    [InlineData("NotoSerif", 0, "Regular")]
    [InlineData("NotoSerif", 1, "Bold")]
    public void TheTestCollectionsFacesHoldTheirFilesTables(string collection, int faceIndex, string style)
    {
        var (collectionPath, filePath) = collection == "DejaVu"
            ? (TestFonts.DejaVuSansCollectionPath(), TestFonts.DejaVuSansPath(style))
            : (TestFonts.NotoSerifCollectionPath(), TestFonts.NotoSerifPath(style));
        var file = File.ReadAllBytes(filePath);

        var face = FontCollection.FaceFile(File.ReadAllBytes(collectionPath), faceIndex);

        var own = TableDirectory.Read(file);
        var cut = TableDirectory.Read(face);
        Assert.Equal(own.Tags, cut.Tags);
        foreach (var tag in own.Tags)
        {
            var (ownTable, cutTable) = (own.GetTable(file, tag).ToArray(), cut.GetTable(face, tag).ToArray());
            if (tag == "head")
            {
                // checkSumAdjustment, bytes 8 to 11, which fontTools sets for each face (P3.26 plan, ruling 1).
                ownTable.AsSpan(8, 4).Clear();
                cutTable.AsSpan(8, 4).Clear();
            }

            Assert.True(ownTable.AsSpan().SequenceEqual(cutTable), $"The '{tag}' table differs.");
        }
    }

    [Fact]
    public void AVersionTwoHeaderIsReadAsVersionOne()
    {
        var versionOne = Collection();
        var versionTwo = Collection(builder => builder.Version(0x00020000));

        Assert.Equal(32L, FontCollection.FaceOffsets(Reader(versionTwo))[0]);
        for (var face = 0; face < 2; face++)
        {
            Assert.Equal(FontCollection.FaceFile(versionOne, face), FontCollection.FaceFile(versionTwo, face));
        }
    }

    public static TheoryData<string> HeaderDamage => new() { "short", "version", "no faces", "offsets", "directory" };

    [Theory]
    [MemberData(nameof(HeaderDamage))]
    public void TheHeaderIsChecked(string kind)
    {
        var (bytes, message) = kind switch
        {
            "short" => (Collection()[..11], "The collection's header is too short: it needs 12 bytes and the file has 11."),
            "version" => (Collection(builder => builder.Version(0x00030000)),
                "The collection's version is 0x00030000; collections have versions 1.0 and 2.0."),
            "no faces" => (Collection(builder => builder.FaceCount(0)), "The collection has no faces."),
            "offsets" => WithMessage(Collection(builder => builder.FaceCount(1000)),
                length => $"The collection lists 1000 faces, whose offsets need 4012 bytes; the file has {length}."),
            _ => WithMessage(Patched(bytes => BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16), (uint)bytes.Length - 4)),
                length => $"Face 1's table directory starts at {length - 4}, and the file has {length} bytes."),
        };

        Assert.Equal(message, Assert.Throws<InvalidDataException>(() => FontCollection.FaceOffsets(Reader(bytes))).Message);
        Assert.Equal(message, Assert.Throws<InvalidDataException>(() => FontCollection.FaceFile(bytes, 0)).Message);
        Assert.Equal(message, Assert.Throws<InvalidDataException>(() => FontRegistry.ReadFaces(bytes)).Message);
    }

    public static TheoryData<string> DirectoryDamage => new() { "version", "count", "outside", "twice", "sum" };

    [Theory]
    [MemberData(nameof(DirectoryDamage))]
    public void AFacesDirectoryIsCheckedAsAFontsIs(string kind)
    {
        var bytes = Collection();
        var directory = (int)BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16));
        var first = bytes.AsSpan(directory + 12, 16);
        var tag = Encoding.Latin1.GetString(first[..4]);
        var tableOffset = BinaryPrimitives.ReadUInt32BigEndian(first[8..]);
        string message;
        switch (kind)
        {
            case "version":
                BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(directory), 0x74746366);
                message = "The table directory's version is 0x74746366, which isn't a TrueType or OpenType font's.";
                break;
            case "count":
                BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(directory + 4), 0xFFFF);
                message = $"The table directory lists 65535 tables, which need {directory + 12 + (16 * 65535)} bytes; the file has {bytes.Length}.";
                break;
            case "outside":
                BinaryPrimitives.WriteUInt32BigEndian(first[12..], 0x7FFFFFFF);
                message = $"The '{tag}' table lies outside the file: it runs from {tableOffset} to {tableOffset + 0x7FFFFFFFUL}, and the file has {bytes.Length} bytes.";
                break;
            case "twice":
                Encoding.Latin1.GetBytes(tag, bytes.AsSpan(directory + 28));
                message = $"The table directory lists the '{tag}' table twice.";
                break;
            default:
                for (var i = 0; i < 3; i++)
                {
                    BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(directory + 12 + (16 * i) + 8), 0);
                    BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(directory + 12 + (16 * i) + 12), (uint)bytes.Length);
                }

                message = $"Its tables add up to {SumOfLengths(bytes, directory)} bytes, more than the file's {bytes.Length}.";
                break;
        }

        var error = Assert.Throws<InvalidDataException>(() => FontCollection.FaceFile(bytes, 1));
        var read = Assert.Throws<InvalidDataException>(() => FontRegistry.ReadFaces(bytes));

        Assert.Equal("Face 1: " + message, error.Message);
        Assert.Equal("Face 1: " + message, read.Message);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void TheFaceIndexIsChecked(int faceIndex)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => FontCollection.FaceFile(Collection(), faceIndex));

        Assert.Equal("faceIndex", error.ParamName);
        Assert.StartsWith("The file has 2 faces, so the face index must be from 0 to 1.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASingleFaceIsCheckedAsAFileOfOneFace()
    {
        var font = Assert.Throws<ArgumentOutOfRangeException>(
            () => FontCollection.FaceFile(File.ReadAllBytes(TestFonts.NotoSansPath("Regular")), 1));
        var collection = Assert.Throws<ArgumentOutOfRangeException>(
            () => FontCollection.FaceFile(new TestCollectionBuilder().Face(FaceA).Build(), 1));

        Assert.All([font, collection], error =>
        {
            Assert.Equal("faceIndex", error.ParamName);
            Assert.StartsWith("The file has 1 face, so the face index must be 0.", error.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void TheHeaderIsCheckedBeforeTheIndex() =>
        Assert.Throws<InvalidDataException>(() => FontCollection.FaceFile(Collection(builder => builder.Version(0x00030000)), 2));

    public static TheoryData<string> OtherFiles => new() { "wOFF", "wOF2", "unknown", "three bytes" };

    [Theory]
    [MemberData(nameof(OtherFiles))]
    public void WebFontsAndOtherFilesKeepTheirMessages(string kind)
    {
        var bytes = kind switch
        {
            "wOFF" => new TestFontBuilder().SfntVersion(0x774F4646).Build(),
            "wOF2" => new TestFontBuilder().SfntVersion(0x774F4632).Build(),
            "unknown" => new TestFontBuilder().SfntVersion(0x12345678).Build(),
            _ => new TestFontBuilder().Build()[..3],
        };
        var expected = Record.Exception(() => TableDirectory.Read(bytes));

        var listed = Record.Exception(() => FontCollection.FaceOffsets(Reader(bytes)));
        var loaded = Record.Exception(() => TrueTypeFont.Load(bytes));

        Assert.NotNull(expected);
        Assert.All([listed, loaded], error =>
        {
            Assert.IsType(expected.GetType(), error);
            Assert.Equal(expected.Message, error!.Message);
        });
    }

    private static FontFileReader Reader(byte[] bytes) => new(new MemoryStream(bytes, writable: false));

    private static byte[] Collection(Action<TestCollectionBuilder>? configure = null)
    {
        var builder = new TestCollectionBuilder().Face(FaceA).Face(FaceB);
        configure?.Invoke(builder);
        return builder.Build();
    }

    private static byte[] Patched(Action<byte[]> patch)
    {
        var bytes = Collection();
        patch(bytes);
        return bytes;
    }

    private static (byte[] Bytes, string Message) WithMessage(byte[] bytes, Func<int, string> message) => (bytes, message(bytes.Length));

    private static long Offset(byte[] collection, int face, string tag)
    {
        var directory = (int)BinaryPrimitives.ReadUInt32BigEndian(collection.AsSpan(12 + (4 * face)));
        var count = BinaryPrimitives.ReadUInt16BigEndian(collection.AsSpan(directory + 4));
        for (var i = 0; i < count; i++)
        {
            var record = collection.AsSpan(directory + 12 + (16 * i), 16);
            if (Encoding.Latin1.GetString(record[..4]) == tag)
            {
                return BinaryPrimitives.ReadUInt32BigEndian(record[8..]);
            }
        }

        throw new InvalidOperationException($"Face {face} has no '{tag}' table.");
    }

    private static long SumOfLengths(byte[] collection, int directory)
    {
        var count = BinaryPrimitives.ReadUInt16BigEndian(collection.AsSpan(directory + 4));
        var sum = 0L;
        for (var i = 0; i < count; i++)
        {
            sum += BinaryPrimitives.ReadUInt32BigEndian(collection.AsSpan(directory + 12 + (16 * i) + 12));
        }

        return sum;
    }
}
