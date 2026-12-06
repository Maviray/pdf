using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Text;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The README's examples under "Getting started" live here, between markers, so they compile and run. The first one's lines
// are a table (P2 tables spec, TB-11). The second shows justified text, fallback fonts and a canvas (P2 text, canvas and
// rendering spec, GT-03). Each test checks that the README shows exactly the example's lines, under its heading, and that
// the document they write passes qpdf and holds its text.
public sealed class ReadmeExampleTests
{
    private const string ThisFile = "tests/Maviray.Pdf.Tests/Fluent/ReadmeExampleTests.cs";

    [Fact]
    public void TheReadmeExampleRuns()
    {
        AssertShown("### A first document", "");

        var path = GeneratedFiles.Save([]);
        SaveInvoice(path);

        Qpdf.Check(path);
        var text = Poppler.ExtractText(path);
        Assert.All(
            ["Invoice 2026-0042", "Item", "Amount", "Server maintenance, November", "€1,200.00", "Support, 6 hours × €95.00", "Total: €1,850.00"],
            expected => Assert.Contains(expected, text, StringComparison.Ordinal));
    }

    [Fact]
    public void TheReadmeTextAndCanvasExampleRuns()
    {
        AssertShown("### Justified text, fallback fonts and a canvas", ": text and canvas");

        var path = GeneratedFiles.Save([]);
        SaveTerms(path, TestFonts.DejaVuSansPath("Regular"));

        Qpdf.Check(path);
        Assert.Contains("DejaVuSans", Poppler.ListFonts(path).Select(font => font.Name.Split('+')[^1]));
        var text = string.Join(' ', Poppler.ExtractText(path).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.All(
            ["The contractor performs the agreed services", "invoiced separately.", "Delivery ✓, installation ✗, payment ≤ 30 days"],
            expected => Assert.Contains(expected, text, StringComparison.Ordinal));
    }

    // README begin
    static void SaveInvoice(string path)
    {
        FontRegistry.Default.RegisterNotoSans();

        (string Item, string Amount)[] lines =
        [
            ("Server maintenance, November", "€1,200.00"),
            ("Backup storage, 2 TB", "€80.00"),
            ("Support, 6 hours × €95.00", "€570.00"),
        ];

        Document.Create(document =>
        {
            document.Metadata(metadata => metadata.Title("Invoice 2026-0042").Author("Maviray GmbH").Language("en-GB"));
            document.Page(page =>
            {
                page.Size(PageSize.A4);
                page.Margin(20, Unit.Millimetre);
                page.DefaultTextStyle(style => style.FontSize(10));

                page.Header().PaddingBottom(12).Text("Invoice 2026-0042").FontSize(20).Bold();

                page.Content().Column(column =>
                {
                    column.Spacing(6);
                    column.Item().Text("Maviray GmbH · Musterstraße 1 · 10115 Berlin").FontColor(Color.FromHex("#666666"));
                    column.Item().PaddingTop(12).Table(table =>
                    {
                        table.Columns(columns => columns.Flex().Fixed(100));
                        table.Header(header =>
                        {
                            header.Cell().BorderBottom(1, Color.Black).Text("Item").Bold();
                            header.Cell().BorderBottom(1, Color.Black).AlignRight().Text("Amount").Bold();
                        });
                        foreach (var (item, amount) in lines)
                        {
                            table.Cell().PaddingTop(6).Text(item);
                            table.Cell().PaddingTop(6).AlignRight().Text(amount);
                        }
                    });

                    column.Item().BorderTop(1, Color.Black).AlignRight().Text("Total: €1,850.00").Bold();
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Page ");
                    text.PageNumber();
                    text.Span(" of ");
                    text.PageCount();
                });
            });
        }).Save(path);
    }
    // README end

    // README begin: text and canvas
    static void SaveTerms(string path, string symbolFontPath)
    {
        var fonts = new FontRegistry().RegisterNotoSans().Register("DejaVu Sans", symbolFontPath);

        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(fonts));
            document.Page(page =>
            {
                page.Size(PageSize.A4);
                page.Margin(20, Unit.Millimetre);
                page.DefaultTextStyle(style => style.FontFamily("Noto Sans", "DejaVu Sans").FontSize(10));

                page.Content().Column(column =>
                {
                    column.Spacing(12);
                    column.Item().Text(text =>
                    {
                        text.Justify();
                        text.Span("The contractor performs the agreed services with due care and to the state of the art. "
                            + "Changes to their scope must be agreed in writing, and are invoiced separately. "
                            + "Invoices are due within thirty days of receipt, without deduction.");
                    });
                    column.Item().Text("Delivery ✓, installation ✗, payment ≤ 30 days");
                    column.Item().Canvas(160, 60, canvas =>
                    {
                        canvas.Rectangle(0.5, 0.5, 159, 59, cornerRadius: 6)
                            .Fill(Color.FromHex("#EEF2F7"))
                            .Stroke(Color.FromHex("#3366AA"));
                        canvas.Line(12, 40, 148, 40).Stroke(Color.Black, 0.5).Dash(3, 2);
                        canvas.Ellipse(112, 6, 36, 36).Fill(Color.FromHex("#CC3333"), opacity: 0.6);
                    });
                });
            });
        }).Save(path);
    }
    // README end: text and canvas

    /// <summary>Fails the test unless README.md shows, under <paramref name="heading"/>, the example of the markers.</summary>
    /// <param name="heading">The README's heading line, such as <c>### A first document</c>.</param>
    /// <param name="marker">What follows <c>README begin</c> and <c>README end</c> in this file's markers.</param>
    private static void AssertShown(string heading, string marker)
    {
        var example = Example(marker);
        var shown = ReadmeBlock(heading);
        var difference = Enumerable.Range(0, Math.Max(example.Count, shown.Count))
            .FirstOrDefault(i => !string.Equals(At(example, i), At(shown, i), StringComparison.Ordinal), -1);
        Assert.True(
            difference < 0,
            $"README.md's example under \"{heading}\" differs from {ThisFile} at its line {difference + 1}:\n  README: {At(shown, difference)}\n  test:   {At(example, difference)}");
    }

    private static string At(List<string> lines, int index) => index >= 0 && index < lines.Count ? lines[index] : "(no line)";

    // The lines between the markers in this file, without their common indentation.
    private static List<string> Example(string marker)
    {
        var lines = Lines(RepositoryFiles.PathOf(ThisFile));
        var begin = lines.FindIndex(line => line.Trim() == "// README begin" + marker);
        var end = lines.FindIndex(line => line.Trim() == "// README end" + marker);
        Assert.True(begin >= 0 && end > begin, $"{ThisFile} has no example between its markers \"README begin{marker}\" and \"README end{marker}\".");
        var body = lines[(begin + 1)..end];
        var indent = body.Where(line => line.Length > 0).Min(line => line.Length - line.TrimStart(' ').Length);
        return body.ConvertAll(line => line.Length > 0 ? line[indent..] : line);
    }

    // The first C# block under the heading in README.md, before the next heading.
    private static List<string> ReadmeBlock(string heading)
    {
        var lines = Lines(RepositoryFiles.PathOf("README.md"));
        var section = lines.FindIndex(line => line == heading);
        Assert.True(section >= 0, $"README.md has no heading \"{heading}\".");
        var next = lines.FindIndex(section + 1, line => line.StartsWith('#'));
        var open = lines.FindIndex(section + 1, (next < 0 ? lines.Count : next) - section - 1, line => line == "```csharp");
        Assert.True(open >= 0, $"README.md has no ```csharp block under \"{heading}\".");
        var close = lines.FindIndex(open + 1, line => line == "```");
        return lines[(open + 1)..close];
    }

    private static List<string> Lines(string path) => [.. File.ReadAllText(path).ReplaceLineEndings("\n").Split('\n')];
}
