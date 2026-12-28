using System.Security.Cryptography;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The decoder of a WebP's lossy data (P4 image formats spec, WP-03), against the samples that libwebp's <c>dwebp</c> gave
/// for the same data. Every comparison is exact.
/// </summary>
public sealed class Vp8DecoderTests
{
    // Names a folder to write each kind to, for make_vp8_samples.py.
    private const string WriteVariable = "MAVIRAY_PDF_WRITE_VP8_KINDS";

    private const string Refused = "refused";
    private const string EndsEarly = "The WebP is damaged: its image data ends before its last pixel.";

    // What dwebp gave: the samples' SHA-256, or that it refused the file.
    private static readonly Dictionary<string, string> Expected = File.ReadLines(TestImages.FilePath("vp8-samples.txt"))
        .Where(line => !line.StartsWith('#'))
        .Select(line => line.Split("  ", 2))
        .ToDictionary(parts => parts[1], parts => parts[0]);

    public static TheoryData<string> KindNames => [.. Vp8Kinds.All.Keys];

    public static TheoryData<string> SizeNames => [.. Vp8Kinds.Sizes.Keys];

    public static TheoryData<string> CutNames => [.. Vp8Kinds.Cuts.Keys];

    [Theory]
    [MemberData(nameof(KindNames))]
    public void EachKindMatchesDwebp(string name) => Assert.Equal(Expected[name], Digest(Vp8Kinds.All[name].Build()));

    [Theory]
    [MemberData(nameof(SizeNames))]
    public void EachSizeIsRight(string name) => Assert.Equal(Expected[name], Digest(Vp8Kinds.Sizes[name].Build()));

    // The rows of a macroblock and those of the one above it are kept, for the chroma's interpolation.
    [Fact]
    public void RowsCanBeAskedForAgain()
    {
        var data = Vp8Kinds.Mixed(40, 70).Build();
        var expected = Samples(data);
        var decoder = new Vp8Decoder(data);

        for (var last = 0; last < 70; last++)
        {
            for (var row = last; row >= Math.Max(0, last - 16); row--)
            {
                Assert.Equal(expected.Luma.AsSpan(40 * row, 40), decoder.Luma(row));
            }

            for (var row = last / 2; row >= Math.Max(0, (last / 2) - 8); row--)
            {
                Assert.Equal(expected.Blue.AsSpan(20 * row, 20), decoder.Chroma(0, row));
                Assert.Equal(expected.Red.AsSpan(20 * row, 20), decoder.Chroma(1, row));
            }
        }
    }

    [Theory]
    [MemberData(nameof(CutNames))]
    public void DataThatEndsEarlyIsDamage(string name)
    {
        var data = Vp8Kinds.Cuts[name];

        if (Expected[name] == Refused)
        {
            Assert.Equal(EndsEarly, Assert.Throws<InvalidDataException>(() => Vp8Decoder.Check(data)).Message);
            Assert.Equal(EndsEarly, Assert.Throws<InvalidDataException>(() => Samples(data)).Message);
        }
        else
        {
            Vp8Decoder.Check(data);
            Assert.Equal(Expected[name], Digest(data));
        }
    }

    [Fact]
    public void AMissingTableOfPartitionsIsDamage()
    {
        var writer = Vp8Kinds.Mixed(16, 16) with { PartitionCount = 8 };
        var data = writer.Join(writer.Partitions().First, new byte[20]);

        Assert.Equal(EndsEarly, Assert.Throws<InvalidDataException>(() => Vp8Decoder.Check(data)).Message);
        Assert.Equal(EndsEarly, Assert.Throws<InvalidDataException>(() => new Vp8Decoder(data)).Message);
    }

    // The range starts at 255, and the value that the data holds is always under it (section 7.3), so no encoder writes this.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void APartitionThatStartsWithFFIsDamage(int partition)
    {
        const string Message = "The WebP is damaged: one of its image's partitions starts with 0xFF.";
        var writer = Vp8Kinds.Mixed(40, 32) with { PartitionCount = 2 };
        var (first, others) = writer.Partitions();
        byte[][] all = [first, .. others];
        all[partition][0] = 0xFE;
        var highest = writer.Join(all[0], all[1..]);
        all[partition][0] = 0xFF;
        var data = writer.Join(all[0], all[1..]);

        Assert.NotEqual(Message, Record.Exception(() => Vp8Decoder.Check(highest))?.Message);
        Assert.Equal(Message, Assert.Throws<InvalidDataException>(() => Vp8Decoder.Check(data)).Message);
        Assert.Equal(Message, Assert.Throws<InvalidDataException>(() => Samples(data)).Message);
    }

    // The second row has only macroblocks without coefficients, so nothing of its partition is read.
    [Fact]
    public void APartitionThatNothingReadsIsNotDamage()
    {
        var writer = Vp8Kinds.Mixed(40, 32) with { PartitionCount = 2, IsSkipped = macroblock => macroblock >= 3 };
        var (first, others) = writer.Partitions();
        var expected = Digest(writer.Build());

        Assert.All(
            new byte[][] { [], [0xFF], [0xFF, 0xFF, 0xFF] },
            second =>
            {
                var data = writer.Join(first, others[0], second);
                Vp8Decoder.Check(data);
                Assert.Equal(expected, Digest(data));
            });
    }

    // One row of macroblocks, so the second partition has no use.
    [Fact]
    public void WhatIsNotDamage()
    {
        var writer = Vp8Kinds.Mixed(40, 16) with { PartitionCount = 2 };
        var (first, others) = writer.Partitions();
        var tooLong = writer.Join(first, others);
        tooLong[Vp8Header.Length + first.Length + 1] += 100;
        byte[] more = [1, 2, 3];

        var expected = Digest(writer.Build());

        Assert.All(
            [
                tooLong,
                writer.Join(first, others[0], []),
                writer.Join(first, others[0], [0xFF]),
                writer.Join(first, others[0], [.. others[1], .. more]),
                writer.Join(first, [.. others[0], .. more], others[1]),
                writer.Join([.. first, .. more], others),
            ],
            data =>
            {
                Vp8Decoder.Check(data);
                Assert.Equal(expected, Digest(data));
            });
    }

    [Fact]
    public void CheckBuildsNoPixels()
    {
        var data = Vp8Kinds.Mixed(4_096, 64).Build();
        Samples(data);
        Vp8Decoder.Check(data);

        var before = GC.GetAllocatedBytesForCurrentThread();
        Vp8Decoder.Check(data);
        var check = GC.GetAllocatedBytesForCurrentThread() - before;
        before = GC.GetAllocatedBytesForCurrentThread();
        new Vp8Decoder(data).Luma(63);
        var decoding = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.InRange(check, 1, decoding / 4);
    }

    // A kind that changes needs its samples from dwebp again.
    [Fact]
    public void EachKindHasItsSamples()
    {
        var kinds = Vp8Kinds.All.Concat(Vp8Kinds.Sizes).Select(kind => KeyValuePair.Create(kind.Key, kind.Value.Build()))
            .Concat(Vp8Kinds.Cuts).ToDictionary();
        if (Environment.GetEnvironmentVariable(WriteVariable) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            foreach (var (name, data) in kinds)
            {
                File.WriteAllBytes(Path.Combine(folder, name + ".webp"), TestWebP.File(TestWebP.Chunk("VP8 ", data)));
            }
        }

        Assert.Equal(kinds.Keys.Order(StringComparer.Ordinal), Expected.Keys.Order(StringComparer.Ordinal));
    }

    private static string Digest(byte[] data)
    {
        var (luma, blue, red) = Samples(data);
        return Convert.ToHexStringLower(SHA256.HashData([.. luma, .. blue, .. red]));
    }

    private static (byte[] Luma, byte[] Blue, byte[] Red) Samples(byte[] data)
    {
        var decoder = new Vp8Decoder(data);
        var (width, height) = ((decoder.Width + 1) / 2, (decoder.Height + 1) / 2);
        var samples = (Luma: new byte[decoder.Width * decoder.Height], Blue: new byte[width * height], Red: new byte[width * height]);
        for (var row = 0; row < decoder.Height; row++)
        {
            decoder.Luma(row).CopyTo(samples.Luma.AsSpan(decoder.Width * row));
            if (row % 2 == 0)
            {
                decoder.Chroma(0, row / 2).CopyTo(samples.Blue.AsSpan(width * row / 2));
                decoder.Chroma(1, row / 2).CopyTo(samples.Red.AsSpan(width * row / 2));
            }
        }

        return samples;
    }
}
