using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Imaging;

namespace Maviray.Pdf.Tests.Fluent;

// The fluent Image calls (spec IM-01): their checks at the call, and what a document does with what they read.
public sealed class ImageTests
{
    private static byte[] Jpeg(int width = 48, int height = 32, ushort dpi = 72, byte scan = 1) =>
        new TestJpegBuilder().Jfif(1, dpi, dpi).Tables().Frame(width, height).Scan(scan, 2, 3).End().Build();

    [Fact]
    public void OnAnEmptyPageTheErrorNamesTheImage()
    {
        var tall = Jpeg(48, 640);
        var document = Document.Create(d => d.Page(page =>
        {
            page.Size(595, 842);
            page.Margin(50);
            page.Content().Image(tall);
        }));

        var error = Assert.Throws<LayoutException>(document.ToBytes);

        Assert.Equal("Page 1 > Content > Image: it can never fit. The space is 495 × 742 pt, and it needs 495 × 6600 pt.", error.Message);
    }

    [Fact]
    public void ItChecksItsArguments()
    {
        var heic = ImageFormatsTests.HeicStart();

        Assert.Throws<ArgumentNullException>(() => new ContainerSlot().Image((byte[])null!));
        Assert.Throws<ArgumentNullException>(() => new ContainerSlot().Image((string)null!));
        var fit = Assert.Throws<ArgumentOutOfRangeException>(() => new ContainerSlot().Image(Jpeg(), (ImageFit)3));
        Assert.Equal("fit", fit.ParamName);
        Assert.StartsWith("The fit is Width, Contain or Stretch.", fit.Message, StringComparison.Ordinal);
        Assert.Throws<FileNotFoundException>(() => new ContainerSlot().Image(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.jpg")));

        // At the call, before any save: the slot records nothing.
        var slot = new ContainerSlot();
        Assert.Equal("The image isn't a JPEG, PNG, WebP, GIF, BMP or TIFF file.", Assert.Throws<NotSupportedException>(() => slot.Image(heic)).Message);
        Assert.Null(slot.Child);

        // And out of Save, whose callback makes the call.
        Assert.Throws<NotSupportedException>(() => Document.Create(d => d.Page(page => page.Content().Image(heic))).ToBytes());
    }

    [Fact]
    public void APathIsReadAtTheCall()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.jpg");
        File.WriteAllBytes(path, Jpeg());
        try
        {
            var slot = new ContainerSlot();
            slot.Image(path, ImageFit.Contain);
            File.Delete(path);

            var calls = Record(slot, new Size(495, 742));

            Assert.Equal((495d, 330d), (calls.Single().Width, calls.Single().Height)); // Contain scales up to fit
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ASaveDrawsTheImageAsItsCallReadIt()
    {
        var data = Jpeg(scan: 1);
        var other = Jpeg(scan: 9);
        var document = Document.Create(d =>
        {
            d.Settings(settings => settings.Compression(CompressionLevel.NoCompression));
            d.Page(page => page.Content().Image(data));
        });

        var first = Latin1(document.ToBytes());
        other.CopyTo(data, 0);
        var second = Latin1(document.ToBytes());

        Assert.Contains(Latin1(JpegImage.Read(Jpeg(scan: 1)).Data.ToArray()), first, StringComparison.Ordinal);
        Assert.Contains(Latin1(JpegImage.Read(other).Data.ToArray()), second, StringComparison.Ordinal);
    }

    [Fact]
    public void OneFileInTheHeaderAndTheContentIsOneObject()
    {
        var data = Jpeg();
        var document = Document.Create(d =>
        {
            d.Settings(settings => settings.Deterministic());
            d.Page(page =>
            {
                page.Header().Height(20).Image(data, ImageFit.Contain);
                page.Content().Column(column =>
                {
                    column.Item().Image(data);
                    column.Item().PageBreak();
                    column.Item().Image(data, ImageFit.Contain);
                    column.Item().PageBreak();
                    column.Item().HorizontalLine(1, Color.Black);
                });
            });
        });

        var file = document.ToBytes();
        var text = Latin1(file);
        var pages = Regex.Matches(text, "/Type /Page /Parent [^\n]*").Select(page => page.Value).ToList();
        Assert.Equal(3, pages.Count);
        var image = Regex.Match(pages[0], "/XObject <</Im1 (\\d+) 0 R>>");
        Assert.True(image.Success, pages[0]);
        Assert.All(pages, page => Assert.Contains($"/XObject <</Im1 {image.Groups[1].Value} 0 R>>", page, StringComparison.Ordinal));
        Assert.Single(Regex.Matches(text, "/Subtype /Image"));

        var saves = new byte[2][];
        Parallel.For(0, 2, i => saves[i] = document.ToBytes());
        Assert.Equal(file, saves[0]);
        Assert.Equal(file, saves[1]);
    }

    [Fact]
    public void InAnAutoItemAndAFlexColumnAtAnInfiniteWidthItTakesItsOwnWidth()
    {
        var data = Jpeg(dpi: 144);

        var inRow = new ContainerSlot();
        inRow.Row(row =>
        {
            row.Auto().Image(data);
            row.Flex().HorizontalLine(1, Color.Black);
        });
        var inTable = new ContainerSlot();
        inTable.Row(row =>
        {
            row.Auto().Table(table =>
            {
                table.Columns(columns => columns.Flex());
                table.Cell().Image(data);
            });
            row.Flex().HorizontalLine(1, Color.Black);
        });

        foreach (var slot in new[] { inRow, inTable })
        {
            var image = Record(slot, new Size(495, 742)).Single(call => call.Kind == "Image");
            Assert.Equal((24d, 16d), (image.Width, image.Height));
        }
    }

    private static List<CanvasCall> Record(ContainerSlot root, Size content)
    {
        var element = root.Build(new BuildContext(new TextStyle(), new FontRegistry()));
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(content.Width + 100, content.Height + 100, new Margins(50, 50, 50, 50), null, null, element, null)], canvas);
        return canvas.Pages.SelectMany(page => page.Calls).Where(call => call.Kind == "Image").ToList();
    }

    private static string Latin1(byte[] bytes) => Encoding.Latin1.GetString(bytes);
}
