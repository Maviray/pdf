using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

/// <summary>
/// The pages of a TIFF (P4 image formats spec, TF-01, IF-05): <c>Tiff</c> draws any of them, and <c>Image</c> the first, with a
/// diagnostic for the others.
/// </summary>
public sealed class TiffTests
{
    private const int NewSubfileType = 254;
    private const int Orientation = 274;

    [Fact]
    public void EveryPageIsDrawn()
    {
        var file = TestImages.Bytes("texture-pages.tif");
        var tiffPath = GeneratedFiles.SaveAs(file, ".tif");
        var fits = Enum.GetValues<ImageFit>();

        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            foreach (var fit in fits)
            {
                document.Page(page => page.Content().Column(column =>
                {
                    for (var number = 1; number <= 3; number++)
                    {
                        column.Item().Width(122).Height(100).Tiff(file, number, fit);
                        column.Item().Width(122).Height(100).Tiff(tiffPath, number, fit);
                    }
                }));
            }
        }).ToBytes());

        Qpdf.CheckStructure(path);
        var images = Poppler.ListImages(path);
        (int, int, string, int)[] pages = [(61, 47, "gray", 8), (61, 47, "rgb", 8), (61, 47, "gray", 1)];
        Assert.Equal(
            fits.SelectMany(_ => pages.SelectMany(page => new[] { page, page })),
            images.Select(image => (image.Width, image.Height, image.Color, image.BitsPerComponent)));
        Assert.Equal(3, images.Select(image => image.Object).Distinct().Count());
        foreach (var (saved, number) in Poppler.SaveImages(path).Take(6).Select((saved, i) => (saved, (i / 2) + 1)))
        {
            var (expected, read) = (Pillow.ReadPage(tiffPath, number), Pillow.ReadPage(saved, 1));

            Assert.Equal((expected.Mode, expected.Width, expected.Height), (read.Mode, read.Width, read.Height));
            Assert.Equal(expected.Samples, read.Samples);
        }
    }

    // The first page fills its space as Image does. Where too little height is left for its width, each fit does it in its own
    // way: on the next page, smaller, or out of shape.
    [Fact]
    public void EachFitIsImages()
    {
        ImageFormats.Register();
        var file = Pages(1);
        byte[] Draw(Action<IContainer> draw) => Document.Create(document =>
        {
            document.Settings(settings => settings.Deterministic());
            document.Page(page => page.Content().Column(column =>
            {
                column.Item().Height(400);
                draw(column.Item());
            }));
        }).ToBytes();

        var fits = Enum.GetValues<ImageFit>();
        foreach (var fit in fits)
        {
            Assert.Equal(Draw(container => container.Image(file, fit)), Draw(container => container.Tiff(file, 1, fit)));
        }

        Assert.Equal(Draw(container => container.Image(file)), Draw(container => container.Tiff(file, 1)));
        Assert.Equal(fits.Length, fits.Select(fit => Convert.ToHexString(Draw(container => container.Tiff(file, 1, fit)))).Distinct().Count());
    }

    // As a scanner feeds them: upright, landscape, and one turned by its field, each at a resolution of its own.
    [Fact]
    public void EachPageHasItsOwnSizeAndTurn()
    {
        var file = new TestTiffBuilder()
            .Page(20, 40, 8, 1, new int[800]).Field(282, 5, 144, 1).Field(283, 5, 144, 1)
            .Page(60, 30, 8, 1, new int[1_800]).Field(282, 5, 72, 1).Field(283, 5, 72, 1)
            .Page(60, 30, 8, 1, new int[1_800]).Field(282, 5, 72, 1).Field(283, 5, 144, 1).Field(Orientation, 3, 6).Build();

        (double, double) SizeOf(int page)
        {
            var slot = new ContainerSlot();
            slot.Row(row =>
            {
                row.Auto().Tiff(file, page);
                row.Flex().HorizontalLine(1, Color.Black);
            });
            var canvas = new RecordingCanvas();
            var element = slot.Build(new BuildContext(new TextStyle(), new FontRegistry()));
            LayoutEngine.Generate([new PageSet(500, 500, new Margins(0, 0, 0, 0), null, null, element, null)], canvas);
            var image = canvas.Pages.SelectMany(drawn => drawn.Calls).Single(call => call.Kind == "Image");
            return (image.Width, image.Height);
        }

        Assert.Equal((10d, 20d), SizeOf(1));
        Assert.Equal((60d, 30d), SizeOf(2));
        Assert.Equal((15d, 60d), SizeOf(3));
    }

    [Theory]
    [InlineData(3, 0, "The TIFF has 3 pages, and they count from 1.")]
    [InlineData(3, -1, "The TIFF has 3 pages, and they count from 1.")]
    [InlineData(3, 4, "The TIFF has 3 pages, and they count from 1.")]
    [InlineData(3, int.MinValue, "The TIFF has 3 pages, and they count from 1.")]
    [InlineData(1, 2, "The TIFF has 1 page, and they count from 1.")]
    public void APageOutsideTheFileIsRefused(int pages, int page, string message)
    {
        var slot = new ContainerSlot();
        var file = Pages(pages);
        var path = GeneratedFiles.SaveAs(file, ".tif");

        foreach (var draw in new Action[] { () => slot.Tiff(file, page), () => slot.Tiff(path, page) })
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(draw);

            Assert.Equal(("page", page), (error.ParamName, error.ActualValue));
            Assert.StartsWith(message, error.Message, StringComparison.Ordinal);
        }

        Assert.Null(slot.Child);
    }

    // The order of P4.13's plan, ruling 13: each file is wrong in all that is checked after it, too.
    [Fact]
    public void EachCallIsChecked()
    {
        const ImageFit NoFit = (ImageFit)3;
        var png = new TestPngBuilder(4, 2, 2, 8).Build();
        var cut = Pages(3)[..^1];

        Assert.Equal("container", Assert.Throws<ArgumentNullException>(() => TiffFile.Tiff(null!, (byte[])null!, 0, NoFit)).ParamName);
        Assert.Equal("data", Assert.Throws<ArgumentNullException>(() => new ContainerSlot().Tiff((byte[])null!, 0, NoFit)).ParamName);
        Assert.Equal("path", Assert.Throws<ArgumentNullException>(() => new ContainerSlot().Tiff((string)null!, 0, NoFit)).ParamName);
        Assert.Equal("fit", Assert.Throws<ArgumentOutOfRangeException>(() => new ContainerSlot().Tiff(png, 0, NoFit)).ParamName);
        Assert.Equal("fit", Assert.Throws<ArgumentOutOfRangeException>(() => new ContainerSlot().Tiff(NoSuchFile(), 0, NoFit)).ParamName);
        Assert.Throws<FileNotFoundException>(() => new ContainerSlot().Tiff(NoSuchFile(), 0));
        Assert.Equal("The file isn't a TIFF.", Assert.Throws<NotSupportedException>(() => new ContainerSlot().Tiff(png, 0)).Message);
        Assert.StartsWith(
            "The TIFF is damaged: its directory 3 runs",
            Assert.Throws<InvalidDataException>(() => new ContainerSlot().Tiff(cut, 0)).Message,
            StringComparison.Ordinal);

        static string NoSuchFile() => Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.tif");
    }

    // A page that can't be read says so when it is asked for, and leaves the others as they are.
    [Fact]
    public void APageThatIsntReadKeepsNoOther()
    {
        var file = new TestTiffBuilder().Page(4, 2, 8, 1, new int[8]).Page(4, 2, 8, 1).Compression(9).Page(4, 2, 8, 2, new int[24]).Build();
        var (first, second, third) = (new ContainerSlot(), new ContainerSlot(), new ContainerSlot());

        first.Tiff(file, 1);
        var error = Assert.Throws<NotSupportedException>(() => second.Tiff(file, 2));
        third.Tiff(file, 3);

        Assert.Equal("The TIFF has compression 9, which the library doesn't read.", error.Message);
        Assert.NotNull(first.Child);
        Assert.Null(second.Child);
        Assert.NotNull(third.Child);
        Assert.Equal(3, TiffFile.PageCount(file));
    }

    [Fact]
    public void ThePagesLeftOutAreReported()
    {
        var seen = new List<Diagnostic>();

        _ = Document.Create(document =>
        {
            document.Settings(settings => settings.OnDiagnostic(seen.Add));
            document.Page(page =>
            {
                // Measured on page 1, where it doesn't fit, and drawn on page 2.
                page.Size(200, 200).Margin(20);
                page.Content().Column(column =>
                {
                    column.Item().Height(100).HorizontalLine(1, Color.Black);
                    column.Item().Width(100).Image(Pages(2));
                    column.Item().Width(30).Image(Pages(3));
                });
            });
        }).ToBytes();

        Assert.Equal(
            [
                (DiagnosticKind.ImagePagesLeftOut, 2, "Page 2 > Content > Column > Item 2 > Width > Image",
                    "Only the first of the TIFF's 2 pages is drawn, and 1 is left out. Tiff draws any page of a file."),
                (DiagnosticKind.ImagePagesLeftOut, 2, "Page 2 > Content > Column > Item 3 > Width > Image",
                    "Only the first of the TIFF's 3 pages is drawn, and 2 are left out. Tiff draws any page of a file."),
            ],
            seen.Select(diagnostic => (diagnostic.Kind, diagnostic.PageNumber, diagnostic.ElementPath, diagnostic.Message)));
        Assert.Equal(6, (int)DiagnosticKind.ImagePagesLeftOut);
    }

    // Two reports with the same cover page are two files, though the cover is one image. A preview is no page.
    [Fact]
    public void EachFileIsReportedOnce()
    {
        var (report, other) = (Pages(3), Pages(3, last: 9));
        var preview = new TestTiffBuilder().Page(4, 4, 8, 1, new int[16]).Page(2, 2, 8, 1, new int[4]).Field(NewSubfileType, 4, 1)
            .Page(4, 4, 8, 1, new int[16]).Build();
        var seen = new List<Diagnostic>();

        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.OnDiagnostic(seen.Add));
            document.Page(page => page.Content().Column(column =>
            {
                foreach (var file in new[] { report, report, other, (byte[])report.Clone(), other, preview })
                {
                    column.Item().Width(50).Image(file);
                }
            }));
        }).ToBytes());

        Assert.Equal([1, 3, 6], seen.Select(diagnostic => diagnostic.ElementPath.Split("Item ")[1][0] - '0'));
        Assert.Contains("the TIFF's 2 pages", seen[2].Message, StringComparison.Ordinal);
        Assert.Equal(2, Poppler.ListImages(path).Select(image => image.Object).Distinct().Count());
    }

    [Fact]
    public void TiffReportsNothing()
    {
        var file = Pages(3);
        var seen = new List<Diagnostic>();
        Document Of(Action<SettingsBuilder> settings, Action<IContainer> draw) => Document.Create(document =>
        {
            document.Settings(settings);
            document.Page(page => draw(page.Content()));
        });

        _ = Of(settings => settings.OnDiagnostic(seen.Add), content => content.Column(column =>
        {
            column.Item().Width(50).Tiff(file, 1);
            column.Item().Width(50).Tiff(file, 2);
            column.Item().Width(50).Image(Pages(1));
        })).ToBytes();
        _ = Of(_ => { }, content => content.Width(50).Image(file)).ToBytes(); // No handler, no error.

        Assert.Empty(seen);
    }

    // Pages of 4 by 4 pixels, each of one grey: 1 for the first, and so on, or another for the last.
    private static byte[] Pages(int count, int? last = null)
    {
        var file = new TestTiffBuilder();
        for (var page = 1; page <= count; page++)
        {
            file.Page(4, 4, 8, 1, [.. Enumerable.Repeat(page == count ? last ?? page : page, 16)]);
        }

        return file.Build();
    }
}
