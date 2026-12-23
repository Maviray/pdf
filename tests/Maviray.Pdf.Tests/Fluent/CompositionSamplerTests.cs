using System.Globalization;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The composition sampler of CO-11: what the invoice doesn't cover. Components placed several times and one in another; a
// page component in the header, the footer, the content and a layer; conditions on the first page, the last page, an even
// page and the page count, in the header, the content and a table's rows; a tally that splits, a hidden one and two keys
// on one page; a watermark over the content and a background under it, as the content slot's child; and a footer hidden
// on the last page. Its four pages are measured in the P2.18 plan (rulings 6 to 8). Pages are 420 × 600 with margins of
// 30, and lines of 12 pt.
public sealed class CompositionSamplerTests
{
    private const string CountLine = "Header: a document of three pages or more";

    // The content area on every page, at 72 dpi: below the header's 60 pt, and above the footer's 24.
    private const int AreaLeft = 30;
    private const int AreaRight = 390;
    private const int AreaTop = 90;
    private const int AreaBottom = 546;

    private static readonly (byte R, byte G, byte B) Background = (238, 242, 247);
    private static readonly (byte R, byte G, byte B) Watermark = (200, 200, 200);

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    private static readonly Regex RowToken = new(@"Row (\d\d)", RegexOptions.CultureInvariant);
    private static readonly Regex SplitToken = new(@"Split(\d\d)", RegexOptions.CultureInvariant);

    // What each page holds and lacks, the rows and the paragraph's sentences on it, and the main layer's strings in the
    // order of its items (P2.18 plan, ruling 6).
    private static readonly (string[] Present, string[] Absent, int[] Rows, int[] Splits, string[] Ordered)[] Pages =
    [
        (
            ["Header component: page 1 of 4", "Letterhead: first page only", CountLine, "Components", "Frame around a component:", "Content component: page 1 of 4", "Content: first page", "Layer component: page 1", "Footer component: a=0 b=0", "Footer: continued on the next page", "SAMPLE"],
            ["Header: even page", "Table"],
            [],
            [.. Enumerable.Range(1, 30)],
            ["Components", "Stamp: approved", "Frame around a component:", "Content component: page 1 of 4", "Content: first page", "Tallies", "Split01", "Split30"]),
        (
            ["Header component: page 2 of 4", "Header: even page", CountLine, "Tally b of two, on the page where a's paragraph ends", "Table header: even page", "Table footer: the table goes on", "Layer component: page 2", "Footer component: a=10 b=2", "Footer: continued on the next page", "SAMPLE"],
            ["Letterhead", "Content: last page"],
            [.. Enumerable.Range(1, 22)],
            [.. Enumerable.Range(31, 10)],
            ["Split31", "Split40", "Tally b of two", "Table", "Table header: even page", "Row 01", "Row 22", "Table footer: the table goes on"]),
        (
            ["Header component: page 3 of 4", CountLine, "Table footer: the table goes on", "Layer component: page 3", "Footer component: a=0 b=0", "Footer: continued on the next page", "SAMPLE"],
            ["Letterhead", "Header: even page", "Table header: even page"],
            [.. Enumerable.Range(23, 36)],
            [],
            ["Row 23", "Row 58", "Table footer: the table goes on"]),
        (
            ["Header component: page 4 of 4", "Header: even page", CountLine, "Table header: even page", "Content: last page", "Layer component: page 4", "Footer component: a=0 b=0", "SAMPLE"],
            ["Table footer", "Footer: continued"],
            [.. Enumerable.Range(59, 4)],
            [],
            ["Table header: even page", "Row 59", "Row 62", "Content: last page"]),
    ];

    // Strings no page holds: the items whose condition is false where they land, and the hidden tally.
    private static readonly string[] Nowhere = ["Early item", "Hidden tally"];

    [Fact]
    public void TheCompositionSamplerPassesItsChecks()
    {
        var asked = new List<(int Number, int Count)>();
        var path = GeneratedFiles.Save(Sampler(asked).ToBytes());

        Qpdf.Check(path);
        Assert.Equal("4", Poppler.Info(path)["Pages"]);
        CheckText(Poppler.ExtractText(path).Split('\f'));

        // The first pass shows page 1 its own number, the second the 3 pages the first ended with, and the third the 4 the
        // second ended with, which the third ends with too: the sampler settles only in its third layout pass.
        Assert.Equal([1, 3, 4], Collapsed(asked.Where(ask => ask.Number == 1).Select(ask => ask.Count)));

        var marks = Enumerable.Range(1, 4).Select(page => Assert.Single(Poppler.Words(path, page), word => word.Text == "SAMPLE")).ToList();
        Assert.All(marks, mark => Assert.Equal(marks[0], mark));
        CheckRender(Poppler.Render(path));

        // Its renders against the approved ones (VR-01).
        Renders.Check(path, "composition-sampler", Renderer.Poppler, Renderer.Pdfium);
    }

    [Fact]
    public void TheCompositionSamplerWithObjectStreamsPassesItsChecks()
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler([]).ToBytes(), "-without.pdf");
        var packed = Sampler([], objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium]);
        Assert.Equal(packed, Sampler([], objectStreams: true).ToBytes());
    }

    // A footer block shown only on the last page, whose height pushes the last line onto a new page, which is then the
    // last: the passes swing between one page and two (CO-04).
    [Fact]
    public void ALastPageFooterThatPushesTheLastLineOverNeverSettles()
    {
        var error = Assert.Throws<LayoutException>(() => Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic());
            document.Page(page =>
            {
                Format(page);
                page.Footer().ShowWhen(info => info.IsLast).Height(100).Text("Closing block on the last page");
                page.Content().Column(column =>
                {
                    for (var line = 1; line <= 40; line++)
                    {
                        column.Item().Text($"Line {line}");
                    }
                });
            });
        }).ToBytes());

        Assert.Equal("Document: the page count keeps changing the layout: the passes ended with 1, 2, 1 and 2 pages.", error.Message);
    }

    private static void CheckText(string[] pages)
    {
        for (var n = 1; n <= Pages.Length; n++)
        {
            var (present, absent, rows, splits, ordered) = Pages[n - 1];
            var page = pages[n - 1];
            Assert.All(present, value => Assert.True(page.Contains(value, StringComparison.Ordinal), $"Page {n} lacks '{value}'."));
            Assert.All(absent.Concat(Nowhere), value => Assert.False(page.Contains(value, StringComparison.Ordinal), $"Page {n} holds '{value}'."));
            Assert.Equal(rows, Numbers(RowToken, page));
            Assert.Equal(splits, Numbers(SplitToken, page));
            Assert.Equal(n == 1 ? 3 : 0, Regex.Count(page, "Stamp: approved"));
            var from = 0;
            foreach (var value in ordered)
            {
                var at = page.IndexOf(value, from, StringComparison.Ordinal);
                Assert.True(at >= 0, $"Page {n} lacks '{value}' after position {from}.");
                from = at + value.Length;
            }
        }
    }

    // The background under the content, the content over it, and the watermark over both, at the same place on every page.
    private static void CheckRender(IReadOnlyList<PpmImage> renders)
    {
        Assert.Equal(Pages.Length, renders.Count);
        var first = renders[0];
        var interior = new List<(int X, int Y)>();
        for (var y = AreaTop + 1; y < AreaBottom - 1; y++)
        {
            for (var x = AreaLeft + 1; x < AreaRight - 1; x++)
            {
                if (Enumerable.Range(-1, 3).All(dy => Enumerable.Range(-1, 3).All(dx => first.GetPixel(x + dx, y + dy) == Watermark)))
                {
                    interior.Add((x, y));
                }
            }
        }

        Assert.True(interior.Count >= 1000, $"Page 1 has {interior.Count} pixels inside the watermark.");
        for (var n = 1; n <= renders.Count; n++)
        {
            var render = renders[n - 1];
            var colours = new Dictionary<(byte R, byte G, byte B), int>();
            var inked = false;
            for (var y = AreaTop; y < AreaBottom; y++)
            {
                for (var x = AreaLeft; x < AreaRight; x++)
                {
                    var pixel = render.GetPixel(x, y);
                    colours[pixel] = colours.GetValueOrDefault(pixel) + 1;
                    inked |= y < (AreaTop + AreaBottom) / 2 && (pixel.R < 128 || pixel.G < 128 || pixel.B < 128);
                }
            }

            Assert.Equal(Background, colours.MaxBy(colour => colour.Value).Key);
            Assert.True(inked, $"Page {n} shows no content in the upper half of its content area.");
            var moved = interior.Where(point => render.GetPixel(point.X, point.Y) != Watermark).ToList();
            Assert.True(moved.Count == 0, $"Page {n} differs from page 1 inside the watermark, first at {moved.FirstOrDefault()}.");
        }
    }

    private static IEnumerable<int> Numbers(Regex token, string page) =>
        token.Matches(page).Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));

    // The values without repeats in a row.
    private static List<int> Collapsed(IEnumerable<int> values)
    {
        var collapsed = new List<int>();
        foreach (var value in values)
        {
            if (collapsed.Count == 0 || collapsed[^1] != value)
            {
                collapsed.Add(value);
            }
        }

        return collapsed;
    }

    private static void Format(PageBuilder page)
    {
        page.Size(420, 600);
        page.Margin(30);
        page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10).LineHeight(1.2));
    }

    /// <summary>The sampler. The page-count condition adds each page number and count it is asked with to <paramref name="asked"/>.</summary>
    private static Document Sampler(List<(int Number, int Count)> asked, bool objectStreams = false) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic().ObjectStreams(objectStreams));
        document.Page(page =>
        {
            Format(page);
            page.Header().Column(header =>
            {
                header.Item().Component(new HeaderLine());

                // A fixed height, so the header is the same on every page, and so is the content area the watermark stands
                // in (P2.18 plan, ruling 7).
                header.Item().Height(12).Row(row =>
                {
                    row.Flex().ShowWhen(info => info.IsFirst).Text("Letterhead: first page only");
                    row.Flex().AlignRight().ShowWhen(info => info.Number % 2 == 0).Text("Header: even page");
                });
                header.Item().ShowWhen(info =>
                {
                    asked.Add((info.Number, info.Count));
                    return info.Count >= 3;
                }).Height(36).Text(CountLine);
            });
            page.Footer().Column(footer =>
            {
                footer.Item().Component(new FooterTallies());
                footer.Item().ShowWhen(info => !info.IsLast).Text("Footer: continued on the next page");
            });
            page.Content().Layers(layers =>
            {
                layers.Layer().Background(Color.FromHex("#EEF2F7"));
                layers.Main().Column(MainLayer);

                // Hung from the top of the content area, so the last page's shorter footer can't move it.
                layers.Layer().PaddingTop(180).AlignCenter().Text("SAMPLE").FontSize(60).FontColor(Color.FromHex("#C8C8C8"));
                layers.Layer().AlignBottom().AlignRight().Component(new LayerLine());
            });
        });
    });

    private static void MainLayer(ColumnBuilder column)
    {
        column.Spacing(6);
        column.Item().Text("Components").Bold();
        column.Item().Component(new Stamp());
        column.Item().Component(new Stamp());
        column.Item().Component(new Framed());
        column.Item().Component(new ContentLine());
        column.Item().ShowWhen(info => info.IsFirst).Text("Content: first page");
        column.Item().ShowWhen(info => info.IsLast).Text("Early item for the last page");
        column.Item().ShowWhen(info => info.Number % 2 == 0).Text("Early item for an even page");
        column.Item().Text("Tallies").Bold();
        column.Item().Tally("a", 10m).Text(string.Join(' ', Enumerable.Range(1, 40).Select(n => $"Split{n:00} paragraph tallied as a, ten, on the page of its last part.")));
        column.Item().ShowWhen(info => info.IsFirst).Tally("a", 1000m).Text("Hidden tally of a thousand");
        column.Item().Tally("b", 2m).Text("Tally b of two, on the page where a's paragraph ends");
        column.Item().Text("Table").Bold();
        column.Item().Table(table =>
        {
            table.Columns(columns =>
            {
                columns.Fixed(60);
                columns.Flex();
            });
            table.Header(header =>
            {
                header.Cell(columnSpan: 2).ShowWhen(info => info.Number % 2 == 0).Text("Table header: even page");
                header.Cell().Text("Row").Bold();
                header.Cell().Text("Note").Bold();
            });
            for (var row = 1; row <= 62; row++)
            {
                table.Cell().Text($"Row {row:00}");
                table.Cell().Text("a table row");
            }

            table.Footer(footer => footer.Cell(columnSpan: 2).ShowWhen(info => !info.IsLast).Text("Table footer: the table goes on"));
        });
        column.Item().ShowWhen(info => info.IsLast).Text("Content: last page");
    }

    private sealed class HeaderLine : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"Header component: page {page.Number} of {page.Count}"));
    }

    private sealed class FooterTallies : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"Footer component: a={page.Tally("a")} b={page.Tally("b")}"));
    }

    private sealed class ContentLine : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"Content component: page {page.Number} of {page.Count}"));
    }

    private sealed class LayerLine : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"Layer component: page {page.Number}"));
    }

    private sealed class Stamp : IComponent
    {
        public void Compose(IContainer container) => container.Text("Stamp: approved");
    }

    // A component placed in another.
    private sealed class Framed : IComponent
    {
        public void Compose(IContainer container) => container.Border(1, Color.Black).Padding(4).Column(column =>
        {
            column.Item().Text("Frame around a component:");
            column.Item().Component(new Stamp());
        });
    }
}
