using System.Buffers.Binary;
using System.Diagnostics;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>A TIFF's chain of directories (P4 image formats spec, TF-01), as <see cref="TiffFile.PageCount(byte[])"/> walks it.</summary>
public sealed class TiffPagesTests
{
    private const int NewSubfileType = 254;

    // What is wrong with each file, after "The TIFF is damaged: ".
    private static readonly Dictionary<string, (byte[] File, string Problem)> Damages = new()
    {
        ["4 bytes"] = (Pages(1)[..4], "it ends inside its header"),
        ["7 bytes"] = (Pages(1)[..7], "it ends inside its header"),
        ["no directory"] = ([.. "II"u8, 42, 0, 0, 0, 0, 0], "it has no page"),
        ["the first directory past the end"] = ([.. "MM"u8, 0, 42, 0, 0, 0, 9], "its directory 1 runs past the end of the file"),
        ["the first directory at 4 GiB"] = ([.. "II"u8, 42, 0, 255, 255, 255, 255], "its directory 1 runs past the end of the file"),
        ["the first directory's count cut"] = ([.. "II"u8, 42, 0, 8, 0, 0, 0, 1], "its directory 1 runs past the end of the file"),
        ["the last field cut"] = (Pages(1)[..^5], "its directory 1 runs past the end of the file"),
        ["the next offset cut"] = (Pages(1)[..^1], "its directory 1 runs past the end of the file"),
        ["the second directory cut"] = (Pages(2)[..^1], "its directory 2 runs past the end of the file"),
        ["back to its first"] = (Chain(3).EndsAt(0).Build(), "its chain of directories comes back on itself"),
        ["back to its second"] = (Chain(3).EndsAt(1).Build(), "its chain of directories comes back on itself"),
        ["on to itself"] = (Chain(1).EndsAt(0).Build(), "its chain of directories comes back on itself"),
    };

    public static TheoryData<string> DamageNames => [.. Damages.Keys];

    [Theory]
    [InlineData(1, false, false)]
    [InlineData(2, true, false)]
    [InlineData(3, false, true)]
    [InlineData(300, true, true)]
    public void PagesAreCounted(int pages, bool bigEndian, bool directoriesFirst)
    {
        var file = Pages(pages, bigEndian, directoriesFirst);

        Assert.Equal(pages, TiffFile.PageCount(file));
        Assert.Equal(pages, TiffFile.PageCount(GeneratedFiles.SaveAs(file, $"-{pages}.tif")));
    }

    // Bit 0 marks a smaller copy of another image, bit 1 a page of several, and bit 2 a mask.
    [Theory]
    [InlineData(3, 0, 0, 0)]
    [InlineData(3, 2, 2, 2)]
    [InlineData(2, 1, 0, 0)]
    [InlineData(2, 0, 4, 2)]
    [InlineData(2, 2, 2, 5)]
    [InlineData(1, 1, 0, 4)]
    [InlineData(2, 1, 5)]
    [InlineData(1, 1)]
    public void PreviewsAreNoPages(int pages, params int[] types)
    {
        var builder = new TestTiffBuilder();
        foreach (var type in types)
        {
            builder.Page(1, 1, 8, 1, 7).Field(NewSubfileType, 4, type);
        }

        Assert.Equal(pages, TiffFile.PageCount(builder.Build()));
    }

    // A mark of another type than a number says nothing, and nothing of the picture depends on it.
    [Fact]
    public void ADamagedMarkMeansAPage() =>
        Assert.Equal(2, TiffFile.PageCount(new TestTiffBuilder().Page(1, 1, 8, 1, 7).Field(NewSubfileType, 2, 1).Page(1, 1, 8, 1, 7).Build()));

    [Theory]
    [MemberData(nameof(DamageNames))]
    public void EachDamageHasItsMessage(string damage)
    {
        var (file, problem) = Damages[damage];

        Assert.Equal($"The TIFF is damaged: {problem}.", Assert.Throws<InvalidDataException>(() => TiffFile.PageCount(file)).Message);
    }

    // Each cut leaves the header, a directory or the offset after it short. The page's own data isn't looked at.
    [Fact]
    public void AFileCutShortIsDamage()
    {
        var file = Pages(3, directoriesFirst: true);

        for (var length = 4; length < file.Length - 2; length++)
        {
            Assert.Throws<InvalidDataException>(() => TiffFile.PageCount(file[..length]));
        }

        Assert.Equal(3, TiffFile.PageCount(file[..^2]));
    }

    [Fact]
    public void EachCallIsChecked()
    {
        Assert.Throws<ArgumentNullException>("data", () => TiffFile.PageCount((byte[])null!));
        Assert.Throws<ArgumentNullException>("path", () => TiffFile.PageCount((string)null!));
        Assert.Throws<FileNotFoundException>(() => TiffFile.PageCount(Path.Combine(AppContext.BaseDirectory, "no such file.tif")));
        byte[][] others =
            [[], [.. "II"u8], [.. "II"u8, 41, 0, 8, 0, 0, 0], TestImages.Bytes("grey.jpg"), TestImages.Bytes("texture-palette.bmp")];
        foreach (var file in others)
        {
            Assert.Equal("The file isn't a TIFF.", Assert.Throws<NotSupportedException>(() => TiffFile.PageCount(file)).Message);
        }

        foreach (var file in new byte[][] { [.. "II"u8, 43, 0, 8, 0, 0, 0], [.. "MM"u8, 0, 43, 0, 8, 0, 0] })
        {
            Assert.Equal(
                "The TIFF is a BigTIFF, which the library doesn't read.",
                Assert.Throws<NotSupportedException>(() => TiffFile.PageCount(file)).Message);
        }
    }

    // Each directory has 4,096 fields and starts four bytes after the one before, so all 12,288 of them together are 6,000
    // times the file.
    [Fact]
    public void OverlappingDirectoriesAreDamage()
    {
        const int Fields = 4_096;
        const int Next = 2 + (12 * Fields);
        var file = new byte[8 + Next + Next + 2];
        byte[] header = [.. "II"u8, 42, 0, 8, 0, 0, 0];
        header.CopyTo(file, 0);
        for (var at = 8; at < 8 + Next - 2; at += 4)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(at), Fields);
            BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(at + Next), (uint)(at + 4));
        }

        var watch = Stopwatch.StartNew();
        var error = Assert.Throws<InvalidDataException>(() => TiffFile.PageCount(file));

        Assert.Equal("The TIFF is damaged: its directories overlap.", error.Message);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"It took {watch.Elapsed}.");
    }

    // A caller draws a file page by page, and each call walks its chain. So that this doesn't take time and memory by the square
    // of the pages, a directory's fields are read only for the page that is asked for.
    [Fact]
    public void ThePagesThatArentAskedForCostNothing()
    {
        const int Count = 5_000;
        var file = Pages(Count);
        _ = (TiffFile.PageCount(file), TiffImage.Read(file, Count)); // so that what follows allocates only its own
        var before = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(Count, TiffFile.PageCount(file));
        var counted = GC.GetAllocatedBytesForCurrentThread() - before;
        _ = TiffImage.Read(file, Count);
        var read = GC.GetAllocatedBytesForCurrentThread() - before - counted;

        Assert.InRange(counted, 0, 20 * Count);
        Assert.InRange(read, 0, 20 * Count);
    }

    private static byte[] Pages(int count, bool bigEndian = false, bool directoriesFirst = false)
    {
        var builder = Chain(count, bigEndian);
        return (directoriesFirst ? builder.DirectoriesFirst() : builder).Build();
    }

    private static TestTiffBuilder Chain(int count, bool bigEndian = false)
    {
        var builder = new TestTiffBuilder(bigEndian);
        for (var page = 0; page < count; page++)
        {
            builder.Page(2, 1, 8, 1, page % 256, 9);
        }

        return builder;
    }
}
