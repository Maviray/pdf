using System.Globalization;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The table sampler of TB-10: what the invoice doesn't cover. Two header rows, the first with cells that span columns;
// cells that span rows, one of whose bands moves to the next page whole; a row that splits across pages; and a footer
// row. Its geometry is computed in the P2.7 plan (ruling 10): pages of 420 × 600 with margins of 30, 8 pt text with
// lines of 10, and rows of 20, so its rules fall on whole pixels at 72 dpi.
public sealed class TableSamplerTests
{
    private const int BodyRows = 50;
    private const int SplitRow = 47;
    private const int SplitLines = 50;
    private const string TokenPattern = @"R\d\dC\d(L\d\d)?";

    /// <summary>The column edges: x 30, 80, 250, 320 and 390.</summary>
    private static readonly int[] RulesEverywhere = [30, 249, 250, 389];

    /// <summary>The rules that the header's first row and the footer cross with their cells that span columns.</summary>
    private static readonly int[] RulesBetweenSpans = [79, 80, 319, 320];

    private static readonly string[] HeaderWords = ["Article", "Amounts", "Pos.", "Description", "Net", "Gross"];

    private static readonly string[] FooterWords = ["Sampler", "Footer"];

    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")));

    [Fact]
    public void TheTableSamplerPassesItsChecks()
    {
        var path = GeneratedFiles.Save(Sampler().ToBytes());

        Qpdf.Check(path);
        Assert.Equal("4", Poppler.Info(path)["Pages"]);
        CheckText(Poppler.ExtractText(path, physicalLayout: true).Split('\f'));
        CheckRules(Poppler.Render(path));
    }

    [Fact]
    public void TheTableSamplerWithObjectStreamsPassesItsChecks()
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler().ToBytes(), "-without.pdf");

        ObjectStreamsCheck.Check(plainPath, Sampler(objectStreams: true).ToBytes(), [Renderer.Poppler, Renderer.Pdfium]);
    }

    /// <summary>
    /// Each page's body tokens are the rows the plan puts on it, in reading order, with the header's words once before
    /// them and the footer's once after them.
    /// </summary>
    private static void CheckText(string[] pages)
    {
        string[][] expected =
        [
            [.. Enumerable.Range(1, 22).SelectMany(Tokens)],
            [.. Enumerable.Range(23, 24).SelectMany(Tokens)],
            [.. Enumerable.Range(1, 47).SelectMany(SplitTokens)],
            [.. Enumerable.Range(48, 3).SelectMany(SplitTokens).Concat(Enumerable.Range(48, 3).SelectMany(Tokens))],
        ];
        for (var page = 0; page < expected.Length; page++)
        {
            var text = pages[page];
            var tokens = Regex.Matches(text, TokenPattern).ToList();
            Assert.True(
                expected[page].SequenceEqual(tokens.Select(token => token.Value)),
                $"Page {page + 1} has the tokens {string.Join(' ', tokens.Select(token => token.Value))}.");
            foreach (var word in HeaderWords)
            {
                var at = Once(text, word, page);
                Assert.True(at < tokens[0].Index, $"Page {page + 1} has {word} after its first row.");
            }

            foreach (var word in FooterWords)
            {
                var at = Once(text, word, page);
                Assert.True(at > tokens[^1].Index, $"Page {page + 1} has {word} before its last row.");
            }
        }
    }

    /// <summary>
    /// On each page, the table runs from the header's top at y 30 to the footer's bottom, and the vertical rules run
    /// unbroken between them: the column edges everywhere, and the edges the header's first row and the footer span
    /// from 20 below the top to 20 above the bottom.
    /// </summary>
    private static void CheckRules(IReadOnlyList<PpmImage> pages)
    {
        int[] bottoms = [529, 569, 561, 181];
        for (var page = 0; page < bottoms.Length; page++)
        {
            var image = pages[page];
            var across = Enumerable.Range(0, image.Height).Where(y => Enumerable.Range(30, 360).All(x => Dark(image, x, y))).ToList();
            Assert.True(
                (across[0], across[^1]) == (30, bottoms[page]),
                $"Page {page + 1}'s table runs from y {across[0]} to {across[^1]}, not from 30 to {bottoms[page]}.");
            foreach (var x in RulesEverywhere)
            {
                CheckRule(image, page, x, 30, bottoms[page]);
            }

            foreach (var x in RulesBetweenSpans)
            {
                CheckRule(image, page, x, 30 + 20, bottoms[page] - 20);
            }
        }
    }

    private static void CheckRule(PpmImage image, int page, int x, int top, int bottom)
    {
        var gap = Enumerable.Range(top, bottom - top + 1).FirstOrDefault(y => !Dark(image, x, y), -1);
        Assert.True(gap < 0, $"Page {page + 1}'s rule at x {x} breaks at y {gap}.");
    }

    private static int Once(string text, string word, int page)
    {
        var at = text.IndexOf(word, StringComparison.Ordinal);
        Assert.True(at >= 0, $"Page {page + 1} doesn't show {word}.");
        Assert.True(text.IndexOf(word, at + 1, StringComparison.Ordinal) < 0, $"Page {page + 1} shows {word} more than once.");
        return at;
    }

    private static bool Dark(PpmImage image, int x, int y)
    {
        var (r, g, b) = image.GetPixel(x, y);
        return r < 128 && g < 128 && b < 128;
    }

    /// <summary>A row's tokens, from column 1: rows 6, 7, 24 and 25 start in column 2, below a cell that spans rows.</summary>
    private static IEnumerable<string> Tokens(int row) => row == SplitRow
        ? []
        : Enumerable.Range(FirstColumn(row), 5 - FirstColumn(row)).Select(column => Cell(row, column));

    /// <summary>The split row's <paramref name="line"/>, from column 1 to 4.</summary>
    private static IEnumerable<string> SplitTokens(int line) =>
        Enumerable.Range(1, 4).Select(column => Cell(SplitRow, column) + "L" + line.ToString("00", CultureInfo.InvariantCulture));

    private static int FirstColumn(int row) => row is 6 or 7 or 24 or 25 ? 2 : 1;

    private static string Cell(int row, int column) => $"R{row:00}C{column}";

    private static Document Sampler(bool objectStreams = false) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).ObjectStreams(objectStreams));
        document.Page(page =>
        {
            page.Size(420, 600);
            page.Margin(30);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(8).LineHeight(1.25));
            page.Content().Table(table =>
            {
                table.Columns(columns => columns.Fixed(50).Flex().Fixed(70).Fixed(70));
                table.Header(header =>
                {
                    Framed(header.Cell(columnSpan: 2)).Text("Article");
                    Framed(header.Cell(columnSpan: 2)).Text("Amounts");
                    foreach (var heading in new[] { "Pos.", "Description", "Net", "Gross" })
                    {
                        Framed(header.Cell()).Text(heading);
                    }
                });
                table.Footer(footer =>
                {
                    Framed(footer.Cell(columnSpan: 2)).Text("Sampler");
                    Framed(footer.Cell(columnSpan: 2)).Text("Footer");
                });
                for (var row = 1; row <= BodyRows; row++)
                {
                    for (var column = FirstColumn(row); column <= 4; column++)
                    {
                        var cell = Framed(table.Cell(rowSpan: row is 5 or 23 && column == 1 ? 3 : 1));
                        if (row == SplitRow)
                        {
                            var name = Cell(row, column);
                            cell.Column(lines =>
                            {
                                for (var line = 1; line <= SplitLines; line++)
                                {
                                    lines.Item().Text(name + "L" + line.ToString("00", CultureInfo.InvariantCulture));
                                }
                            });
                        }
                        else
                        {
                            cell.Text(Cell(row, column));
                        }
                    }
                }
            });
        });
    });

    /// <summary>
    /// A cell's frame: a black border of 1 pt and padding of 4 at the sides, around at least 18 pt, so a one-line cell's
    /// row is 20 pt, and a cell of n lines is 10n + 2 pt (P2.7 log).
    /// </summary>
    private static IContainer Framed(IContainer cell) => cell.Border(1, Color.Black).PaddingHorizontal(4).MinHeight(18);
}
