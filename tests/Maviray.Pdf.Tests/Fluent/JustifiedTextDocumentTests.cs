using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Justified text and widow and orphan control in documents (spec TX-02, TX-03; P2.19 plan, Task 3), on A4 with margins of
// 20 mm and Noto Sans at 10 pt: what poppler reads back, where the lines end, and where a paragraph splits.
public sealed class JustifiedTextDocumentTests
{
    private const double Left = 56.6929;
    private const double Right = 595.2756 - 56.6929;

    private const string Terms =
        "Der Auftragnehmer verpflichtet sich, die vereinbarten Leistungen sorgfältig und nach dem Stand der Technik zu erbringen. "
        + "Änderungen des Leistungsumfangs bedürfen der Schriftform und werden gesondert vergütet, soweit sie über den ursprünglichen "
        + "Auftrag hinausgehen. Die Rechnungsstellung erfolgt monatlich nach Leistungsfortschritt, und Zahlungen sind innerhalb von "
        + "dreißig Tagen ohne Abzug fällig. Bei Zahlungsverzug werden Verzugszinsen in gesetzlicher Höhe berechnet. Mängel sind "
        + "unverzüglich schriftlich anzuzeigen, spätestens jedoch innerhalb von vierzehn Tagen nach ihrer Entdeckung. Die Haftung "
        + "für leichte Fahrlässigkeit ist ausgeschlossen, soweit nicht Leben, Körper oder Gesundheit betroffen sind. Gerichtsstand "
        + "ist der Sitz des Auftragnehmers, und es gilt ausschließlich das Recht der Bundesrepublik Deutschland.";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void AJustifiedParagraphCopiesOutWithItsSpaces()
    {
        var path = GeneratedFiles.Save(Plain(page => page.Content().Text(text => text.Justify().Span(Terms))).ToBytes());

        var copied = Poppler.ExtractText(path).Split('\f')[0];

        Assert.Equal(Terms.Split(' '), copied.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.DoesNotContain("  ", copied, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryJustifiedLineButTheLastEndsAtTheRightEdge()
    {
        var path = GeneratedFiles.Save(Plain(page => page.Content().Text(text => text.Justify().Span(Terms))).ToBytes());

        var lines = Lines(path);

        Assert.True(lines.Count >= 6, $"The paragraph has {lines.Count} lines.");
        Assert.All(lines, line => Assert.Equal(Left, line.Left, 0.5));
        Assert.All(lines[..^1], line => Assert.Equal(Right, line.Right, 0.5));
        Assert.True(lines[^1].Right < Right - 5, $"The last line ends at {lines[^1].Right}.");
    }

    // MaxWidth gives the text at most 300 pt, and the Align draws it at its own measured width, its widest line's, so the
    // text is filled again at that narrower width and justified to it (P2.19 review).
    [Fact]
    public void AJustifiedTextUnderAlignRightEndsAtItsOwnWidth()
    {
        var path = GeneratedFiles.Save(Plain(page => page.Content().AlignRight().MaxWidth(300).Text(text => text.Justify().Span(Terms))).ToBytes());

        var lines = Lines(path);
        var left = lines[0].Left;

        Assert.True(left >= Right - 300 - 0.5, $"The text starts at {left}, more than 300 pt from the right margin.");
        Assert.All(lines, line => Assert.Equal(left, line.Left, 0.5));
        Assert.All(lines[..^1], line => Assert.Equal(Right, line.Right, 0.5));
    }

    [Fact]
    public void AParagraphCarriesTwoLinesToTheNextPage()
    {
        var pages = Split(text => { });

        Assert.Contains("Zeile 3", pages[0], StringComparison.Ordinal);
        Assert.DoesNotContain("Zeile 4", pages[0], StringComparison.Ordinal);
        Assert.Contains("Zeile 4", pages[1], StringComparison.Ordinal);
        Assert.Contains("Zeile 5", pages[1], StringComparison.Ordinal);
    }

    [Fact]
    public void ThreeWidowsCarryThreeLines()
    {
        var pages = Split(text => text.Widows(3));

        Assert.Contains("Zeile 2", pages[0], StringComparison.Ordinal);
        Assert.DoesNotContain("Zeile 3", pages[0], StringComparison.Ordinal);
        Assert.Contains("Zeile 3", pages[1], StringComparison.Ordinal);
        Assert.Contains("Zeile 5", pages[1], StringComparison.Ordinal);
    }

    [Fact]
    public void OrphansAndWidowsOfOneSplitAsBefore()
    {
        var pages = Split(text => text.Orphans(1).Widows(1));

        Assert.Contains("Zeile 4", pages[0], StringComparison.Ordinal);
        Assert.DoesNotContain("Zeile 4", pages[1], StringComparison.Ordinal);
        Assert.Contains("Zeile 5", pages[1], StringComparison.Ordinal);
    }

    /// <summary>
    /// The text of each page, for five lines of 15 pt under a block that leaves room for four of them: 0.5.0 left the
    /// fifth alone on page 2.
    /// </summary>
    private static string[] Split(Action<TextBuilder> settings, [System.Runtime.CompilerServices.CallerMemberName] string name = "")
    {
        var document = Plain(page => page.Content().Column(column =>
        {
            column.Item().Height(668).Text("Oben");
            column.Item().Text(text =>
            {
                settings(text);
                text.Span("Zeile 1\nZeile 2\nZeile 3\nZeile 4\nZeile 5").LineHeight(1.5);
            });
        }));
        var path = GeneratedFiles.Save(document.ToBytes(), name: name);
        return Poppler.ExtractText(path).Split('\f');
    }

    /// <summary>The left and right ends of each line of page 1, by poppler's word boxes, from the top.</summary>
    private static List<(double Left, double Right)> Lines(string path) =>
        [.. Poppler.Words(path, 1)
            .GroupBy(word => Math.Round(word.YMin, 1))
            .OrderBy(line => line.Key)
            .Select(line => (line.Min(word => word.XMin), line.Max(word => word.XMax)))];

    /// <summary>A document of A4 pages with margins of 20 mm and Noto Sans at 10 pt, filled by <paramref name="fill"/>.</summary>
    private static Document Plain(Action<PageBuilder> fill) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic());
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(20, Unit.Millimetre);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            fill(page);
        });
    });
}
