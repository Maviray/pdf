using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The compressions of a TIFF's strips (P4 image formats spec, TF-02), against what the builder's own encoders were given. That
/// other programs' files read the same is shown by <c>TiffImageTests</c>.
/// </summary>
public sealed class TiffDataTests
{
    private const int Stored = 1;
    private const int Lzw = 5;
    private const int Deflate = 8;
    private const int PackBits = 32_773;

    public static TheoryData<int> Compressions => [Stored, Lzw, Deflate, 32_946, PackBits];

    [Theory]
    [MemberData(nameof(Compressions))]
    public void EachCompressionGivesItsBytes(int compression)
    {
        using var data = TiffData.For(compression, "strip");
        var number = 0;
        foreach (var length in new[] { 1, 2, 127, 128, 129, 130, 511, 512, 513, 5_000, 100_000 })
        {
            foreach (var bytes in new[] { Noise(length), new byte[length], Text(length) })
            {
                var packed = Packed(compression, bytes);
                foreach (var piece in new[] { length, 7, 1 })
                {
                    // One reader takes them all, so nothing of a strip may stay for the next.
                    data.Start(packed, number++);
                    var read = new byte[length];
                    for (var at = 0; at < length; at += piece)
                    {
                        data.Read(read.AsSpan(at, Math.Min(piece, length - at)));
                    }

                    data.End();
                    Assert.True(bytes.AsSpan().SequenceEqual(read), $"{length} bytes in pieces of {piece}");
                }
            }
        }
    }

    // Section 13's example: the codes 256, 7, 258, 8, 8, 258, 6, 6 and 257, of nine bits each.
    [Fact]
    public void TheSpecificationsExampleIsRead()
    {
        var writer = new TestTiffBitWriter();
        foreach (var code in new[] { 256, 7, 258, 8, 8, 258, 6, 6, 257 })
        {
            writer.Put(code, 9);
        }

        Assert.Equal([7, 7, 7, 8, 8, 7, 7, 6, 6], Read(Lzw, writer.ToArray(), 9));
        Assert.Equal(writer.ToArray(), TestTiffCodes.Lzw([7, 7, 7, 8, 8, 7, 7, 6, 6]));
    }

    // Noise fills the table every 3,800 bytes or so, and passes each width on the way.
    [Theory]
    [InlineData(4_094, true)]
    [InlineData(4_093, true)]
    [InlineData(4_095, true)]
    [InlineData(600, true)]
    [InlineData(4_094, false)]
    public void LzwWidthsGrowOneCodeEarly(int last, bool clearsFirst)
    {
        // The first byte isn't 0, which would look like the old kind without a clear code before it.
        byte[] bytes = [200, .. Noise(50_000)];

        Assert.Equal(bytes, Read(Lzw, TestTiffCodes.Lzw(bytes, clearsFirst, last: last), bytes.Length));
    }

    // A writer that doesn't clear a full table goes on with it.
    [Fact]
    public void AFullTableStays()
    {
        var bytes = Noise(3_838);
        var writer = new TestTiffBitWriter();
        writer.Put(256, 9);
        for (var i = 0; i < bytes.Length; i++)
        {
            writer.Put(bytes[i], Width(258 + i));
        }

        // The last entry, 4095, is made by its own first use: the last byte twice.
        writer.Put(4_095, 12);
        writer.Put(4_095, 12);
        writer.Put(bytes[0], 12);

        Assert.Equal([.. bytes, .. Enumerable.Repeat(bytes[^1], 4), bytes[0]], Read(Lzw, writer.ToArray(), bytes.Length + 5));

        static int Width(int next) => next < 512 ? 9 : next < 1_024 ? 10 : next < 2_048 ? 11 : 12;
    }

    // Its first code, 256 in nine bits, the lowest first. The other bits of the second byte are the next code's.
    [Theory]
    [InlineData(0x01)]
    [InlineData(0x4F)]
    [InlineData(0xFF)]
    public void TheOldLzwIsRefused(byte second)
    {
        using var data = TiffData.For(Lzw, "strip");

        Assert.Equal(
            "The TIFF has the LZW compression from before TIFF 6.0, which the library doesn't read.",
            Assert.Throws<NotSupportedException>(() => data.Start(new byte[] { 0, second, 2, 3 }, 0)).Message);
    }

    [Theory]
    [MemberData(nameof(Compressions))]
    public void DataThatEndsEarlyIsDamage(int compression)
    {
        using var data = TiffData.For(compression, "tile");
        byte[] bytes = [.. Noise(90), .. new byte[90], .. Text(90)];
        var packed = Packed(compression, bytes);
        var whole = 0;
        for (var length = 0; length <= packed.Length; length++)
        {
            data.Start(packed.AsMemory(0, length), 6);
            var read = new byte[bytes.Length];
            if (Record.Exception(() => data.Read(read)) is { } error)
            {
                Assert.IsType<InvalidDataException>(error);
                Assert.Equal("The TIFF is damaged: its tile 7 ends before its last pixel.", error.Message);
                Assert.Equal(0, whole);
                continue;
            }

            Assert.Equal(bytes, read);
            whole++;
        }

        Assert.InRange(whole, 1, 9); // without its end code, or its checksum of four bytes and the bits before it
    }

    // It ends as it should, before the page does. What follows an end that the data has itself isn't the picture's.
    [Theory]
    [MemberData(nameof(Compressions))]
    public void DataThatIsWholeCanEndEarly(int compression)
    {
        var packed = Packed(compression, Text(100));
        var hasAnEnd = compression is Lzw or Deflate or 32_946;

        Assert.Equal(
            "The TIFF is damaged: its strip 1 ends before its last pixel.",
            Assert.Throws<InvalidDataException>(() => Read(compression, hasAnEnd ? [.. packed, .. packed] : packed, 101)).Message);
    }

    // The strips before it stop inside a run, a string or bytes as they are.
    [Theory]
    [MemberData(nameof(Compressions))]
    public void EachStripStartsAfresh(int compression)
    {
        using var data = TiffData.For(compression, "strip");
        byte[][] strips = [new byte[90], Text(90), Noise(90)];
        for (var i = 0; i < 9; i++)
        {
            var read = new byte[i < 8 ? 50 : 90];
            data.Start(Packed(compression, strips[i % 3]), i);
            data.Read(read);

            Assert.Equal(strips[i % 3][..read.Length], read);
        }
    }

    [Theory]
    [MemberData(nameof(Compressions))]
    public void WhatFollowsTheLastPixelIsIgnored(int compression)
    {
        var bytes = Text(1_000);
        var packed = Packed(compression, bytes);

        Assert.Equal(bytes[..700], Read(compression, packed, 700));
        Assert.Equal(bytes, Read(compression, [.. packed, 1, 2, 3], 1_000));
    }

    // 128 says nothing, wherever it is.
    [Fact]
    public void PackBitsSkips128() => Assert.Equal([5, 5, 5, 1, 2, 9], Read(PackBits, [128, 254, 5, 128, 128, 1, 1, 2, 0, 9, 128], 6));

    [Theory]
    [InlineData("a code past the table", "has a wrong code")]
    [InlineData("an entry after a clear code", "has a wrong code")]
    [InlineData("a wrong checksum", "isn't zlib data")]
    [InlineData("a wrong header", "isn't zlib data")]
    [InlineData("a wrong block", "isn't zlib data")]
    public void EachDamageHasItsMessage(string damage, string problem)
    {
        var writer = new TestTiffBitWriter();
        foreach (var code in damage == "a code past the table" ? [256, 7, 259] : new[] { 256, 258 })
        {
            writer.Put(code, 9);
        }

        var zlib = Packed(Deflate, Text(100));
        switch (damage)
        {
            case "a wrong checksum":
                zlib[^1] ^= 1;
                break;
            case "a wrong header":
                zlib[0] = 0;
                break;
            default:
                zlib[2] = 0xFF;
                break;
        }

        var (compression, packed) = problem == "has a wrong code" ? (Lzw, writer.ToArray()) : (Deflate, zlib);

        Assert.Equal(
            $"The TIFF is damaged: its strip 1 {problem}.",
            Assert.Throws<InvalidDataException>(() => Read(compression, packed, 100)).Message);
    }

    // .NET gives zlib the data in pieces of 8,192 bytes, so a checksum may be in one that the last pixel doesn't need.
    [Fact]
    public void AWrongChecksumIsFoundWhereverItIs()
    {
        for (var length = 8_170; length <= 8_190; length++)
        {
            var zlib = Packed(Deflate, Noise(length));
            Assert.Equal(length, Read(Deflate, zlib, length).Length);

            zlib[^1] ^= 1;
            Assert.Throws<InvalidDataException>(() => Read(Deflate, zlib, length));
        }
    }

    private static byte[] Read(int compression, byte[] packed, int length)
    {
        using var data = TiffData.For(compression, "strip");
        data.Start(packed, 0);
        var bytes = new byte[length];
        data.Read(bytes);
        data.End();
        return bytes;
    }

    private static byte[] Packed(int compression, byte[] bytes) => compression switch
    {
        Lzw => TestTiffCodes.Lzw(bytes),
        PackBits => TestTiffCodes.PackBits(bytes, bytes.Length),
        Deflate or 32_946 => TestTiffCodes.Deflate(bytes),
        _ => bytes,
    };

    private static byte[] Noise(int length)
    {
        var bytes = new byte[length];
        new Random(253).NextBytes(bytes);
        return bytes;
    }

    // Short runs, and strings that come back.
    private static byte[] Text(int length) => [.. Enumerable.Range(0, length).Select(i => (byte)((i / 3 % 11) + (i / 500)))];
}
