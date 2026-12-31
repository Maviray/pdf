using System.Globalization;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;

namespace Maviray.Pdf.Tests.Layout;

// PG-02 changes a page's height and nothing else, as P3.20's review checked by hand: the same content, laid out with and
// without AutoHeight at many maximums, breaks on the same pages and draws the same calls at the same places, and only the
// footer moves, up by the height its page lost. Each tree's root is a column or a table, which draws what it measured,
// since a root that fills its space ends with the content under AutoHeight (PG-02). The pages are 300 wide with margins
// of 20, a header and a footer of 10, and maximums from 140 to 900.
public sealed class AutoHeightDifferentialTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly Color Grey = Color.FromRgb(230, 230, 230);
    private static readonly Color Head = Color.FromRgb(0, 0, 255);
    private static readonly Color Foot = Color.FromRgb(255, 0, 0);

    public static TheoryData<string> Trees => ["blocks", "paragraphs", "table", "navigation", "decorated", "breaks", "transformed", "columns", "wrap", "list"];

    [Theory]
    [MemberData(nameof(Trees))]
    public void AutoHeightMovesOnlyTheFooter(string tree)
    {
        for (var maximum = 140; maximum <= 900; maximum += 20)
        {
            var fixedPages = Generate(tree, maximum, autoHeight: false);
            var autoPages = Generate(tree, maximum, autoHeight: true);

            Assert.Equal(fixedPages.Count, autoPages.Count);
            for (var i = 0; i < autoPages.Count; i++)
            {
                var where = string.Create(CultureInfo.InvariantCulture, $"{tree}, maximum {maximum}, page {i + 1}");
                Assert.Equal(maximum, fixedPages[i].Height);
                Assert.InRange(autoPages[i].Height, 3, maximum);
                var lost = maximum - autoPages[i].Height;
                Assert.Equal([where, .. Describe(fixedPages[i], lost)], [where, .. Describe(autoPages[i], 0)]);
                AssertNothingUnderTheFooter(autoPages[i], where);
            }
        }
    }

    private static List<RecordedPage> Generate(string tree, double maximum, bool autoHeight)
    {
        var builder = new DocumentBuilder();
        builder.Settings(settings => settings.Fonts(Fonts));
        builder.Page(page =>
        {
            page.Size(300, maximum);
            page.Margin(20);
            if (autoHeight)
            {
                page.AutoHeight();
            }

            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            page.Header().Height(10).Background(Head);
            Compose(tree, page.Content());
            page.Footer().Height(10).Background(Foot);
        });

        var settings = builder.SettingsBuilder;
        var set = builder.Pages[0].Build(settings.Registry, new PlacedImages(), new SectionNames(), settings.Hyphenations);
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([set], canvas);
        return canvas.Pages;
    }

    // Each call as text, with the footer's moved up by lift.
    private static List<string> Describe(RecordedPage page, double lift) =>
        [.. page.Calls.Select(call => string.Create(
            CultureInfo.InvariantCulture,
            $"{call.Kind} {call.X:F4} {call.Y - (call.Color == Foot.ToDevice() ? lift : 0):F4} {call.Width:F4} {call.Height:F4} {call.Color} {call.Name} {call.Level} {call.Section} {call.LineIndex} {call.FirstRun} {call.EndRun} {call.Target} {call.Transform}"))];

    // The page is tall enough: no rectangle of the content, outside a transform, reaches below the footer's top.
    private static void AssertNothingUnderTheFooter(RecordedPage page, string where)
    {
        var footer = Assert.Single(page.Calls, call => call.Color == Foot.ToDevice());
        var depth = 0;
        foreach (var call in page.Calls)
        {
            depth += call.Kind switch
            {
                "Transform" => 1,
                "EndTransform" => -1,
                _ => 0,
            };
            if (depth == 0 && call.Kind == "Rectangle" && !ReferenceEquals(call, footer))
            {
                Assert.True(call.Y + call.Height <= footer.Y + 1e-9, $"{where}: a rectangle ends at {call.Y + call.Height}, under the footer's top at {footer.Y}.");
            }
        }
    }

    private static void Compose(string tree, IContainer content)
    {
        switch (tree)
        {
            case "blocks":
                content.Column(column =>
                {
                    column.Spacing(5);
                    for (var n = 1; n <= 14; n++)
                    {
                        var item = column.Item();
                        if (n == 4)
                        {
                            item.KeepTogether().Column(group =>
                            {
                                for (var k = 0; k < 3; k++)
                                {
                                    group.Item().Height(30).Background(Grey);
                                }
                            });
                        }
                        else if (n == 9)
                        {
                            item.RequireSpace(70).Height(40).Background(Grey);
                        }
                        else
                        {
                            item.Height(25 + (7 * n % 40)).Background(Grey);
                        }
                    }
                });
                break;
            case "columns":
                // Columns drawn in the height they measured lay out as in the full height (P3.21 plan, ruling 4).
                content.Columns(2, 10).Column(column =>
                {
                    Compose("blocks", column.Item());
                    Compose("paragraphs", column.Item());
                });
                break;
            case "list":
                // A list drawn at the size it measured has the same markers and items (P5.2 plan, ruling 3). It is centred,
                // so that size is its own, and an item that takes no height comes first.
                content.Column(column =>
                {
                    column.Item().Height(35).Background(Grey);
                    column.Item().AlignCenter().List(list =>
                    {
                        list.Numbered().Spacing(5);
                        _ = list.Item();
                        for (var n = 1; n <= 9; n++)
                        {
                            list.Item().Height(20 + (9 * n % 40)).Width(150).Background(Grey);
                        }

                        list.Item().List(inner =>
                        {
                            _ = inner.Item();
                            inner.Item().Text(string.Join(' ', Enumerable.Repeat("word", 90)));
                        });
                    });
                });
                break;
            case "wrap":
                // A wrap drawn in the height it measured sets the same lines (P3.22 plan, ruling 7).
                content.Wrap(wrap =>
                {
                    wrap.HorizontalSpacing(6).VerticalSpacing(4).Justify().AlignMiddle();
                    for (var n = 1; n <= 80; n++)
                    {
                        wrap.Item().Width(30 + (n % 4 * 12)).Height(15 + (n % 3 * 5)).Background(Grey).Text($"{n}");
                    }
                });
                break;
            case "paragraphs":
                content.Column(column =>
                {
                    column.Spacing(6);
                    column.Item().Text(text =>
                    {
                        text.Widows(3);
                        text.Orphans(3);
                        text.Span(Words(1, 260));
                    });
                    column.Item().Text(Words(261, 120));
                });
                break;
            case "table":
                content.Table(table =>
                {
                    table.Columns(columns =>
                    {
                        columns.Flex();
                        columns.Fixed(70);
                    });
                    table.Header(header =>
                    {
                        header.Cell().Background(Grey).Text("Posten");
                        header.Cell().Background(Grey).AlignRight().Text("Betrag");
                    });
                    table.Footer(footer =>
                    {
                        footer.Cell().Text("Uebertrag");
                        footer.Cell().AlignRight().Text("EUR");
                    });
                    for (var row = 1; row <= 60; row++)
                    {
                        table.Cell().Text(row % 7 == 0 ? Words(row, 14) : $"Zeile {row}");
                        table.Cell().AlignRight().Text(string.Create(CultureInfo.InvariantCulture, $"{row},00"));
                    }
                });
                break;
            case "navigation":
                content.Column(column =>
                {
                    for (var n = 1; n <= 16; n++)
                    {
                        var item = n switch
                        {
                            1 => column.Item().Section("anfang"),
                            5 => column.Item().Heading("Kapitel", 1),
                            9 => column.Item().Link("anfang").Background(Grey),
                            12 => column.Item().Hyperlink("https://example.com"),
                            _ => column.Item(),
                        };
                        item.Height(45).Text($"Posten {n}");
                    }
                });
                break;
            case "decorated":
                content.Column(column =>
                {
                    column.Spacing(4);
                    for (var n = 1; n <= 12; n++)
                    {
                        column.Item().Padding(4).Border(1, Color.Black).Background(Grey).Row(row =>
                        {
                            row.Spacing(5);
                            row.Flex().Text(Words(n, 4 + (n % 5)));
                            row.Fixed(50).Height(20 + (n % 3 * 5)).Background(Head);
                            row.Auto().Text("EUR");
                        });
                    }
                });
                break;
            case "breaks":
                content.Column(column =>
                {
                    for (var n = 1; n <= 3; n++)
                    {
                        column.Item().Height(30).Background(Grey);
                    }

                    column.Item().PageBreak();
                    column.Item().ShowWhen(page => page.Number > 1).Height(30).Background(Grey);
                    column.Item().KeepTogether().Column(group =>
                    {
                        for (var k = 1; k <= 20; k++)
                        {
                            group.Item().Height(30).Text($"Zeile {k}");
                        }
                    });
                    column.Item().Height(30).Background(Grey);
                });
                break;
            case "transformed":
                content.Column(column =>
                {
                    column.Spacing(5);
                    for (var n = 1; n <= 6; n++)
                    {
                        column.Item().Layers(layers =>
                        {
                            layers.Layer().Background(Grey);
                            layers.Main().Height(40).Text($"Ebene {n}");
                        });
                        column.Item().Height(40).ShrinkToFit().Text(Words(n, 50));
                        column.Item().Height(40).AlignCenter().Rotate(10).Width(100).Height(20).Background(Grey);
                    }
                });
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(tree), tree, "No such tree.");
        }
    }

    private static string Words(int first, int count) =>
        string.Join(" ", Enumerable.Range(first, count).Select(i => string.Create(CultureInfo.InvariantCulture, $"Wort{i}")));
}
