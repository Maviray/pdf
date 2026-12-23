using System.IO.Compression;
using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// P2.6 is done when a 300-row table pages correctly on the recording canvas, and its file passes qpdf (spec, Work
// items). Rows of 20 below a title of 42 put 35 rows on page 1 and 37 on a full page. Row 150 has 100 lines of 10 in its
// middle cell: after other rows it moves to page 6, splits there with 74 lines, and ends on page 7 with 26.
public sealed class TablePdfTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly RgbColor Green = new(0, 0.6, 0);
    private static readonly RgbColor Black = new(0, 0, 0);

    [Fact]
    public void A300RowTablePagesAndPassesQpdf()
    {
        var sets = Sets();
        var recorded = new RecordingCanvas();
        var count = LayoutEngine.Generate(sets, recorded);
        var file = PdfDocumentWriterTests.Write(document => LayoutEngine.Generate(sets, new PdfCanvas(document)), CompressionLevel.Optimal);
        var path = GeneratedFiles.Save(file);

        Assert.Equal(11, count);
        var pages = recorded.Pages.Select(page => page.Calls).ToList();
        Assert.Equal([35, 37, 37, 37, 3, 1, 24, 37, 37, 37, 15], pages.Select(calls => calls.Count(call => call.Color == Blue && call.X == 50)));
        var blue = pages.SelectMany(calls => calls.Where(call => call.Color == Blue)).ToList();
        Assert.All(blue, call => Assert.Contains((call.X, call.Width), new[] { (50.0, 40.0), (90.0, 375.0), (465.0, 80.0) }));
        Assert.Equal(2, blue.Count(call => call.Height != 20));
        Assert.All(pages[5].Where(call => call.Color == Blue), call => Assert.Equal(740, call.Height));
        Assert.Equal([74, 26], pages.Skip(5).Take(2).Select(calls => calls.Count(call => call.Color == Green)));
        Assert.All(pages.SelectMany(calls => calls.Where(call => call.Color == Green)), call => Assert.Equal(90, call.X));
        Assert.Equal(310, pages[6].First(call => call.Color == Blue).Y);

        Qpdf.Check(path);
        var renders = Poppler.Render(path);
        Assert.Equal(count, renders.Count);
        for (var i = 0; i < renders.Count; i++)
        {
            var calls = pages[i];
            foreach (var call in calls.Where(call => call.Width >= 3 && call.Height >= 3))
            {
                var (x, y) = (call.X + (call.Width / 2), call.Y + (call.Height / 2));
                var expected = calls.Last(c => x >= c.X && x <= c.X + c.Width && y >= c.Y && y <= c.Y + c.Height).Color!.Value;
                var (r, g, b) = renders[i].GetPixel((int)x, (int)y);
                Assert.True(
                    Close(r, expected.Rgb.Red) && Close(g, expected.Rgb.Green) && Close(b, expected.Rgb.Blue),
                    $"Page {i + 1}: ({x}, {y}) renders as ({r}, {g}, {b}).");
            }
        }
    }

    private static PageSet[] Sets()
    {
        var cells = Enumerable.Range(1, 300).SelectMany(row => new Element[]
        {
            Probe(),
            row == 150 ? new SplittingBlock("Long", 100, 10, 100, Green) : Probe(),
            Probe(),
        });
        var table = Tables.Of([new(RowItemKind.Fixed, 40), new(RowItemKind.Flex, 1), new(RowItemKind.Fixed, 80)], cells);
        var content = new Column([new FixedBlock("Title", 495, 42, Black), table], 0);
        return [new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null)];
    }

    private static SpaceProbe Probe() => new("Probe", 10, 20, Blue);

    private static bool Close(byte channel, double component) => Math.Abs(channel - (component * 255)) <= 3;
}
