namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// GIF files are untrusted input (spec IM-09, RG-02): every truncation and every changed byte of four small built files,
/// checked as <see cref="DamageCheck"/> says.
/// </summary>
public sealed class DamagedGifTests
{
    internal static readonly string[] Kinds =
        ["plain", "transparent, interlaced", "local table, inside its canvas", "two frames, extensions"];

    public static TheoryData<string> Files => new(Kinds);

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryTruncationReadsOrThrowsTheDocumentedExceptions(string kind) =>
        new DamageCheck($"Gif{Array.IndexOf(Kinds, kind)}").EveryTruncation(FileOf(kind));

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryByteChangeReadsOrThrowsTheDocumentedExceptions(string kind) =>
        new DamageCheck($"Gif{Array.IndexOf(Kinds, kind)}").EveryByteChange(FileOf(kind));

    internal static byte[] FileOf(string kind)
    {
        var random = new Random(250);
        (byte, byte, byte)[] Table(int colours) =>
            [.. Enumerable.Range(0, colours).Select(_ => ((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)))];
        byte[] Pixels(int count, int colours) => [.. Enumerable.Range(0, count).Select(_ => (byte)random.Next(colours))];
        return kind switch
        {
            "plain" => new TestGifBuilder(9, 7, Table(8)).Pixels(Pixels(63, 8)).Build(),
            "transparent, interlaced" => new TestGifBuilder(8, 11, Table(4)).Transparent(2).Interlaced().Pixels(Pixels(88, 4)).Build(),
            "local table, inside its canvas" => new TestGifBuilder(6, 5, Table(16))
                .LocalTable()
                .Canvas(9, 8)
                .At(2, 1)
                .BlockLength(10)
                .Pixels(Pixels(30, 16))
                .Build(),
            _ => new TestGifBuilder(5, 4, Table(4))
                .Before([0x21, 0xFE, .. TestGifBuilder.Blocks(255, [.. "A comment"u8])])
                .Before([0x21, 0xFF, 11, .. "NETSCAPE2.0"u8, 3, 1, 0, 0, 0])
                .Before(TestGifBuilder.GraphicControl(null))
                .Pixels(Pixels(20, 4))
                .After([.. TestGifBuilder.GraphicControl(1), 0x2C, 1, 0, 1, 0, 3, 0, 2, 0, 0, 2, .. TestGifBuilder.Blocks(255, TestGifBuilder.Codes(2, 4, 0, 1, 2, 3, 0, 1, 5))])
                .Build(),
        };
    }
}
