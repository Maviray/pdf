using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The JPEGs the library writes (spec JE-01 and JE-02): their segments, their colours and their edges, and the library's own
/// decoder reading them back. <see cref="JpegEncoderReadersTests"/> has other programs read them.
/// </summary>
public sealed class JpegEncoderTests
{
    private static readonly int[] Sizes = [1, 7, 8, 9, 16, 17];

    /// <summary>Channels, and Y's sampling factors: grey, RGB at each pair, and CMYK.</summary>
    public static TheoryData<int, int, int> Kinds => new()
    {
        { 1, 1, 1 }, { 3, 1, 1 }, { 3, 2, 1 }, { 3, 1, 2 }, { 3, 2, 2 }, { 4, 1, 1 },
    };

    [Theory]
    [InlineData(1, 1, new byte[] { 1, 0x11, 0 }, new byte[] { 1, 0x00 })]
    [InlineData(3, 2, new byte[] { 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1 }, new byte[] { 1, 0x00, 2, 0x11, 3, 0x11 })]
    [InlineData(4, 1, new byte[] { 1, 0x11, 0, 2, 0x11, 0, 3, 0x11, 0, 4, 0x11, 0 }, new byte[] { 1, 0x00, 2, 0x00, 3, 0x00, 4, 0x00 })]
    public void TheSegmentsAreAsJe01Says(int channels, int factor, byte[] frame, byte[] scan)
    {
        var segments = Segments(JpegEncoder.Encode(Noise(300, 20, channels), 300, 20, channels, (factor, factor), 85));

        Assert.Equal(channels == 4 ? [0xEE, 0xDB, 0xC0, 0xC4, 0xDA] : [0xDB, 0xC0, 0xC4, 0xDA], segments.Select(segment => (int)segment.Marker));
        if (channels == 4)
        {
            Assert.Equal([.. "Adobe"u8, 0, 100, 0, 0, 0, 0, 0], segments[0].Payload);
        }

        var payloads = segments.ToDictionary(segment => segment.Marker, segment => segment.Payload);
        var luminance = JpegQuantizers.Luminance(85).Select(entry => (byte)entry);
        var chrominance = JpegQuantizers.Chrominance(85).Select(entry => (byte)entry);
        Assert.Equal(channels == 3 ? [0, .. luminance, 1, .. chrominance] : [0, .. luminance], payloads[0xDB]);
        Assert.Equal([8, 0, 20, 300 >> 8, 300 & 0xFF, (byte)channels, .. frame], payloads[0xC0]);
        Assert.Equal(channels == 3 ? [0x00, 0x10, 0x01, 0x11] : [0x00, 0x10], HuffmanTables(payloads[0xC4]).Select(table => (int)table.Number));
        Assert.Equal([(byte)channels, .. scan, 0, 63, 0], payloads[0xDA]);
    }

    // JFIF 1.02's equations, each rounded to the nearest. Red's Cr and blue's Cb come to 255.5, so 256, which is held to 255.
    [Theory]
    [InlineData(new byte[] { 255, 0, 0 }, new byte[] { 76, 85, 255 })]
    [InlineData(new byte[] { 0, 255, 0 }, new byte[] { 150, 44, 21 })]
    [InlineData(new byte[] { 0, 0, 255 }, new byte[] { 29, 255, 107 })]
    [InlineData(new byte[] { 255, 255, 255 }, new byte[] { 255, 128, 128 })]
    [InlineData(new byte[] { 0, 0, 0 }, new byte[] { 0, 128, 128 })]
    [InlineData(new byte[] { 10, 200, 90 }, new byte[] { 131, 105, 42 })]
    public void RgbBecomesYCbCr(byte[] rgb, byte[] expected)
    {
        var samples = Enumerable.Repeat(rgb, 16 * 16).SelectMany(pixel => pixel).ToArray();

        var stored = JpegDecoderTests.Rows(JpegDecoderTests.Decoded(WithoutConversion(JpegEncoder.Encode(samples, 16, 16, 3, (1, 1), 100))));

        Assert.All(stored.Chunk(3), pixel => Assert.Equal(expected, pixel));
    }

    // Of 254, red's Y, Cb and Cr are 76, 85 and 255, and blue's 29, 255 and 107: those of 255 once 256 is held to 255. A
    // decoder that clamps wouldn't show a 256, so the files are compared.
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void ChromaIsHeldTo255(int channel)
    {
        var (pure, less) = (new byte[8 * 8 * 3], new byte[8 * 8 * 3]);
        for (var i = channel; i < pure.Length; i += 3)
        {
            (pure[i], less[i]) = (255, 254);
        }

        Assert.Equal(JpegEncoder.Encode(less, 8, 8, 3, (1, 1), 100), JpegEncoder.Encode(pure, 8, 8, 3, (1, 1), 100));
    }

    // The four pixels' own Cb and Cr, each rounded, average to 102 and 119 (P4.7 plan, ruling 4).
    [Fact]
    public void SubsampledChromaIsRoundedOnce()
    {
        byte[][] pixels = [[132, 105, 45], [206, 193, 182], [8, 227, 182], [207, 135, 11]];
        var samples = Enumerable.Range(0, 16 * 16).SelectMany(i => pixels[(i / 16 % 2 * 2) + (i % 2)]).ToArray();

        var stored = JpegDecoderTests.Rows(JpegDecoderTests.Decoded(WithoutConversion(JpegEncoder.Encode(samples, 16, 16, 3, (2, 2), 100))));

        Assert.All(stored.Chunk(3), pixel => Assert.Equal([103, 120], pixel[1..]));
    }

    [Theory]
    [InlineData(1, 1, 1, 9, 9)]
    [InlineData(3, 1, 1, 17, 19)]
    [InlineData(3, 2, 1, 17, 19)]
    [InlineData(3, 1, 2, 17, 19)]
    [InlineData(3, 2, 2, 17, 19)]
    public void TheEdgeIsRepeated(int channels, int horizontal, int vertical, int width, int height)
    {
        var samples = Noise(width, height, channels);
        var (wide, high) = (WholeMcus(width, horizontal), WholeMcus(height, vertical));
        var padded = new byte[wide * high * channels];
        for (var i = 0; i < padded.Length; i++)
        {
            var (row, column) = (Math.Min(i / channels / wide, height - 1), Math.Min(i / channels % wide, width - 1));
            padded[i] = samples[(((row * width) + column) * channels) + (i % channels)];
        }

        var file = Segments(JpegEncoder.Encode(samples, width, height, channels, (horizontal, vertical), 90));
        var expected = Segments(JpegEncoder.Encode(padded, wide, high, channels, (horizontal, vertical), 90));

        Assert.Equal(expected.Where(segment => segment.Marker != 0xC0), file.Where(segment => segment.Marker != 0xC0), Same);
    }

    // Every channel rises to the right and down, so a block out of place shows, and Cb and Cr change both ways too.
    [Theory]
    [MemberData(nameof(Kinds))]
    public void EverySizeReadsBack(int channels, int horizontal, int vertical)
    {
        var largest = 0;
        foreach (var (width, height) in Sizes.SelectMany(width => Sizes.Select(height => (width, height))))
        {
            var samples = new byte[width * height * channels];
            for (var i = 0; i < samples.Length; i++)
            {
                var (row, column, channel) = (i / channels / width, i / channels % width, i % channels);
                samples[i] = (byte)(40 + (30 * channel) + ((channel == 2 ? 1 : 3) * column) + ((channel == 1 ? 4 : 2) * row));
            }

            var read = JpegDecoderTests.Decoded(JpegEncoder.Encode(samples, width, height, channels, (horizontal, vertical), 100));

            var colours = channels == 3 ? JpegColours.YCbCr : JpegColours.AsStored;
            Assert.Equal((width, height, channels, colours), (read.Width, read.Height, read.Channels, read.Colours));
            largest = Math.Max(largest, LargestError(samples, read));
        }

        Assert.InRange(largest, 0, channels == 3 ? 3 : 1);
    }

    // Grey's luma is the grey itself, and its chroma 128.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(16, 16)]
    [InlineData(17, 33)]
    [InlineData(61, 47)]
    public void PlanesMakeTheSameFileAsRgb(int width, int height)
    {
        var grey = Noise(width, height, 1);
        byte[] rgb = [.. grey.SelectMany(sample => new[] { sample, sample, sample })];

        var file = JpegEncoder.Encode(Planes((component, x, y) => component == 0 ? grey[(y * width) + x] : 128), width, height, 85);

        Assert.Equal(JpegEncoder.Encode(rgb, width, height, 3, (2, 2), 85), file);
    }

    // Each of 3 by 3 MCUs has colours of its own. Beside its edges, Pillow mixes the chroma of two.
    [Fact]
    public void PlanesKeepTheirPlaces()
    {
        static int Colour(int component, int across, int down) => component switch
        {
            0 => 40 + (20 * ((3 * down) + across)),
            1 => 200 - (15 * ((3 * across) + down)),
            _ => 60 + (18 * (((15 * down) + (5 * across)) % 9)),
        };

        var file = JpegEncoder.Encode(
            Planes((component, x, y) => Colour(component, x / (component == 0 ? 16 : 8), y / (component == 0 ? 16 : 8))), 48, 48, 100);

        var read = Pillow.ReadRaw(GeneratedFiles.SaveAs(WithoutConversion(file), ".jpg"));
        Assert.Equal((48, 48, 48 * 48 * 3), (read.Width, read.Height, read.Samples.Length));
        for (var i = 0; i < read.Samples.Length; i++)
        {
            var (x, y, component) = (i / 3 % 48, i / 3 / 48, i % 3);
            if (x % 16 is > 1 and < 14 && y % 16 is > 1 and < 14)
            {
                Assert.InRange(read.Samples[i] - Colour(component, x / 16, y / 16), -2, 2);
            }
        }
    }

    // The decoder's interpolation moves a chroma sample by up to a quarter of the way to each neighbour.
    [Fact]
    public void EverySizeOfPlanesReadsBack()
    {
        static int Ramp(int component, int x, int y) =>
            component == 0 ? 40 + (3 * x) + (2 * y) : component == 1 ? 40 + (4 * x) + (4 * y) : 230 - (4 * x) - (4 * y);

        foreach (var (width, height) in Enumerable.Range(1, 33).SelectMany(width => Enumerable.Range(1, 33).Select(height => (width, height))))
        {
            var read = JpegDecoderTests.Decoded(WithoutConversion(
                JpegEncoder.Encode(Planes(Ramp), width, height, 100)));

            Assert.Equal((width, height, 3), (read.Width, read.Height, read.Channels));
            var samples = JpegDecoderTests.Rows(read);
            for (var i = 0; i < samples.Length; i++)
            {
                var (x, y, component) = (i / 3 % width, i / 3 / width, i % 3);
                var (expected, most) = component == 0 ? (Ramp(0, x, y), 1) : (Ramp(component, x / 2, y / 2), 3);
                Assert.True(Math.Abs(samples[i] - expected) <= most, $"{width} by {height}, {component} at ({x}, {y}): {samples[i]}, not {expected}");
            }
        }
    }

    [Fact]
    public void RowsAreAskedForInOrder()
    {
        var asked = new List<(int Component, int Row, int Length)>();

        JpegEncoder.Encode((component, row, samples) => asked.Add((component, row, samples.Length)), 33, 35, 85);

        Assert.Equal(
            Enumerable.Range(0, 3).SelectMany(mcu => Enumerable.Range(0, 3).SelectMany(component =>
            {
                var (rows, all, length) = component == 0 ? (16, 35, 33) : (8, 18, 17);
                return Enumerable.Range(mcu * rows, Math.Min(rows, all - (mcu * rows))).Select(row => (component, row, length));
            })),
            asked);
    }

    // A DC difference of 0 and an end of block, each the only symbol of its table: two codes of one bit, 0, and then ones.
    [Fact]
    public void TheLastByteIsFilledWithOnes()
    {
        var file = JpegEncoder.Encode([.. Enumerable.Repeat((byte)128, 8 * 8)], 8, 8, 1, (1, 1), 85);

        Assert.Equal([0b0011_1111], Segments(file)[^1].Data);
    }

    // T.81's longest runs, its largest differences and bytes of FF, which need their stuffed 0, turn up in noise.
    [Fact]
    public void NoiseReadsBack()
    {
        var random = new Random(2331);
        var (runs, stuffed) = (0, 0);
        for (var i = 0; i < 200; i++)
        {
            var (width, height) = (random.Next(1, 41), random.Next(1, 41));
            var channels = random.Next(3) switch { 0 => 1, 1 => 3, _ => 4 };
            var factors = channels == 3 ? (random.Next(1, 3), random.Next(1, 3)) : (1, 1);
            var quality = i % 4 == 0 ? 100 : random.Next(1, 101);
            var samples = Noise(width, height, channels, seed: i);

            var file = JpegEncoder.Encode(samples, width, height, channels, factors, quality);

            var read = JpegDecoderTests.Decoded(file);
            Assert.Equal((width, height, channels), (read.Width, read.Height, read.Channels));
            if (quality == 100 && channels != 3)
            {
                Assert.InRange(LargestError(samples, read), 0, 2);
            }

            var segments = Segments(file);
            var tables = HuffmanTables(segments.Single(segment => segment.Marker == 0xC4).Payload);
            runs += tables.Any(table => table.Number >= 0x10 && table.Symbols.Contains((byte)0xF0)) ? 1 : 0;
            stuffed += segments[^1].Data.AsSpan().IndexOf([(byte)0xFF, (byte)0x00]) >= 0 ? 1 : 0;
        }

        Assert.True(runs > 10 && stuffed > 10, $"{runs} files with a run of 16 zeros, and {stuffed} with an FF");
    }

    // P4.8 counts them (spec DS-06): 2 bytes a coefficient, and the file as it is written and as it is returned. The tables
    // take 38,000 bytes more, whatever the image. Of the stripes' bytes, 3.1 % are FF, each with a zero stuffed after it,
    // against 0.4 % of noise's.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFileIsHeldTwice(bool stripes)
    {
        var samples = stripes
            ? [.. Enumerable.Range(0, 600 * 400 * 3).Select(i => (byte)(32 * ((i / 3 % 600) + (i / 3 / 600))))]
            : Noise(600, 400, 3);
        JpegEncoder.Encode(samples, 600, 400, 3, (1, 1), 100);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var file = JpegEncoder.Encode(samples, 600, 400, 3, (1, 1), 100);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.InRange(allocated - (2 * samples.Length), 2 * file.Length, (2.1 * file.Length) + 45_000);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ThePdfHoldsTheFileItself(int channels, int horizontal, int vertical)
    {
        var file = JpegEncoder.Encode(Noise(20, 10, channels), 20, 10, channels, (horizontal, vertical), 85);

        var image = JpegImage.Read(file);

        Assert.Equal(file, image.Data.ToArray());
        Assert.Equal((20, 10, channels), (image.PixelWidth, image.PixelHeight, image.Components));
        Assert.Equal(channels == 3 ? JpegColours.YCbCr : JpegColours.AsStored, image.Colours);
    }

    [Theory]
    [InlineData("width", 0, 1, 1, 1, 1, 85, 0)]
    [InlineData("width", 65_536, 1, 1, 1, 1, 85, 65_536)]
    [InlineData("height", 1, 0, 1, 1, 1, 85, 0)]
    [InlineData("height", 1, 65_536, 1, 1, 1, 85, 65_536)]
    [InlineData("channels", 1, 1, 0, 1, 1, 85, 0)]
    [InlineData("channels", 1, 1, 2, 1, 1, 85, 2)]
    [InlineData("channels", 1, 1, 5, 1, 1, 85, 5)]
    [InlineData("lumaFactors", 1, 1, 3, 0, 1, 85, 3)]
    [InlineData("lumaFactors", 1, 1, 3, 3, 1, 85, 3)]
    [InlineData("lumaFactors", 1, 1, 3, 1, 0, 85, 3)]
    [InlineData("lumaFactors", 1, 1, 3, 1, 3, 85, 3)]
    [InlineData("quality", 1, 1, 1, 1, 1, 0, 1)]
    [InlineData("quality", 1, 1, 1, 1, 1, 101, 1)]
    public void WhatIsOutOfRange(string name, int width, int height, int channels, int horizontal, int vertical, int quality, int length) =>
        Assert.Throws<ArgumentOutOfRangeException>(name, () => JpegEncoder.Encode(new byte[length], width, height, channels, (horizontal, vertical), quality));

    [Theory]
    [InlineData("width", 0, 1, 85)]
    [InlineData("width", 65_536, 1, 85)]
    [InlineData("height", 1, 0, 85)]
    [InlineData("height", 1, 65_536, 85)]
    [InlineData("quality", 1, 1, 0)]
    [InlineData("quality", 1, 1, 101)]
    public void WhatIsOutOfRangeForPlanes(string name, int width, int height, int quality)
    {
        Assert.Throws<ArgumentOutOfRangeException>(name, () => JpegEncoder.Encode((_, _, _) => { }, width, height, quality));
        Assert.Throws<ArgumentNullException>("read", () => JpegEncoder.Encode(null!, 1, 1, 85));
    }

    [Theory]
    [InlineData("samples", 1, 1, 1, 0)]
    [InlineData("samples", 1, 1, 1, 7)]
    [InlineData("samples", 3, 2, 2, 19)]
    [InlineData("samples", 1, 1, 1, 5, 65_535, 65_535)]
    [InlineData("lumaFactors", 1, 2, 1, 6)]
    [InlineData("lumaFactors", 4, 1, 2, 24)]
    public void WhatDoesNotFitTogether(string name, int channels, int horizontal, int vertical, int length, int width = 3, int height = 2) =>
        Assert.Throws<ArgumentException>(name, () => JpegEncoder.Encode(new byte[length], width, height, channels, (horizontal, vertical), 85));

    /// <summary>Samples without any pattern, the same for the same arguments.</summary>
    private static byte[] Noise(int width, int height, int channels, int seed = 0)
    {
        var samples = new byte[width * height * channels];
        new Random(seed).NextBytes(samples);
        return samples;
    }

    /// <summary>The rows of an image whose components' samples are worked out from their places.</summary>
    private static PlaneRow Planes(Func<int, int, int, int> sample) => (component, row, samples) =>
    {
        for (var x = 0; x < samples.Length; x++)
        {
            samples[x] = (byte)sample(component, x, row);
        }
    };

    private static int WholeMcus(int size, int factor) => (size + (8 * factor) - 1) / (8 * factor) * 8 * factor;

    private static int LargestError(byte[] samples, JpegSamples read) =>
        samples.Zip(JpegDecoderTests.Rows(read), (sample, other) => Math.Abs(sample - other)).Max();

    // An Adobe marker with transform 0 says that the components are RGB, so the decoder gives Y, Cb and Cr themselves.
    private static byte[] WithoutConversion(byte[] file) =>
        [.. file[..2], 0xFF, 0xEE, 0, 14, .. "Adobe"u8, 0, 100, 0, 0, 0, 0, 0, .. file[2..]];

    private static bool Same((byte Marker, byte[] Payload, byte[] Data) one, (byte Marker, byte[] Payload, byte[] Data) other) =>
        one.Marker == other.Marker && one.Payload.AsSpan().SequenceEqual(other.Payload) && one.Data.AsSpan().SequenceEqual(other.Data);

    /// <summary>The segments between <c>SOI</c> and <c>EOI</c>, and after the last, <c>SOS</c>, the scan's data.</summary>
    internal static List<(byte Marker, byte[] Payload, byte[] Data)> Segments(byte[] file)
    {
        Assert.Equal([0xFF, 0xD8], file[..2]);
        Assert.Equal([0xFF, 0xD9], file[^2..]);
        var segments = new List<(byte Marker, byte[] Payload, byte[] Data)>();
        var at = 2;
        while (segments.Count == 0 || segments[^1].Marker != 0xDA)
        {
            Assert.Equal(0xFF, file[at]);
            var (marker, end) = (file[at + 1], at + 2 + ((file[at + 2] << 8) | file[at + 3]));
            segments.Add((marker, file[(at + 4)..end], marker == 0xDA ? file[end..^2] : []));
            at = end;
        }

        return segments;
    }

    /// <summary>The tables of a <c>DHT</c>: class and number, and the symbols.</summary>
    private static List<(byte Number, byte[] Symbols)> HuffmanTables(byte[] payload)
    {
        var tables = new List<(byte Number, byte[] Symbols)>();
        for (var at = 0; at < payload.Length;)
        {
            var symbols = at + 17 + payload[(at + 1)..(at + 17)].Sum(count => count);
            tables.Add((payload[at], payload[(at + 17)..symbols]));
            at = symbols;
        }

        return tables;
    }
}
