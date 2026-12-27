using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Progressive JPEGs (spec JD-01; T.81, Annex G). However its scans send them, a file's coefficients are those of the
/// sequential file, and so are its samples. A script of scans is written as <see cref="Scans"/> reads it.
/// </summary>
public sealed class ProgressiveJpegTests
{
    private const string BrokenRules = "breaks the rules of progressive scans";

    public static TheoryData<string, string> Bands => new()
    {
        { "grey", "0:0-0/00 0:1-5/00 0:6-63/00" },
        { "4:2:0", "012:0-0/00 2:1-63/00 0:6-63/00 1:1-63/00 0:1-5/00" },
        { "4:2:0", "1:0-0/00 1:1-63/00 20:0-0/00 0:1-63/00 2:1-63/00" },
        { "cmyk", "0123:0-0/00 0:1-5/00 1:1-5/00 2:1-5/00 3:1-5/00 0:6-63/00 1:6-63/00 2:6-63/00 3:6-63/00" },
        { "grey", "0:0-0/00 " + string.Join(' ', Enumerable.Range(1, 63).Select(k => $"0:{k}-{k}/00")) },
    };

    [Theory]
    [MemberData(nameof(Bands))]
    public void SpectralBandsGiveTheSameSamples(string kind, string scans) => AssertAsSequential(kind, scans, interval: 0);

    [Theory]
    [InlineData("grey", 1, 0)]
    [InlineData("grey", 3, 0)]
    [InlineData("grey", 13, 0)]
    [InlineData("grey", 3, 1)]
    [InlineData("grey", 3, 4)]
    [InlineData("4:2:0", 1, 0)]
    [InlineData("4:2:0", 3, 4)]
    [InlineData("4:2:0", 13, 1)]
    [InlineData("cmyk", 3, 0)]
    public void RefinementsGiveTheSameSamples(string kind, int refinements, int interval)
    {
        var all = kind switch { "grey" => "0", "4:2:0" => "012", _ => "0123" };
        var scans = new List<string> { $"{all}:0-0/0{refinements:X}" };
        scans.AddRange(all.Select(component => $"{component}:1-63/0{refinements:X}"));
        for (var low = refinements - 1; low >= 0; low--)
        {
            scans.Add($"{all}:0-0/{low + 1:X}{low:X}");
            scans.AddRange(all.Select(component => $"{component}:1-63/{low + 1:X}{low:X}"));
        }

        AssertAsSequential(kind, string.Join(' ', scans), interval);
    }

    // Each coefficient's bits follow one another, whatever band it is in.
    [Theory]
    [InlineData("0:0-0/02 0:1-63/01 0:1-9/10 0:0-0/21 0:10-63/10 0:0-0/10")]
    [InlineData("0:0-0/00 0:1-9/02 0:10-63/02 0:1-63/21 0:1-40/10 0:41-63/10")]
    public void BandsMaySplitDifferentlyInARefinement(string scans) => AssertAsSequential("grey", scans, interval: 0);

    // The first and last values that ruling 6 of P4.6's plan accepts, all from the highest bit there is. A DC value may
    // differ from the one before by 2,047 at the most, so there are steps between them.
    [Fact]
    public void TheLargestValuesDecode()
    {
        static TestJpegEncoder Encoder() => new TestJpegEncoder(32, 8, (1, 1, 1)).Quantizer(0, 1).Empty()
            .Coefficient(0, 0, 0, 2_047).Coefficient(0, 0, 1, 1_023).Coefficient(0, 0, 63, -1_023)
            .Coefficient(0, 2, 0, -1)
            .Coefficient(0, 3, 0, -2_048).Coefficient(0, 3, 20, -1_023).Coefficient(0, 3, 40, 512);
        var scans = "0:0-0/0D 0:1-63/0D " + string.Join(' ', Enumerable.Range(0, 13).Reverse().Select(low => $"0:0-0/{low + 1:X}{low:X} 0:1-63/{low + 1:X}{low:X}"));

        Assert.Equal(Sequential(Encoder()), Samples(Scans(Encoder().Frame(0xC2), scans).Build()));
    }

    // 37,500 blocks whose AC coefficients are 0 but the last one's: a run of 32,767 blocks, the longest, and another.
    [Fact]
    public void LongEndOfBandRunsGiveTheSameSamples()
    {
        static TestJpegEncoder Encoder() => new TestJpegEncoder(2_000, 1_200, (1, 1, 1)).Empty().Coefficient(0, 37_499, 5, 7);

        Assert.Equal(Sequential(Encoder()), Samples(Scans(Encoder().Frame(0xC2), "0:0-0/00 0:1-63/01 0:1-63/10").Build()));
    }

    // A component keeps the quantizers of its first scan (P4.6 plan, ruling 9).
    [Fact]
    public void ALaterQuantizerTableChangesNothing()
    {
        var file = Scans(Encoder("grey").Frame(0xC2), "0:0-0/00").Segment(0xDB, [0x00, .. Enumerable.Repeat((byte)50, 64)]);

        Assert.Equal(Sequential(Encoder("grey")), Samples(Scans(file, "0:1-63/00").Build()));
    }

    // Three blocks: a value of 1 in the first and the last, and a run in between that says 3 blocks or more. The next
    // interval, or the end of the scan, ends it (P4.6 plan, ruling 8).
    [Theory]
    [InlineData(0, "00000001 1 00010000 1")]
    [InlineData(2, "00000001 1 00010000 1 11111 | 00000001 1 00000000")]
    public void ARunLongerThanItsIntervalEndsWithIt(int interval, string data)
    {
        var expected = new TestJpegEncoder(24, 8, (1, 1, 1)).Empty().Coefficient(0, 0, 1, 1);
        if (interval > 0)
        {
            expected.Coefficient(0, 2, 1, 1);
        }

        var file = Scans(new TestJpegEncoder(24, 8, (1, 1, 1)).Empty().Frame(0xC2).RestartInterval(interval), "0:0-0/00 0:1-63/00").Build();
        var intervals = data.Split('|');
        file = JpegDamageTests.WithScanData(file, intervals[0]);
        if (intervals.Length > 1)
        {
            file = [.. file[..^2], 0xFF, 0xD0, .. JpegDamageTests.Packed(intervals[1]), 0xFF, 0xD9];
        }

        Assert.Equal(Sequential(expected), Samples(file));
    }

    [Theory]
    [InlineData("0:1-63/00", 1)] // AC before DC
    [InlineData("0:0-0/00 1:1-63/00", 2)] // another component's DC
    [InlineData("012:0-0/00 01:1-63/00", 2)] // an AC scan of two components
    [InlineData("0:0-5/00", 1)] // DC and AC together
    [InlineData("012:0-0/00 0:6-5/00", 2)]
    [InlineData("012:0-0/00 0:1-64/00", 2)]
    [InlineData("012:0-0/02 0:0-0/10", 2)] // the bit before wasn't sent
    [InlineData("012:0-0/02 0:0-0/20", 2)] // two bits at once
    [InlineData("012:0-0/01 0:0-0/11", 2)]
    [InlineData("012:0-0/00 0:0-0/00", 2)] // sent twice
    [InlineData("012:0-0/00 0:1-9/00 0:9-63/00", 3)]
    [InlineData("012:0-0/0E", 1)]
    [InlineData("012:0-0/00 0:1-63/0E", 2)]
    [InlineData("012:0-0/10", 1)] // a refinement of what was never sent
    [InlineData("012:0-0/00 0:1-5/01 0:1-6/10", 3)]
    public void EachBrokenScriptHasItsReason(string scans, int scan) =>
        Assert.Equal($"scan {scan} {BrokenRules}", Problem(Headers(Encoder("4:2:0").Frame(0xC2), scans)));

    [Theory]
    [InlineData("01:0-0/00 0:1-63/00 1:1-63/00", "its scans never send component 3")]
    [InlineData("012:0-0/00 0:1-63/00 2:1-63/00 1:1-62/00", "its scans never send all of component 2's coefficient 63")]
    [InlineData("012:0-0/00 0:1-4/00 0:5-5/01 0:6-63/00", "its scans never send all of component 1's coefficient 5")]
    [InlineData("012:0-0/01 0:1-63/00", "its scans never send all of component 1's coefficient 0")]
    public void WhatIsNeverSentIsNamed(string scans, string reason) =>
        Assert.Equal(reason, Problem(Scans(Encoder("4:2:0").Frame(0xC2), scans).Build()));

    // Of one block, whose last scan's data the row gives.
    [Theory]
    [InlineData("0:0-0/00 0:1-63/01 0:1-63/10", "00000010 11", "scan 3 has a wrong Huffman code in MCU 1")] // a new one of 2 bits
    [InlineData("0:0-0/00 0:1-63/01 0:1-63/10", "11110000 11110000 11110000 11110001 1", "scan 3 has a coefficient out of range in MCU 1")]
    [InlineData("0:0-0/00 0:1-63/01 0:1-63/10", "11110000 11110000 11110000 11110000", "scan 3 has a coefficient out of range in MCU 1")]
    [InlineData("0:0-0/00 0:1-63/01 0:1-63/10", "00000001", "the data of scan 3 ends in MCU 1 of 1")]
    [InlineData("0:0-0/00 0:1-63/0B 0:1-63/BA", "00000001 1", "scan 3 has a coefficient out of range in MCU 1")] // 1,024
    [InlineData("0:0-0/00 0:1-63/09", "00000010 10", "scan 2 has a coefficient out of range in MCU 1")] // 1,024
    [InlineData("0:0-0/00 0:1-63/00", "00001011 11111111111", "scan 2 has a coefficient out of range in MCU 1")]
    [InlineData("0:0-0/00 0:1-5/00", "01010001 1", "scan 2 has a coefficient out of range in MCU 1")]
    [InlineData("0:0-0/00 0:1-17/00", "11110000 00010001 1", "scan 2 has a coefficient out of range in MCU 1")]
    [InlineData("0:0-0/00 0:1-15/00", "11110000 00000000", "scan 2 has a coefficient out of range in MCU 1")]
    [InlineData("0:0-0/01", "1011 10000000000", "scan 1 has a coefficient out of range in MCU 1")] // 1,024, of 1,023 at the most
    public void DamageInAProgressiveScanHasItsReason(string scans, string data, string reason)
    {
        var file = Scans(new TestJpegEncoder(8, 8, (1, 1, 1)).Empty().Frame(0xC2), scans).Build();

        Assert.Equal(reason, Problem(JpegDamageTests.WithScanData(file, data)));
    }

    // The run of three blocks starts at the first, and the data's last 7 bits are for the third's 8 coefficients.
    [Fact]
    public void DataThatEndsInARunNamesItsBlock()
    {
        var encoder = new TestJpegEncoder(24, 8, (1, 1, 1)).Empty().Frame(0xC2);
        for (var k = 1; k <= 8; k++)
        {
            encoder.Coefficient(0, 2, k, 2);
        }

        var file = Scans(encoder, "0:0-0/00 0:1-63/01 0:1-63/10").Build();

        Assert.Equal("the data of scan 3 ends in MCU 3 of 3", Problem(JpegDamageTests.WithScanData(file, "00010000 1")));
    }

    // -1 sent from Al 12 stands for -4,096 to -1, and the next bit says which half: 0 is below what a DC value may be.
    [Theory]
    [InlineData("0", "scan 2 has a coefficient out of range in MCU 1")]
    [InlineData("1", "its scans never send all of component 1's coefficient 0")]
    public void ARefinedDcValueStaysInRange(string bit, string reason)
    {
        var encoder = Scans(new TestJpegEncoder(8, 8, (1, 1, 1)).Empty().Coefficient(0, 0, 0, -1).Frame(0xC2), "0:0-0/0C 0:0-0/CB");

        Assert.Equal(reason, Problem(JpegDamageTests.WithScanData(encoder.Build(), bit)));
    }

    // DS-06: 200 bytes for each block, its samples, its coefficients and the mask of those that aren't 0.
    [Theory]
    [InlineData(5_352, "it would take 268,536,600 bytes to decode and scale, more than the 268,435,456 the library allows")]
    [InlineData(5_344, "its data is too short for its 1,340,676 blocks")]
    public void TheLimitCountsTheCoefficients(int width, string reason) =>
        Assert.Equal(reason, Problem(new TestJpegBuilder().Tables().Frame(width, 5_352, marker: 0xC2).Scan(1, 2, 3).End().Build()));

    private static void AssertAsSequential(string kind, string scans, int interval) =>
        Assert.Equal(Sequential(Encoder(kind)), Samples(Scans(Encoder(kind).Frame(0xC2).RestartInterval(interval), scans).Build()));

    private static TestJpegEncoder Encoder(string kind) => kind switch
    {
        "grey" => new TestJpegEncoder(45, 37, (1, 1, 1)),
        "4:2:0" => new TestJpegEncoder(45, 37, (1, 2, 2), (2, 1, 1), (3, 1, 1)),
        _ => new TestJpegEncoder(45, 37, (1, 1, 1), (2, 1, 1), (3, 1, 1), (4, 1, 1)),
    };

    /// <summary>
    /// Adds the scans of a script, apart by spaces. Each is the components' places, the band, and the successive
    /// approximation's high and low as SOS packs them: "012:0-0/01" sends the DC values of three components but for their
    /// last bit.
    /// </summary>
    internal static TestJpegEncoder Scans(TestJpegEncoder encoder, string script)
    {
        foreach (var (components, first, last, approximation) in Parsed(script))
        {
            encoder.Scan(components, first, last, approximation >> 4, approximation & 15);
        }

        return encoder;
    }

    // The same, but the last scan is only its header, which must be refused before any data is read.
    private static byte[] Headers(TestJpegEncoder encoder, string script)
    {
        var last = script.LastIndexOf(' ') + 1;
        Scans(encoder, script[..last]);
        var (components, first, end, approximation) = Parsed(script[last..]).Single();
        return encoder
            .Segment(0xDA, [(byte)components.Length, .. components.SelectMany(i => new byte[] { (byte)(i + 1), 0 }), (byte)first, (byte)end, (byte)approximation])
            .Scan([0], 1, 63)
            .Build();
    }

    private static IEnumerable<(int[] Components, int First, int Last, int Approximation)> Parsed(string script) =>
        from scan in script.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        let parts = scan.Split(':', '-', '/')
        select (parts[0].Select(place => place - '0').ToArray(), int.Parse(parts[1], null), int.Parse(parts[2], null), Convert.ToInt32(parts[3], 16));

    private static byte[] Sequential(TestJpegEncoder encoder) => Samples(encoder.Build());

    private static byte[] Samples(byte[] file) => JpegDecoderTests.Rows(JpegDecoderTests.Decoded(file));

    private static string? Problem(byte[] file)
    {
        Assert.Null(JpegDecoder.Decode(JpegImage.Read(file), out var problem));
        return problem;
    }
}
