namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// BMP files are untrusted input (spec IM-09, RG-02): every truncation and every changed byte of six small built files,
/// checked as <see cref="DamageCheck"/> says.
/// </summary>
public sealed class DamagedBmpTests
{
    internal static readonly string[] Kinds =
        ["4 bits", "rle8", "rle4", "16 bits with masks", "32 bits with alpha", "24 bits with profile"];

    public static TheoryData<string> Files => new(Kinds);

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryTruncationReadsOrThrowsTheDocumentedExceptions(string kind) =>
        new DamageCheck($"Bmp{Array.IndexOf(Kinds, kind)}").EveryTruncation(FileOf(kind));

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryByteChangeReadsOrThrowsTheDocumentedExceptions(string kind) =>
        new DamageCheck($"Bmp{Array.IndexOf(Kinds, kind)}").EveryByteChange(FileOf(kind));

    internal static byte[] FileOf(string kind)
    {
        var random = new Random(250);
        (byte, byte, byte)[] Palette(int colours) =>
            [.. Enumerable.Range(0, colours).Select(_ => ((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)))];
        uint[] Values(int count, long most) => [.. Enumerable.Range(0, count).Select(_ => (uint)random.NextInt64(most))];
        return kind switch
        {
            "4 bits" => new TestBmpBuilder(7, 5, 4).Palette(Palette(16)).Resolution(2835, 5669).Values(Values(35, 16)).Build(),
            "rle8" => new TestBmpBuilder(9, 6, 8)
                .Palette(Palette(3))
                .Compression(1)
                .Data(TestBmpBuilder.RunLengths(8, 9, [.. Values(54, 3).Select(value => (byte)value)], absolute: true))
                .Build(),

            // A run, pixels as they are, the row's end, a move, another run and the bitmap's end.
            "rle4" => new TestBmpBuilder(10, 4, 4)
                .Palette(Palette(7))
                .Compression(2)
                .Data(5, 0x12, 0, 3, 0x34, 0x50, 0, 0, 0, 2, 2, 1, 4, 0x66, 0, 1)
                .Build(),
            "16 bits with masks" => new TestBmpBuilder(5, 4, 16).Compression(3).Masks(0xF800, 0x7E0, 0x1F).Values(Values(20, 1 << 16)).Build(),
            "32 bits with alpha" => new TestBmpBuilder(4, 3, 32)
                .Header(108)
                .Compression(3)
                .Masks(0xFF0000, 0xFF00, 0xFF, 0xFF000000)
                .Values(Values(12, 1L << 32))
                .Build(),
            _ => new TestBmpBuilder(5, 3, 24)
                .Header(124)
                .Profile(new TestProfileBuilder("RGB ").Build())
                .Values(Values(15, 1 << 24))
                .Build(),
        };
    }
}
