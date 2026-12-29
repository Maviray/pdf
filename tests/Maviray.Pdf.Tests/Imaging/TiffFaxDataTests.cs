using System.Text;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The fax data of a TIFF's strips (P4 image formats spec, TF-04), against the pixels that the tests' own encoder was given, and
/// against libtiff's, which Pillow writes.
/// </summary>
public sealed class TiffFaxDataTests
{
    private const int White = 0;
    private const int Black = 1;
    private const int T4Options = 292;
    private const int T6Options = 293;

    public static TheoryData<string, bool> Kinds
    {
        get
        {
            var data = new TheoryData<string, bool>();
            foreach (var kind in TestFax.Kinds.Keys)
            {
                data.Add(kind, false);
                data.Add(kind, true);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EachFaxKindGivesItsPixels(string kind, bool turned)
    {
        var fax = TestFax.Kinds[kind] with { Turned = turned };
        foreach (var width in new[] { 1, 2, 7, 8, 9, 217, 1_728, 2_561, 5_200 })
        {
            const int Height = 23;
            var samples = Picture(width, Height);
            foreach (var photometric in new[] { White, Black })
            {
                TestTiffBuilder Page() => new TestTiffBuilder(turned).Page(width, Height, 1, photometric, samples);
                var expected = TiffImage.Read(Page().Build());
                foreach (var (name, page) in new[]
                {
                    ("one strip", Page()), ("strips", Page().Strips(7)),
                    ("tiles", Page().Tiles(16, 32)), ("a tile", Page().Tiles(5_216, 23)),
                })
                {
                    var image = TiffImage.Read(page.Fax(fax).Build());

                    var isEqual = expected.Decode().Colour.AsSpan().SequenceEqual(image.Decode().Colour);
                    Assert.True(isEqual, $"{width} wide, {photometric}, {name}");
                    Assert.Equal(expected.Layout, image.Layout);
                }
            }
        }
    }

    // Every pair of rows of eight pixels, so every way that a change can lie to the one above it.
    [Theory]
    [InlineData("group 3, two dimensions")]
    [InlineData("group 4")]
    public void EveryRowFollowsEveryOther(string kind)
    {
        var fax = TestFax.Kinds[kind];
        for (var above = 0; above < 256; above++)
        {
            // The rows between give each pair its row above.
            var rows = Enumerable.Range(0, 512).Select(y => y % 2 == 0 ? above : y / 2);
            int[] samples = [.. rows.SelectMany(row => Enumerable.Range(0, 8).Select(x => (row >> x) & 1))];

            var image = TiffImage.Read(new TestTiffBuilder().Page(8, 512, 1, Black, samples).Fax(fax).Build());

            Assert.Equal(samples, image.Decode().Colour.SelectMany(row => Enumerable.Range(0, 8).Select(x => (row >> (7 - x)) & 1)));
        }
    }

    [Theory]
    [InlineData(2, 0, 200)]
    [InlineData(3, 0, 200)]
    [InlineData(3, 1, 7)]
    [InlineData(3, 4, 7)]
    [InlineData(3, 5, 200)]
    [InlineData(4, 0, 200)]
    [InlineData(4, 0, 7)]
    public void EachFileMatchesPillow(int compression, int options, int rows)
    {
        const int Width = 1_728;
        const int Height = 60;
        byte[] samples = [.. Picture(Width, Height).Select(sample => (byte)(sample * 255))];
        var path = GeneratedFiles.SaveAs([], $"-{compression}-{options}-{rows}.tif");
        Pillow.WriteTiff(new RawImage("L", Width, Height, samples), path, compression, options, rows);

        var image = TiffImage.Read(File.ReadAllBytes(path));

        var (row, read) = (new ushort[Width], new List<byte>());
        for (var y = 0; y < Height; y++)
        {
            image.Samples().CopyRow(y, row, []);
            read.AddRange(row.Select(sample => (byte)sample));
        }

        Assert.Equal(samples, read);
    }

    [Theory]
    [InlineData("group 3")]
    [InlineData("group 3, fill")]
    [InlineData("group 3, two dimensions")]
    [InlineData("group 4")]
    public void AStatedEndLeavesTheRestWhite(string kind)
    {
        const int Width = 40;
        const int Height = 9;
        var fax = TestFax.Kinds[kind];
        var samples = Picture(Width, Height);
        for (var rows = 0; rows < Height; rows++)
        {
            var data = TestFaxEncoder.Encode([.. samples.Chunk(Width).Take(rows)], fax);
            var (left, _) = TiffImage.Read(new TestTiffBuilder().Page(Width, Height, 1, White).Fax(fax).Segments(data).Build()).Decode();

            int[] cut = [.. samples.Take(rows * Width), .. new int[(Height - rows) * Width]];
            Assert.Equal(TiffImage.Read(new TestTiffBuilder().Page(Width, Height, 1, White, cut).Build()).Decode().Colour, left);
        }
    }

    // Group 3 ends with six line ends in a row (T.4, 4.1.4 and 4.2.4), or with fewer that nothing follows. A row that follows
    // fewer shows that one is lost, so the rest of the page mustn't become white.
    [Theory]
    [InlineData("group 3")]
    [InlineData("group 3, fill")]
    [InlineData("group 3, two dimensions")]
    public void RowsAfterFewerThanSixLineEndsAreDamage(string kind)
    {
        const int Width = 40;
        const int Height = 9;
        var fax = TestFax.Kinds[kind] with { Ends = false };
        var lineEnd = TestFaxEncoder.LineEnd + (fax.TwoDimensional ? "1" : "");
        int[][] rows = [.. Picture(Width, Height).Chunk(Width)];
        TestTiffBuilder Page(byte[] data) => new TestTiffBuilder().Page(Width, Height, 1, White).Fax(fax).Segments(data);
        byte[] Colour(byte[] data) => TiffImage.Read(Page(data).Build()).Decode().Colour;
        for (var before = 0; before < Height; before++)
        {
            byte[] above = TestFaxEncoder.Encode(rows[..before], fax), below = TestFaxEncoder.Encode(rows[before..], fax);
            int[] cut = [.. rows[..before].SelectMany(row => row), .. new int[(Height - before) * Width]];
            var white = TiffImage.Read(new TestTiffBuilder().Page(Width, Height, 1, White, cut).Build()).Decode().Colour;

            // The row below has a line end of its own.
            for (var more = 1; more < 8; more++)
            {
                var ends = TestFaxEncoder.Bytes(string.Concat(Enumerable.Repeat(lineEnd, more)));
                if (more < 5)
                {
                    Assert.Equal($"its strip 1 has a wrong code in row {before + 1}", Damage(Page([.. above, .. ends, .. below])));
                }
                else
                {
                    Assert.Equal(white, Colour([.. above, .. ends, .. below]));
                }

                foreach (var fill in new[] { 0, 1, 5 })
                {
                    byte[] stopped = [.. above, .. ends, .. new byte[fill]];
                    if (more == 1)
                    {
                        Assert.Equal("its strip 1 ends before its last pixel", Damage(Page(stopped)));
                    }
                    else
                    {
                        Assert.Equal(white, Colour(stopped));
                    }
                }
            }
        }
    }

    // As one fax server writes a black row: its make-up code, and then the line end.
    [Fact]
    public void ARowMayLackItsLastCode()
    {
        const int Width = 1_728;
        var black = TestFaxEncoder.Run(false, 0) + TestFaxEncoder.Code(true, Width);
        var white = TestFaxEncoder.Run(false, Width);
        TestTiffBuilder Page(string bits) =>
            new TestTiffBuilder().Page(Width, 3, 1, White).Fax(TestFax.Kinds["group 3"]).Segments(TestFaxEncoder.Bytes(bits));

        var (colour, _) = TiffImage.Read(Page(white + TestFaxEncoder.LineEnd + black + TestFaxEncoder.LineEnd + white).Build()).Decode();

        byte[] whiteRow = [.. Enumerable.Repeat((byte)255, Width / 8)];
        Assert.Equal([.. whiteRow, .. new byte[Width / 8], .. whiteRow], colour);

        // A line end has eleven zeros at least.
        foreach (var next in new[] { white, "0000000001" + white, "00000000001" + white })
        {
            Assert.Equal("its strip 1 has a wrong code in row 2", Damage(Page(white + TestFaxEncoder.LineEnd + black + next + white)));
        }
    }

    // As a sender fills up the time that a machine takes to print a row.
    [Fact]
    public void AnyNumberOfZerosFillsARow()
    {
        const int Width = 16;
        for (var zeros = 0; zeros < 100; zeros++)
        {
            var rows = Enumerable.Repeat(TestFaxEncoder.Run(false, 5) + TestFaxEncoder.Run(true, 11) + new string('0', zeros), 3);
            var data = TestFaxEncoder.Bytes(string.Join(TestFaxEncoder.LineEnd, rows));

            var image = TiffImage.Read(new TestTiffBuilder().Page(Width, 3, 1, White).Fax(TestFax.Kinds["group 3"]).Segments(data).Build());

            Assert.Equal([0xF8, 0, 0xF8, 0, 0xF8, 0], image.Decode().Colour);
        }
    }

    // White, black twice with no white between, white, and then a row that is the same as it.
    [Fact]
    public void ARunOfNothingIsNoChange()
    {
        const string Across = "001";
        string Runs(int white, int black) => TestFaxEncoder.Run(false, white) + TestFaxEncoder.Run(true, black);
        var below = TestFaxEncoder.Mode(0);
        var data = TestFaxEncoder.Bytes(Across + Runs(2, 3) + Across + Runs(0, 1) + below + below + below + below);

        var image = TiffImage.Read(new TestTiffBuilder().Page(8, 2, 1, Black).Fax(TestFax.Kinds["group 4"]).Segments(data).Build());

        Assert.Equal([0b0011_1100, 0b0011_1100], image.Decode().Colour);
    }

    [Theory]
    [InlineData(2, 0, "000000001111")]
    [InlineData(3, 0, "000000001111")]
    [InlineData(3, 1, "0000001111")]
    [InlineData(4, 0, "0000001111")]
    public void TheUncompressedModeIsRefused(int compression, int options, string code)
    {
        var fax = new TestFax(compression, TwoDimensional: options == 1);
        var start = options == 1 ? TestFaxEncoder.LineEnd + "0" : "";
        TestTiffBuilder Page() => new TestTiffBuilder().Page(16, 2, 1, White, new int[32]).Fax(fax);

        var refusal = Assert.Throws<NotSupportedException>(() =>
            TiffImage.Read(Page().Data((_, _) => TestFaxEncoder.Bytes(start + code + "0101010101")).Build()));

        // The fields only allow it, and most files that do don't use it.
        var allowed = TiffImage.Read(Page().Field(compression == 4 ? T6Options : T4Options, 4, options | 2).Build());

        Assert.Equal("The TIFF has fax data in the uncompressed mode, which the library doesn't read.", refusal.Message);
        Assert.Equal([255, 255, 255, 255], allowed.Decode().Colour);
    }

    [Fact]
    public void EachDamageHasItsMessage()
    {
        const string End = TestFaxEncoder.LineEnd;
        string Runs(params int[] runs) => string.Concat(runs.Select((run, i) => TestFaxEncoder.Run(i % 2 == 1, run)));
        string Changes(params int[] places) => string.Concat(places.Select(TestFaxEncoder.Mode));
        foreach (var (name, compression, options, bits, row) in new[]
        {
            ("a run too long", 3, 0, Runs(16) + End + Runs(10, 7), 2),
            ("a run too long at the start", 2, 0, Runs(17) + "0000000", 1),
            ("make-up codes too long", 3, 0, Runs(64) + "0000000000", 1),
            ("a row too short at its line end", 3, 0, Runs(16) + End + Runs(10) + End + Runs(16), 2),
            ("no code", 2, 0, Runs(16).PadRight(8, '0') + "0000000000001000", 2),
            ("no mode", 4, 0, Changes(0) + "00000001000000000", 2),
            ("a row too short at the data's end", 4, 0, Changes(0) + End + "1111", 2),
            ("a change to the left of the row", 4, 0, "001" + Runs(0, 16) + Changes(-1) + "1111111111111", 2),
            ("a change to the left of the last", 4, 0,
                "001" + Runs(7, 2) + Changes(0) + "001" + Runs(4, 2) + Changes(-3) + "11111111111111", 2),
            ("a change past the end", 4, 0, Changes(1) + "1111111111111", 1),
            ("a long run in a horizontal mode", 4, 0, "001" + Runs(10, 7) + "1111111111", 1),
            ("no line end before the second row", 3, 1, End + "1" + Runs(16) + Runs(16) + Runs(16), 2),
        })
        {
            var page = new TestTiffBuilder().Page(16, 3, 1, White).Fax(new TestFax(compression, options == 1));

            Assert.True($"its strip 1 has a wrong code in row {row}" == Damage(page.Segments(TestFaxEncoder.Bytes(bits))), name);
        }

        // A row's number is the one in its strip.
        var broken = new TestTiffBuilder().Page(16, 6, 1, White, new int[96]).Fax(new TestFax(4)).Tiles(16, 2)
            .Data((i, data) => i == 1 ? TestFaxEncoder.Bytes("1" + "0000000100000000000") : data);

        Assert.Equal("its tile 2 has a wrong code in row 2", Damage(broken));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void DataThatEndsEarlyIsDamage(string kind, bool turned)
    {
        const int Width = 150;
        const int Height = 8;
        var fax = TestFax.Kinds[kind] with { Turned = turned, Ends = false };
        var samples = Picture(Width, Height);
        var data = TestFaxEncoder.Encode([.. samples.Chunk(Width)], fax);
        TestTiffBuilder Page(byte[] bytes) => new TestTiffBuilder().Page(Width, Height, 1, White).Fax(fax).Segments(bytes);

        for (var length = 1; length < data.Length; length++)
        {
            Assert.True("its strip 1 ends before its last pixel" == Damage(Page(data[..length])), $"{length} of {data.Length} bytes");
        }

        var whole = TiffImage.Read(Page(data).Build()).Decode().Colour;
        Assert.Equal(whole, TiffImage.Read(Page([.. data, 0x55, 0xAA, 0xFF]).Build()).Decode().Colour);
    }

    // What a PDF's viewers can be given, and where it ends.
    [Fact]
    public void TheRowsTellWhetherTheyArePlain()
    {
        const int Width = 64;
        const string End = TestFaxEncoder.LineEnd;
        const string Across = "001";
        string Runs(params int[] runs) => string.Concat(runs.Select((run, i) => TestFaxEncoder.Run(i % 2 == 1, run)));
        string Changes(params int[] places) => string.Concat(places.Select(TestFaxEncoder.Mode));
        var stripes = Across + Runs(2, 2) + Across + Runs(2, 58);
        foreach (var (name, compression, bits, isPlain, row) in new[]
        {
            ("whole", 4, Changes(0, 0), true, ""),
            ("a white run of 0 at the start", 3, Runs(0, 64) + End + Runs(0, 3, 61), true, "111"),
            ("a black run of 0 at the start", 3, Runs(64) + End + Runs(0, 0, 64), false, ""),
            ("a run of 0 inside", 3, Runs(64) + End + Runs(5, 0, 59), false, ""),
            ("a run of 0 at the end", 4, Changes(0) + Across + Runs(64, 0), true, ""),
            ("a run of 0 by the row above", 4, stripes + Across + Runs(2, 1) + Changes(-3, 0, 0, 0), false, "0011001"),
            ("passed to the end", 4, Across + Runs(4, 60) + "0001", false, ""),
            ("a stated end", 4, Changes(0) + End + End, false, ""),
            ("a missing code", 3, "11011" + End + Runs(64), false, ""),
        })
        {
            var file = new TestTiffBuilder().Page(Width, 2, 1, White).Fax(new TestFax(compression))
                .Segments([.. TestFaxEncoder.Bytes(bits), 0xFF, 0xFF, 0xFF, 0xFF]).Build();
            using var data = new TiffFaxData(TiffPage.Read(file, TiffPages.Read(file)[0]));
            var rows = new byte[2 * Width / 8];
            data.Start(file.AsMemory(8), 0);
            data.Read(rows);

            Assert.True(isPlain == data.IsPlain, name);
            Assert.True(Convert.ToInt32(row.PadRight(8, row.EndsWith('1') && compression == 4 ? '1' : '0'), 2) == rows[8], name);
            if (isPlain)
            {
                Assert.True((bits.Length + 7) / 8 == data.Used, name);
            }

            // Each strip is told apart from the one before it.
            data.Start(TestFaxEncoder.Bytes(compression == 4 ? "11" : Runs(64) + Runs(64)), 1);
            data.Read(rows);

            Assert.True(data.IsPlain, name);
            Assert.Equal(new byte[rows.Length], rows);
        }
    }

    // Rows of 0 and 1 that a fax's codes are made for: white, black, noise, and strokes that move from row to row.
    internal static int[] Picture(int width, int height)
    {
        var random = new Random(width);
        var samples = new List<int>();
        for (var y = 0; y < height; y++)
        {
            var row = new int[width];
            for (var x = 0; x < width; x++)
            {
                row[x] = (y % 12) switch
                {
                    0 or 6 => 0,
                    1 or 2 => 1,
                    3 => random.Next(2),
                    4 => random.Next(40) == 0 ? 1 : 0,
                    5 => x >= width - 3 ? 1 : 0,
                    _ => (x + (y * y)) % 61 < 9 || (x - (2 * y)) % 200 == 0 ? 1 : 0,
                };
            }

            samples.AddRange(row);
        }

        return [.. samples];
    }

    private static string Damage(TestTiffBuilder file)
    {
        const string Start = "The TIFF is damaged: ";
        var message = Assert.Throws<InvalidDataException>(() => TiffImage.Read(file.Build())).Message;
        Assert.StartsWith(Start, message, StringComparison.Ordinal);
        return message[Start.Length..^1];
    }
}
