using System.Security.Cryptography;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

public sealed class JpegImageTests
{
    private const string Damaged = "The JPEG is damaged: ";

    private static TestJpegBuilder Image(int components = 3, byte marker = 0xC0) =>
        new TestJpegBuilder().Tables().Frame(48, 32, components, marker);

    [Theory]
    [InlineData(0xC0, 1)]
    [InlineData(0xC0, 3)]
    [InlineData(0xC0, 4)]
    [InlineData(0xC1, 3)]
    [InlineData(0xC2, 1)]
    [InlineData(0xC2, 4)]
    public void ItReadsTheFrame(byte marker, int components)
    {
        var image = JpegImage.Read(Image(components, marker).Scan(1, 2, 3).End().Build());

        Assert.Equal(48, image.PixelWidth);
        Assert.Equal(32, image.PixelHeight);
        Assert.Equal(components, image.Components);
        Assert.Equal(components == 4, image.IsCmyk);
        Assert.Equal(1, image.Orientation);
        Assert.Equal(96, image.HorizontalResolution);
        Assert.Equal(96, image.VerticalResolution);
    }

    public static TheoryData<string, string> Refusals()
    {
        var data = new TheoryData<string, string> { { "C3", "The JPEG is lossless (SOF3), which PDF can't hold." } };
        foreach (var n in new[] { 5, 6, 7 })
        {
            data.Add($"C{n:X}", $"The JPEG is hierarchical (SOF{n}), which PDF can't hold.");
        }

        foreach (var n in new[] { 9, 10, 11, 13, 14, 15 })
        {
            data.Add($"C{n:X}", $"The JPEG is arithmetic-coded (SOF{n}), which PDF can't hold.");
        }

        data.Add("precision 12", "The JPEG has 12 bits per sample, and PDF holds 8.");
        data.Add("2 components", "The JPEG has 2 components, and PDF holds 1, 3 or 4.");
        data.Add("5 components", "The JPEG has 5 components, and PDF holds 1, 3 or 4.");
        data.Add("height 0", "The JPEG gives its height in a DNL marker, which the library doesn't read.");
        return data;
    }

    [Theory]
    [MemberData(nameof(Refusals))]
    public void ItRefusesWhatPdfCantHold(string kind, string message)
    {
        var builder = new TestJpegBuilder().Tables();
        _ = kind switch
        {
            "precision 12" => builder.Frame(48, 32, precision: 12),
            "2 components" => builder.Frame(48, 32, 2),
            "5 components" => builder.Frame(48, 32, 5),
            "height 0" => builder.Frame(48, 0),
            _ => builder.Frame(48, 32, marker: Convert.ToByte(kind, 16)),
        };

        var file = builder.Scan(1, 2, 3).End().Build();

        Assert.Equal(message, Assert.Throws<NotSupportedException>(() => JpegImage.Read(file)).Message);
    }

    public static TheoryData<string> Damages => new()
    {
        "segment past the end",
        "segment length 1",
        "frame length",
        "short frame",
        "second frame",
        "scan before frame",
        "no scan",
        "no end marker",
        "nothing but stray bytes",
        "width 0",
        "restart outside a scan",
        "second start",
    };

    [Theory]
    [MemberData(nameof(Damages))]
    public void ItRefusesADamagedFile(string damage)
    {
        var builder = new TestJpegBuilder().Tables();
        string expected;
        switch (damage)
        {
            case "segment past the end":
                expected = $"its segment at byte {builder.Length} runs past the end of the file.";
                builder.Raw(0xFF, 0xDB, 0x00, 0x40, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
                break;
            case "segment length 1":
                expected = $"its segment at byte {builder.Length} has a length of 1, less than 2.";
                builder.Raw(0xFF, 0xDB, 0x00, 0x01).Frame(48, 32).Scan(1).End();
                break;
            case "frame length":
                expected = $"its frame header at byte {builder.Length} doesn't match its length.";
                builder.Segment(0xC0, [8, 0, 32, 0, 48, 3, 1, 0x11, 0]).Scan(1).End();
                break;
            case "short frame":
                expected = $"its frame header at byte {builder.Length} doesn't match its length.";
                builder.Segment(0xC0, [8, 0, 32]).Scan(1).End();
                break;
            case "second frame":
                builder.Frame(48, 32);
                expected = $"it has a second frame header, at byte {builder.Length}.";
                builder.Frame(48, 32).Scan(1).End();
                break;
            case "scan before frame":
                expected = $"its scan at byte {builder.Length} comes before a frame header.";
                builder.Scan(1).Frame(48, 32).End();
                break;
            case "no scan":
                expected = "it has no scan.";
                builder.Frame(48, 32).End();
                break;
            case "no end marker":
                expected = "it ends before its end marker.";
                builder.Frame(48, 32).Scan(1, 2, 3);
                break;
            case "nothing but stray bytes":
                expected = "it ends before its end marker.";
                builder.Frame(48, 32).Raw(1, 2, 0xFF, 0x00, 3);
                break;
            case "width 0":
                expected = "its frame has a width of 0.";
                builder.Frame(0, 32).Scan(1).End();
                break;
            case "restart outside a scan":
                builder.Frame(48, 32);
                expected = $"it has a restart marker outside a scan, at byte {builder.Length}.";
                builder.Raw(0xFF, 0xD3).Scan(1).End();
                break;
            case "second start":
                builder.Frame(48, 32);
                expected = $"it has a second start marker, at byte {builder.Length}.";
                builder.Raw(0xFF, 0xD8).Scan(1).End();
                break;
            default:
                builder.Frame(48, 32);
                expected = $"it has a second start marker, at byte {builder.Length}.";
                builder.Raw(0xFF, 0xD8).Scan(1).End();
                break;
        }

        var file = builder.Build();

        Assert.Equal(Damaged + expected, Assert.Throws<InvalidDataException>(() => JpegImage.Read(file)).Message);
    }

    [Fact]
    public void ItKeepsTheImageAndDropsTheMetadata()
    {
        byte[] firstScan = [0x12, 0xFF, 0x00, 0x34, 0xFF, 0xD3, 0x56];
        var file = new TestJpegBuilder()
            .Jfif(thumbnail: (2, 1))
            .Jfxx()
            .Exif(6)
            .App(2, [.. "ICC_PROFILE\0"u8, 1, 1, 0, 0])
            .Adobe()
            .Comment("hello")
            .Tables()
            .Frame(48, 32, marker: 0xC2)
            .Scan(firstScan)
            .Raw(0xFF, 0xFF)
            .Comment("between")
            .App(1, [.. "http://ns.adobe.com/xap/1.0/\0"u8, 0x3C])
            .App(13, 1, 2, 3)
            .Scan(0x78, 0x9A)
            .End()
            .Raw([.. Enumerable.Repeat((byte)0x55, 1000)])
            .Build();

        var expected = new TestJpegBuilder()
            .Jfif()
            .Adobe()
            .Tables()
            .Frame(48, 32, marker: 0xC2)
            .Scan(firstScan)
            .Scan(0x78, 0x9A)
            .End()
            .Build();

        var image = JpegImage.Read(file);

        Assert.Equal(expected, image.Data.ToArray());
        Assert.Equal(6, image.Orientation);
    }

    // Stray bytes between segments, and a stuffed FF 00 outside a scan, are skipped and left out of the data, as libjpeg
    // and browsers skip them (P2.11 review).
    [Fact]
    public void StrayBytesBetweenSegmentsAreSkipped()
    {
        var file = new TestJpegBuilder()
            .Jfif()
            .Raw(0x00, 0x00)
            .Exif(6)
            .Raw(0x12, 0x34)
            .Tables()
            .Raw(0xFF, 0x00, 0x56, 0xFF, 0xFF, 0x00)
            .Frame(48, 32)
            .Scan(1, 2)
            .End()
            .Build();

        var image = JpegImage.Read(file);

        Assert.Equal(new TestJpegBuilder().Jfif().Tables().Frame(48, 32).Scan(1, 2).End().Build(), image.Data.ToArray());
        Assert.Equal(6, image.Orientation);
    }

    [Fact]
    public void FillBytesBeforeARestartMarkerInAScanAreDropped()
    {
        var file = Image().Scan(0x11, 0xFF, 0xFF, 0xD0, 0x22, 0xFF, 0xFF, 0xFF).End().Build();

        var image = JpegImage.Read(file);

        Assert.Equal(Image().Scan(0x11, 0xFF, 0xD0, 0x22).End().Build(), image.Data.ToArray());
    }

    [Fact]
    public void ATemporaryMarkerAndUnknownSegmentsAreKept()
    {
        var file = Image().Raw(0xFF, 0x01).Segment(0xF0, [9, 9]).Scan(1).End().Build();

        Assert.Equal(file, JpegImage.Read(file).Data.ToArray());
    }

    [Fact]
    public void AShortJfifAndAnAdobeMarkerOfAnotherMakerAreDropped()
    {
        var file = new TestJpegBuilder()
            .Segment(0xE0, [.. "JFIF\0"u8, 1, 2, 1, 0, 144])
            .Segment(0xEE, [.. "Other"u8, 0, 100, 0, 0, 0, 0, 1])
            .Tables().Frame(48, 32).Scan(1).End().Build();

        var image = JpegImage.Read(file);

        Assert.Equal(Image().Scan(1).End().Build(), image.Data.ToArray());
        Assert.Equal(96, image.HorizontalResolution);
    }

    [Theory]
    [InlineData("R G B", true)]
    [InlineData("R G B with JFIF", false)]
    [InlineData("R G B with Adobe", false)]
    [InlineData("1 2 3", false)]
    public void ItKnowsRgbByItsComponentIds(string kind, bool holdsRgb)
    {
        var builder = new TestJpegBuilder();
        if (kind.EndsWith("JFIF", StringComparison.Ordinal))
        {
            builder.Jfif();
        }

        if (kind.EndsWith("Adobe", StringComparison.Ordinal))
        {
            builder.Adobe(0);
        }

        byte[] ids = kind.StartsWith('R') ? [(byte)'R', (byte)'G', (byte)'B'] : [1, 2, 3];
        var file = builder.Tables().Frame(48, 32, ids: ids).Scan(1).End().Build();

        Assert.Equal(holdsRgb, JpegImage.Read(file).HoldsRgb);
    }

    // A strip of a TIFF: the page's fields say what it holds, and the PDF gets none of its markers (P4.14 plan, ruling 7).
    [Fact]
    public void WithoutMetadataNoMarkerSaysAnything()
    {
        byte[] ids = [(byte)'R', (byte)'G', (byte)'B'];
        var file = new TestJpegBuilder().Jfif().Exif(6).Adobe().App(2, [.. "ICC_PROFILE\0"u8, 1, 1, 0, 0]).App(13, 1, 2, 3).Comment("hello")
            .Tables().Frame(48, 32, ids: ids).Scan(1, 2).End().Build();
        var expected = new TestJpegBuilder().Tables().Frame(48, 32, ids: ids).Scan(1, 2).End().Build();

        var image = JpegImage.WithoutMetadata(file);

        Assert.Equal(expected, image.Data.ToArray());
        Assert.Equal((true, JpegColours.AsStored, 1, 96.0), (image.HoldsRgb, image.Colours, image.Orientation, image.HorizontalResolution));
        Assert.Equal((null, null), (image.Profile, image.IgnoredProfileReason));
        Assert.Equal((false, 6), (JpegImage.Read(file).HoldsRgb, JpegImage.Read(file).Orientation));
    }

    // P4.6 plan, ruling 2. An Adobe marker's transform decides, whatever the ids; without one, 3 components are YCbCr
    // unless they are named R, G and B and there is no JFIF marker.
    [Theory]
    [InlineData("1", false, -1, nameof(JpegColours.AsStored))]
    [InlineData("1", false, 1, nameof(JpegColours.AsStored))]
    [InlineData("1 2 3", false, -1, nameof(JpegColours.YCbCr))]
    [InlineData("1 2 3", true, -1, nameof(JpegColours.YCbCr))]
    [InlineData("0 1 2", false, -1, nameof(JpegColours.YCbCr))]
    [InlineData("R G B", false, -1, nameof(JpegColours.AsStored))]
    [InlineData("R G B", true, -1, nameof(JpegColours.YCbCr))]
    [InlineData("R G B", false, 1, nameof(JpegColours.YCbCr))]
    [InlineData("1 2 3", false, 0, nameof(JpegColours.AsStored))]
    [InlineData("1 2 3", true, 0, nameof(JpegColours.AsStored))]
    [InlineData("1 2 3", false, 1, nameof(JpegColours.YCbCr))]
    [InlineData("1 2 3", false, 2, nameof(JpegColours.YCbCr))]
    [InlineData("1 2 3 4", false, -1, nameof(JpegColours.AsStored))]
    [InlineData("1 2 3 4", false, 0, nameof(JpegColours.AsStored))]
    [InlineData("1 2 3 4", false, 2, nameof(JpegColours.Ycck))]
    [InlineData("1 2 3 4", false, 1, nameof(JpegColours.Ycck))]
    public void TheColoursFollowTheMarkers(string ids, bool jfif, int adobe, string colours)
    {
        var builder = new TestJpegBuilder();
        if (jfif)
        {
            builder.Jfif();
        }

        if (adobe >= 0)
        {
            builder.Adobe((byte)adobe);
        }

        byte[] components = [.. ids.Split(' ').Select(id => char.IsDigit(id[0]) ? (byte)(id[0] - '0') : (byte)id[0])];
        var file = builder.Tables().Frame(48, 32, components.Length, ids: components).Scan(1).End().Build();

        Assert.Equal(colours, JpegImage.Read(file).Colours.ToString());
    }

    [Theory]
    [InlineData("JFIF in dpi", 72, 144)]
    [InlineData("JFIF in dots per cm", 254, 254)]
    [InlineData("JFIF without units, Exif in inches", 300, 300)]
    [InlineData("Exif in cm", 254, 254)]
    [InlineData("JFIF of 0 dpi", 96, 96)]
    [InlineData("nothing", 96, 96)]
    public void ItReadsTheResolution(string kind, double horizontal, double vertical)
    {
        var builder = new TestJpegBuilder();
        _ = kind switch
        {
            "JFIF in dpi" => builder.Jfif(1, 72, 144),
            "JFIF in dots per cm" => builder.Jfif(2, 100, 100),
            "JFIF without units, Exif in inches" => builder.Jfif(0, 1, 1).Exif(null, (300, 1), (300, 1), 2),
            "Exif in cm" => builder.Exif(null, (100, 1), (100, 1), 3),
            "JFIF of 0 dpi" => builder.Jfif(1, 0, 0),
            _ => builder,
        };

        var image = JpegImage.Read(builder.Tables().Frame(48, 32).Scan(1).End().Build());

        Assert.Equal(horizontal, image.HorizontalResolution, 9);
        Assert.Equal(vertical, image.VerticalResolution, 9);
    }

    [Fact]
    public void ADamagedExifBlockIsIgnored()
    {
        var exif = TestJpegBuilder.ExifPayload(6);
        exif[6 + 8] = 0xFF;
        exif[6 + 9] = 0xFF;
        var file = new TestJpegBuilder().Segment(0xE1, exif).Tables().Frame(48, 32).Scan(1).End().Build();

        var image = JpegImage.Read(file);

        Assert.Equal(1, image.Orientation);
        Assert.Equal(Image().Scan(1).End().Build(), image.Data.ToArray());
    }

    [Fact]
    public void TheDigestIsTheFilesSha256()
    {
        var file = Image().Scan(1).End().Build();
        byte[] trailed = [.. file, 0x00];

        var first = JpegImage.Read(file);
        var second = JpegImage.Read(file);

        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(file)), first.Digest);
        Assert.Equal(first.Digest, second.Digest);
        Assert.NotEqual(first.Digest, JpegImage.Read(trailed).Digest);
    }

    [Fact]
    public void TheDataIsACopy()
    {
        var file = Image().Scan(1, 2, 3).End().Build();
        var image = JpegImage.Read(file);

        Array.Clear(file);

        Assert.Equal(Image().Scan(1, 2, 3).End().Build(), image.Data.ToArray());
    }
}
