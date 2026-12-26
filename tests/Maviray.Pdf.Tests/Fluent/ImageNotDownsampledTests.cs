using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Writer;

namespace Maviray.Pdf.Tests.Fluent;

/// <summary>
/// An image that should be scaled down and can't be (P4 image downsampling spec, DS-07): it is written as it is, and
/// reported once for each file, with its first draw's place.
/// </summary>
public sealed class ImageNotDownsampledTests
{
    // It is read, but its one scan ends in its first block.
    private static readonly byte[] Damaged = JpegDamageTests.WithScanData(new TestJpegEncoder(80, 80, (1, 1, 1)).Build(), "1111");

    [Fact]
    public void TheKindIsFive() => Assert.Equal(5, (int)DiagnosticKind.ImageNotDownsampled);

    // After the last page: an ignored colour profile is reported while page 3 is drawn.
    [Fact]
    public void ItNamesTheFirstDraw()
    {
        var profile = TestProfiles.DisplayP3V2;
        profile[36] = (byte)'x';
        var ignored = ProfiledImages.Jpeg(TestImages.Bytes("texture-420.jpg"), profile);
        var seen = new List<Diagnostic>();

        Document.Create(document =>
        {
            document.Settings(settings => settings.DownsampleImages(150).OnDiagnostic(seen.Add));
            document.Page(page => page.Content().Width(10).Image(TestImages.Bytes("texture-420.jpg")));
            for (var i = 0; i < 2; i++)
            {
                document.Page(page => page.Content().Column(column =>
                {
                    column.Item().Height(10);
                    column.Item().Width(10).Image(Damaged);
                    column.Item().Width(12).Image(Damaged);
                }));
            }

            document.Page(page => page.Content().Width(10).Image(ignored));
        }).ToBytes();

        Assert.Equal([DiagnosticKind.ColorProfileIgnored, DiagnosticKind.ImageNotDownsampled], seen.Select(diagnostic => diagnostic.Kind));
        Assert.Equal(4, seen[0].PageNumber);
        Assert.Equal(2, seen[1].PageNumber);
        Assert.Equal("Page 2 > Content > Column > Item 2 > Width > Image", seen[1].ElementPath);
        Assert.Equal("The JPEG of 80 \u00D7 80 pixels is written as it is, not downsampled: the data of scan 1 ends in MCU 1 of 100.", seen[1].Message);
    }

    [Fact]
    public void OneForEachFile()
    {
        var other = JpegDamageTests.WithScanData(new TestJpegEncoder(88, 80, (1, 1, 1)).Build(), "1111");
        var huge = new TestJpegBuilder().Tables().Frame(20_000, 20_000, 1).Scan(1, 2, 3).End().Build();

        var seen = Reported(column =>
        {
            foreach (var file in new[] { Damaged, huge, other, huge, Damaged })
            {
                column.Item().Width(10).Image(file);
            }
        });

        Assert.All(seen, diagnostic => Assert.Equal(DiagnosticKind.ImageNotDownsampled, diagnostic.Kind));
        Assert.Equal(["Item 1", "Item 2", "Item 3"], seen.Select(diagnostic => diagnostic.ElementPath.Split(" > ")[3]));
        Assert.StartsWith("The JPEG of 80 \u00D7 80 pixels ", seen[0].Message, StringComparison.Ordinal);
        Assert.StartsWith("The JPEG of 20000 \u00D7 20000 pixels is written as it is, not downsampled: it would take ", seen[1].Message, StringComparison.Ordinal);
        Assert.EndsWith(" bytes to decode and scale, more than the 268,435,456 the library allows.", seen[1].Message, StringComparison.Ordinal);
        Assert.StartsWith("The JPEG of 88 \u00D7 80 pixels ", seen[2].Message, StringComparison.Ordinal);
    }

    // A palette's indices of 1 bit take less than the colours between its two. The damaged file is never decoded: one draw
    // needs its pixels, or two draws together (P4.8 plan, ruling 3).
    [Fact]
    public void AFileKeptForAnotherReasonRaisesNone()
    {
        var random = new Random(0);
        var smaller = new TestPngBuilder(64, 64, 3, 1)
            .Palette((10, 90, 200), (250, 30, 60))
            .Pixels([.. Enumerable.Range(0, 64 * 64).Select(_ => (ushort)random.Next(2))])
            .Build();

        Assert.Empty(Reported(column => column.Item().Width(64 * 72 / 240d).Image(smaller)));
        Assert.Empty(Reported(column =>
        {
            column.Item().Width(10).Image(Damaged);
            column.Item().Width(30).Image(Damaged);
        }));
        Assert.Empty(Reported(column =>
        {
            column.Item().Width(10).Height(39).Image(Damaged, ImageFit.Stretch);
            column.Item().Width(39).Height(10).Image(Damaged, ImageFit.Stretch);
        }));
    }

    [Fact]
    public void WithoutAHandlerItIsWritten()
    {
        var image = Assert.Single(DownsampledImagesTests.Images(Written(null, column => column.Item().Width(10).Image(Damaged))));

        Assert.Equal((80, 80), (image.Width, image.Height));
    }

    private static List<Diagnostic> Reported(Action<ColumnBuilder> compose)
    {
        var seen = new List<Diagnostic>();
        Written(seen.Add, compose);
        return seen;
    }

    private static byte[] Written(Action<Diagnostic>? handler, Action<ColumnBuilder> compose) => Document.Create(document =>
    {
        document.Settings(settings =>
        {
            settings.DownsampleImages(150);
            if (handler is not null)
            {
                settings.OnDiagnostic(handler);
            }
        });
        document.Page(page => page.Content().Column(compose));
    }).ToBytes();
}
