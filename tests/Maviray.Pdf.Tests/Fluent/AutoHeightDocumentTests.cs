using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Pages as tall as their content in documents (PG-02, NA-01), read back from each page's /MediaBox. The receipt is
// 200 x 300 with margins of 10, so its content has at most 280, and a page is its content + 20.
public sealed class AutoHeightDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void AReceiptIsAsTallAsItsLines()
    {
        var path = Save(
            page =>
            {
                page.Size(80, 2000, Unit.Millimetre);
                page.Margin(5, Unit.Millimetre);
                page.AutoHeight();
            },
            Items(5, 30));

        var box = Assert.Single(Poppler.MediaBoxes(path));

        Assert.Equal(226.7717, box.Width, 0.01);
        Assert.Equal(178.3465, box.Height, 0.01);
    }

    // 280 holds six items of 45, so ten take a page of 290 and one of 200.
    [Fact]
    public void ContentPastTheMaximumGoesOnToAShorterPage() =>
        AssertBoxes([(200, 290), (200, 200)], Poppler.MediaBoxes(Save(Receipt, Items(10, 45))));

    [Fact]
    public void APageBreakSplitsAReceiptIntoTwoCopies()
    {
        var path = Save(Receipt, column =>
        {
            for (var n = 1; n <= 3; n++)
            {
                column.Item().Height(20).Text($"Haendlerkopie {n}");
            }

            column.Item().PageBreak();
            for (var n = 1; n <= 3; n++)
            {
                column.Item().Height(20).Text($"Kundenkopie {n}");
            }
        });

        AssertBoxes([(200, 80), (200, 80)], Poppler.MediaBoxes(path));
    }

    // The spec's receipt (NA-01). Its watermark is taller than a copy of one line, whose page would be 20 + 2 x 5 mm, or
    // 34.17 pt. So each page grows to hold it (PG-02, as amended in P3.20's review), and no further.
    [Fact]
    public void AReceiptGrowsForItsWatermark()
    {
        var path = Save(
            page =>
            {
                page.Size(80, 2000, Unit.Millimetre);
                page.Margin(5, Unit.Millimetre);
                page.AutoHeight();
                page.Foreground().AlignCenter().AlignMiddle().Rotate(-30).Text("COPY").FontSize(48);
            },
            column =>
            {
                column.Item().Height(20).Text("Haendlerkopie");
                column.Item().PageBreak();
                column.Item().Height(20).Text("Kundenkopie");
            });

        var boxes = Poppler.MediaBoxes(path);

        Assert.Equal(2, boxes.Count);
        Assert.Equal(boxes[0], boxes[1]);
        Assert.InRange(boxes[0].Height, 35, 100);
    }

    // A4 is 841.8898 high, which holds 21 items of 40.
    [Fact]
    public void WithoutASizeTheMaximumIsA4() =>
        AssertBoxes([(595.2756, 840), (595.2756, 360)], Poppler.MediaBoxes(Save(page => page.AutoHeight(), Items(30, 40))));

    [Fact]
    public void AutoHeightComesBeforeOrAfterTheSize()
    {
        var after = Poppler.MediaBoxes(Save(Receipt, Items(10, 45)));
        var before = Poppler.MediaBoxes(Save(
            page =>
            {
                page.AutoHeight();
                page.Size(200, 300);
                page.Margin(10);
            },
            Items(10, 45)));

        Assert.Equal(after, before);
        Assert.Equal(2, before.Count);
    }

    // The heading is the seventh item, at the top of the second page, which is 200 high: its top is 190 from the
    // bottom, not 290 as on a page of the set's height.
    [Fact]
    public void ABookmarkOnAShortPageLeadsToItsHeading()
    {
        var path = Save(Receipt, column =>
        {
            for (var n = 1; n <= 10; n++)
            {
                var item = column.Item();
                if (n == 7)
                {
                    item = item.Heading("Zweiter Teil");
                }

                item.Height(45).Text($"Posten {n}");
            }
        });

        var file = Encoding.Latin1.GetString(File.ReadAllBytes(path));

        Assert.Contains("/XYZ null 190 null", file, StringComparison.Ordinal);
        Assert.DoesNotContain("/XYZ null 290 null", file, StringComparison.Ordinal);
    }

    [Fact]
    public void ASplitTableAndParagraphCopyOutWhole()
    {
        var path = Save(
            page =>
            {
                page.Size(300, 400);
                page.Margin(20);
                page.AutoHeight();
            },
            column =>
            {
                column.Item().Text(string.Join(" ", Enumerable.Range(1, 300).Select(i => $"Wort{i}")));
                column.Item().Table(table =>
                {
                    table.Columns(columns => columns.Flex());
                    for (var row = 1; row <= 60; row++)
                    {
                        table.Cell().Text($"Zeile {row}");
                    }
                });
            });

        var text = Poppler.ExtractText(path);
        var boxes = Poppler.MediaBoxes(path);

        Assert.Equal(Enumerable.Range(1, 300).Select(i => $"Wort{i}"), Regex.Matches(text, @"Wort\d+").Select(match => match.Value));
        Assert.Equal(Enumerable.Range(1, 60).Select(i => $"Zeile {i}"), Regex.Matches(text, @"Zeile \d+").Select(match => match.Value));
        Assert.True(boxes.Count > 1, $"The content took {boxes.Count} page.");
        Assert.All(boxes, box => Assert.InRange(box.Height, 3, 400));
    }

    [Fact]
    public void PagesOfDifferentHeightsPassPdfA2b()
    {
        var seen = new List<Diagnostic>();
        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic().Conformance(PdfConformance.PdfA2b).OnDiagnostic(seen.Add));
            document.Page(page =>
            {
                Receipt(page);
                page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
                page.Background().AlignBottom().Text("Hinten");
                page.Foreground().AlignCenter().AlignMiddle().Text("KOPIE");
                page.Content().Column(Items(10, 45));
            });
        }).ToBytes());

        AssertBoxes([(200, 290), (200, 200)], Poppler.MediaBoxes(path));
        Qpdf.Check(path);
        Assert.Empty(seen);
        VeraPdf.Check(path, "2b");
    }

    [Fact]
    public void APdfAMaximumPastTheLimitIsRefused()
    {
        var document = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic().Conformance(PdfConformance.PdfA2b));
            document.Page(page =>
            {
                page.Size(200, 15000);
                page.AutoHeight();
                page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
                page.Content().Height(20).Text("Posten");
            });
        });

        var error = Assert.Throws<InvalidOperationException>(() => document.ToBytes());

        Assert.Equal("Page set 1 is 15000 points high, and PDF/A allows 3 to 14,400.", error.Message);
    }

    private static void Receipt(PageBuilder page)
    {
        page.Size(200, 300);
        page.Margin(10);
        page.AutoHeight();
    }

    private static Action<ColumnBuilder> Items(int count, double height) => column =>
    {
        for (var n = 1; n <= count; n++)
        {
            column.Item().Height(height).Text($"Posten {n}");
        }
    };

    private static void AssertBoxes((double Width, double Height)[] expected, IReadOnlyList<(double Width, double Height)> boxes)
    {
        Assert.Equal(expected.Length, boxes.Count);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].Width, boxes[i].Width, 0.01);
            Assert.Equal(expected[i].Height, boxes[i].Height, 0.01);
        }
    }

    private static string Save(Action<PageBuilder> size, Action<ColumnBuilder> content, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(
            Document.Create(document =>
            {
                document.Settings(settings => settings.Fonts(Fonts).Deterministic().Compression(CompressionLevel.NoCompression));
                document.Page(page =>
                {
                    size(page);
                    page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
                    page.Content().Column(content);
                });
            }).ToBytes(),
            name: name);
}
