using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The files of <see cref="TestJpegEncoder"/>, read by Pillow, which doesn't share a line with it or with the library's
/// decoder: the same coefficients read alike however they are split into scans (P4.6 plan, Task 1).
/// </summary>
public sealed class TestJpegEncoderTests
{
    private static readonly Lazy<byte[]> OneScan = new(() => Read(Encoder(), "one-scan"));

    [Theory]
    [InlineData("each alone")]
    [InlineData("two together")]
    public void PillowReadsSeparateScansAlike(string script)
    {
        var encoder = script == "each alone" ? Encoder().Scan([2]).Scan([0]).Scan([1]) : Encoder().Scan([1, 2]).Scan([0]);

        Assert.Equal(OneScan.Value, Read(encoder, $"scans-{script.Replace(' ', '-')}"));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(5, false)]
    [InlineData(3, true)]
    public void PillowReadsRestartIntervalsAlike(int interval, bool separate)
    {
        var encoder = Encoder().RestartInterval(interval);
        if (separate)
        {
            encoder.Scan([0]).Scan([1]).Scan([2]);
        }

        Assert.Equal(OneScan.Value, Read(encoder, $"interval-{interval}"));
    }

    [Fact]
    public void PillowReadsSixteenBitQuantizersAlike()
    {
        var encoder = Encoder().Frame(0xC1);
        for (var component = 0; component < 3; component++)
        {
            encoder.Quantizer(component, 3, sixteenBits: true);
        }

        Assert.Equal(OneScan.Value, Read(encoder, "sixteen-bits"));
    }

    [Fact]
    public void PillowReadsAChangedTableAlike() =>
        Assert.Equal(OneScan.Value, Read(Encoder().Scan([0]).ReversedAcTable().Scan([1, 2]), "changed-table"));

    [Fact]
    public void PillowReadsChangedIntervalsAlike() =>
        Assert.Equal(OneScan.Value, Read(Encoder().Scan([0]).NextInterval(4).Scan([1]).NextInterval(0).Scan([2]), "changed-intervals"));

    [Fact]
    public void PillowReadsEachHuffmanTableAlike()
    {
        var encoder = Encoder().Frame(0xC1).HuffmanTables(0, 3, 2).HuffmanTables(1, 2, 3).HuffmanTables(2, 1, 0);

        Assert.Equal(OneScan.Value, Read(encoder, "huffman-tables"));
    }

    [Theory]
    [InlineData("bands")]
    [InlineData("three refinements")]
    [InlineData("three refinements, interval 4")]
    [InlineData("bands split in a refinement")]
    [InlineData("dc from 13")]
    public void PillowReadsProgressiveScansAlike(string script)
    {
        var encoder = Encoder().Frame(0xC2);
        switch (script)
        {
            case "bands":
                Dc(encoder, 0);
                Ac(encoder, (1, 5, 0, 0), (6, 63, 0, 0));
                break;
            case "bands split in a refinement":
                Dc(encoder, 1);
                Ac(encoder, (1, 63, 0, 1), (1, 9, 1, 0), (10, 63, 1, 0));
                break;
            case "dc from 13":
                Dc(encoder, 13);
                Ac(encoder, (1, 63, 0, 0));
                break;
            default:
                encoder.RestartInterval(script.EndsWith('4') ? 4 : 0);
                Dc(encoder, 3);
                Ac(encoder, (1, 63, 0, 3), (1, 63, 3, 2), (1, 63, 2, 1), (1, 63, 1, 0));
                break;
        }

        Assert.Equal(OneScan.Value, Read(encoder, $"progressive-{script.Replace(", ", "-", StringComparison.Ordinal).Replace(' ', '-')}"));
    }

    [Fact]
    public void ACoefficientIsPlacedWhereItSays()
    {
        var image = new TestJpegEncoder(16, 8, (1, 1, 1)).Empty().Coefficient(0, 1, 0, 40);

        var row = Enumerable.Repeat((byte)128, 8).Concat(Enumerable.Repeat((byte)143, 8));
        Assert.Equal(Enumerable.Repeat(row, 8).SelectMany(samples => samples), Read(image, "placed"));
    }

    private static TestJpegEncoder Encoder() => new(45, 37, (1, 2, 2), (2, 1, 1), (3, 1, 1));

    private static void Dc(TestJpegEncoder encoder, int low)
    {
        encoder.Scan([0, 1, 2], 0, 0, 0, low);
        for (; low > 0; low--)
        {
            encoder.Scan([0, 1, 2], 0, 0, low, low - 1);
        }
    }

    private static void Ac(TestJpegEncoder encoder, params (int First, int Last, int High, int Low)[] scans)
    {
        for (var component = 0; component < 3; component++)
        {
            foreach (var (first, last, high, low) in scans)
            {
                encoder.Scan([component], first, last, high, low);
            }
        }
    }

    private static byte[] Read(TestJpegEncoder encoder, string name) =>
        Pillow.ReadRaw(GeneratedFiles.SaveAs(encoder.Build(), ".jpg", name: name)).Samples;
}
