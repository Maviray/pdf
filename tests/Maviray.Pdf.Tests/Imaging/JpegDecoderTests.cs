using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Sequential JPEGs whose samples stay as the file stores them (spec JD-01). The files are
/// <see cref="TestJpegEncoder"/>'s, and what they must decode to is the inverse DCT of the coefficients it was given.
/// </summary>
public sealed class JpegDecoderTests
{
    public static TheoryData<string> Kinds => new()
    {
        "grey", "grey with factors", "cmyk", "rgb", "extended with 16-bit quantizers", "1 x 1", "8 x 8", "9 x 17",
    };

    // The grey one with factors of 2 by 2 has 5 blocks a side, which a scan of one component sends, and 6 in whole MCUs.
    [Theory]
    [MemberData(nameof(Kinds))]
    public void EachKindDecodesToItsCoefficients(string kind)
    {
        var (width, height) = kind switch { "1 x 1" => (1, 1), "8 x 8" => (8, 8), "9 x 17" => (9, 17), "grey with factors" => (37, 37), _ => (45, 37) };
        var encoder = kind switch
        {
            "grey with factors" => new TestJpegEncoder(width, height, (1, 2, 2)),
            "cmyk" => Cmyk(),
            "rgb" => new TestJpegEncoder(width, height, (1, 1, 1), (2, 1, 1), (3, 1, 1)).Adobe(0),
            "extended with 16-bit quantizers" => new TestJpegEncoder(width, height, (1, 1, 1)).Frame(0xC1).Quantizer(0, 300, sixteenBits: true),
            _ => new TestJpegEncoder(width, height, (1, 1, 1)),
        };
        var channels = kind switch { "cmyk" => 4, "rgb" => 3, _ => 1 };

        var samples = Decoded(encoder.Build());

        Assert.Equal((width, height, channels, JpegColours.AsStored), (samples.Width, samples.Height, samples.Channels, samples.Colours));
        Assert.Equal(Expected(encoder, width, height, channels), Rows(samples));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(5, false)]
    [InlineData(3, true)]
    [InlineData(0, true)]
    public void ScansAndIntervalsDoNotMatter(int interval, bool separate)
    {
        var encoder = Cmyk().RestartInterval(interval);
        if (separate)
        {
            encoder.Scan([3]).Scan([0]).Scan([2]).Scan([1]);
        }

        Assert.Equal(Expected(Cmyk(), 45, 37, 4), Rows(Decoded(encoder.Build())));
    }

    // Each scan reads the Huffman tables as they stand at its header, and a component keeps the quantizers of its first
    // scan (T.81, B.2.4; P4.6 plan, ruling 9).
    [Fact]
    public void TablesBetweenScansCount()
    {
        var encoder = Cmyk()
            .Scan([0])
            .ReversedAcTable()
            .Segment(0xDB, [0x00, .. Enumerable.Repeat((byte)50, 64)])
            .Scan([1])
            .Scan([2, 3]);

        Assert.Equal(Expected(Cmyk(), 45, 37, 4), Rows(Decoded(encoder.Build())));
    }

    // From none to 4 MCUs, to 7, and to none again: an interval of 0 ends them (T.81, B.2.4.4; ruling 9).
    [Fact]
    public void AnIntervalCountsForTheScansAfterIt()
    {
        var encoder = Cmyk().Scan([0]).NextInterval(4).Scan([1]).NextInterval(7).Scan([2]).NextInterval(0).Scan([3]);

        Assert.Equal(Expected(Cmyk(), 45, 37, 4), Rows(Decoded(encoder.Build())));
    }

    // T.81 allows tables 2 and 3 in extended and progressive frames only, and ruling 9 reads them in every frame.
    [Theory]
    [InlineData(0xC0)]
    [InlineData(0xC1)]
    public void EachComponentReadsItsOwnHuffmanTables(byte frame)
    {
        var encoder = Cmyk().Frame(frame).HuffmanTables(0, 3, 2).HuffmanTables(1, 2, 3).HuffmanTables(2, 1, 0).HuffmanTables(3, 0, 1);

        Assert.Equal(Expected(Cmyk(), 45, 37, 4), Rows(Decoded(encoder.Build())));
    }

    // P4.6 plan, ruling 8: every coefficient is known all the same. The bit reader reads up to 8 bytes ahead, so only
    // bytes past those are left for the decoder to pass over.
    [Theory]
    [InlineData("bytes after the last MCU")]
    [InlineData("bytes past the read-ahead between two scans")]
    [InlineData("a restart marker after the last MCU")]
    [InlineData("bytes before a restart marker")]
    [InlineData("a band in a sequential scan")]
    [InlineData("a fill byte before a stuffed one")]
    public void WhatIsNotDamageDecodes(string oddity)
    {
        var file = oddity switch
        {
            "bytes after the last MCU" => Cmyk().Scan([0, 1, 2, 3]).Raw(1, 2, 3).Build(),
            "bytes past the read-ahead between two scans" => Cmyk().Scan([0, 1]).Raw([.. new byte[20], 0xFF, 0x00, 0x12, 0xFF, 0xFF, 0x00, 0x34]).Scan([2, 3]).Build(),
            "a restart marker after the last MCU" => Cmyk().Scan([0, 1, 2, 3]).Raw(0xFF, 0xD0).Build(),
            "bytes before a restart marker" => Inserted(Cmyk().RestartInterval(4).Build(), [0xFF, 0xD0], [0x12, 0x34]),
            "a band in a sequential scan" => Cmyk().Scan([0, 1, 2, 3], 0, 0, 1, 2).Build(),
            _ => Inserted(Cmyk().Build(), [0xFF, 0x00], [0xFF]),
        };

        Assert.Equal(Expected(Cmyk(), 45, 37, 4), Rows(Decoded(file)));
    }

    // Four components at 2 by 2 make an MCU of 16 blocks, more than T.81's 10 (B.2.3).
    [Fact]
    public void AnMcuOfSixteenBlocksDecodes()
    {
        var encoder = new TestJpegEncoder(45, 37, (1, 2, 2), (2, 2, 2), (3, 2, 2), (4, 2, 2));

        Assert.Equal(Expected(encoder, 45, 37, 4), Rows(Decoded(encoder.Build())));
    }

    // A run of 15 to coefficient 15, then three of 16 zeros: exactly 64, without an end of block.
    [Fact]
    public void ARunToTheEndOfTheBlockNeedsNoEndOfBlock()
    {
        var file = JpegDamageTests.WithScanData(new TestJpegEncoder(8, 8, (1, 1, 1)).Build(), "0000 11100001 1 11110000 11110000 11110000");

        var encoder = new TestJpegEncoder(8, 8, (1, 1, 1)).Empty().Coefficient(0, 0, 15, 1);
        Assert.Equal(Expected(encoder, 8, 8, 1), Rows(Decoded(file)));
    }

    // DS-06: 64 bytes for each block of whole MCUs. 16,384 by 16,384 takes exactly the limit.
    [Theory]
    [InlineData(16_392, 16_384, "it would take 268,566,528 bytes to decode and scale, more than the 268,435,456 the library allows")]
    [InlineData(16_384, 16_384, "its data is too short for its 4,194,304 blocks")]
    public void TheLimitIsWorkedOutFromTheHeader(int width, int height, string reason)
    {
        var image = JpegImage.Read(new TestJpegBuilder().Tables().Frame(width, height, 1).Scan(1, 2, 3).End().Build());

        Assert.Null(JpegDecoder.Decode(image, out var problem));
        Assert.Equal(reason, problem);
    }

    [Fact]
    public void AHugeFrameWithLittleDataAllocatesNothing()
    {
        var image = JpegImage.Read(new TestJpegBuilder().Tables().Frame(16_384, 16_384, 1).Scan(1, 2, 3).End().Build());
        _ = JpegDecoder.Decode(image, out _);

        var before = GC.GetAllocatedBytesForCurrentThread();
        _ = JpegDecoder.Decode(image, out _);

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1 << 20);
    }

    [Fact]
    public void ARowOutsideTheImageIsRefused()
    {
        var samples = Decoded(new TestJpegEncoder(9, 17, (1, 1, 1)).Build());

        Assert.Throws<ArgumentOutOfRangeException>(() => samples.CopyRow(-1, new byte[9]));
        Assert.Throws<ArgumentOutOfRangeException>(() => samples.CopyRow(17, new byte[9]));
        Assert.Throws<ArgumentException>(() => samples.CopyRow(0, new byte[8]));
    }

    internal static JpegSamples Decoded(byte[] file)
    {
        var samples = JpegDecoder.Decode(JpegImage.Read(file), out var problem);
        Assert.True(samples is not null, problem);
        Assert.Null(problem);
        return samples;
    }

    internal static byte[] Rows(JpegSamples samples)
    {
        var length = samples.Width * samples.Channels;
        var rows = new byte[length * samples.Height];
        for (var row = 0; row < samples.Height; row++)
        {
            samples.CopyRow(row, rows.AsSpan(row * length, length));
        }

        return rows;
    }

    /// <summary>What a file whose components all have the same factors decodes to: the inverse DCT of each of its blocks.</summary>
    internal static byte[] Expected(TestJpegEncoder encoder, int width, int height, int channels)
    {
        var expected = new byte[width * height * channels];
        for (var channel = 0; channel < channels; channel++)
        {
            var quantizers = Enumerable.Repeat(encoder.QuantizerOf(channel), 64).ToArray();
            var samples = new byte[64];
            for (var block = 0; block < encoder.BlockCount(channel); block++)
            {
                InverseDct.Transform(encoder.Block(channel, block), quantizers, samples, 8);
                var (down, across) = Math.DivRem(block, encoder.BlocksWide(channel));
                for (var i = 0; i < 64; i++)
                {
                    var (y, x) = ((down * 8) + (i / 8), (across * 8) + (i % 8));
                    if (x < width && y < height)
                    {
                        expected[(((y * width) + x) * channels) + channel] = samples[i];
                    }
                }
            }
        }

        return expected;
    }

    private static TestJpegEncoder Cmyk() => new(45, 37, (1, 1, 1), (2, 1, 1), (3, 1, 1), (4, 1, 1));

    // The file with bytes put before the first place, in its first scan's data, that holds those given.
    private static byte[] Inserted(byte[] file, byte[] place, byte[] bytes)
    {
        var scan = file.AsSpan().IndexOf((ReadOnlySpan<byte>)[0xFF, 0xDA]);
        var at = file.AsSpan(scan + 2).IndexOf(place);
        Assert.True(at >= 0, "the scan's data doesn't hold the place");
        return [.. file[..(scan + 2 + at)], .. bytes, .. file[(scan + 2 + at)..]];
    }
}
