using Maviray.Pdf.Fuzz;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// TIFF files are untrusted input (spec IM-09, RG-02): every truncation and every changed byte of six small built files,
/// checked as <see cref="DamageCheck"/> says. Pages after the first are checked as the fuzzing checks them.
/// </summary>
public sealed class DamagedTiffTests
{
    private const string Pages = "two pages and a preview";

    internal static readonly string[] Kinds =
        ["grey, strips", "rgb, lzw, predictor", "palette, packbits", "16 bits, deflate, tiles, planes", "cmyk with alpha, big-endian", Pages];

    public static TheoryData<string> Files => new(Kinds);

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryTruncationReadsOrThrowsTheDocumentedExceptions(string kind) =>
        new DamageCheck($"Tiff{Array.IndexOf(Kinds, kind)}").EveryTruncation(FileOf(kind));

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryByteChangeReadsOrThrowsTheDocumentedExceptions(string kind) =>
        new DamageCheck($"Tiff{Array.IndexOf(Kinds, kind)}").EveryByteChange(FileOf(kind));

    // The target throws whatever isn't documented.
    [Fact]
    public void EveryPageReadsOrThrowsTheDocumentedExceptions()
    {
        var valid = FileOf(Pages);
        var read = 0;
        for (var offset = 0; offset < valid.Length; offset++)
        {
            foreach (var value in new byte[] { 0x00, 0x7F, 0x80, 0xFF })
            {
                var file = (byte[])valid.Clone();
                file[offset] = value;
                read += FuzzTargets.Run("tiff", file) ? 1 : 0;
            }
        }

        Assert.InRange(read, 1, (4 * valid.Length) - 1);
    }

    internal static byte[] FileOf(string kind)
    {
        var random = new Random(253);
        int[] Samples(int count, int most) => [.. Enumerable.Range(0, count).Select(_ => random.Next(most))];
        var file = kind switch
        {
            "grey, strips" => new TestTiffBuilder().Page(9, 7, 4, 0, Samples(63, 16)).Strips(3)
                .Field(282, 5, 300, 1).Field(283, 5, 150, 1).Field(274, 3, 6),
            "rgb, lzw, predictor" => new TestTiffBuilder().Page(8, 6, 8, 2, [.. Samples(144, 4).Select(sample => sample * 60)])
                .Compression(5, predictor: true),
            "palette, packbits" => new TestTiffBuilder(true).Page(11, 5, 2, 3, Samples(55, 4)).Compression(32773)
                .Field(320, 3, [.. Samples(12, 65_536).Select(value => (long)value)]),
            "16 bits, deflate, tiles, planes" => new TestTiffBuilder().Page(5, 4, 16, 1, Samples(40, 65_536)).Extra(TiffKinds.Unassociated)
                .Compression(8, predictor: true).Tiles(4, 3).Planes(),
            "cmyk with alpha, big-endian" => new TestTiffBuilder(true).Page(4, 3, 8, 5, Samples(60, 256)).Extra(TiffKinds.Associated),
            _ => new TestTiffBuilder().Page(6, 4, 1, 1, Samples(24, 2)).Page(3, 2, 8, 1, Samples(6, 256)).Field(254, 4, 1)
                .Page(4, 5, 8, 2, Samples(60, 256)).Compression(5),
        };
        return file.Build();
    }
}
